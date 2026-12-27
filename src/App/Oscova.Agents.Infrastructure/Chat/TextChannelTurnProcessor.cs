using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Oscova.Agents.Conversations;
using Oscova.Agents.Definitions;
using Oscova.Agents.Core.AgentPlugins;
using Oscova.Agents.Core.ApiContracts.Audit;
using Oscova.Agents.Core.ApiContracts.Chat;
using Oscova.Agents.Core.Conversation;
using Oscova.Agents.Core.Hooks;
using Oscova.Agents.Core.Interfaces;
using Oscova.Agents.Core.ToolGovernance;
using Oscova.Agents.Hooks;
using Oscova.Agents.Infrastructure.Conversations;
using Oscova.Agents.Infrastructure.Hooks;
using Oscova.Agents.Infrastructure.Notifications;
using Oscova.Agents.Infrastructure.Users;
using Oscova.Agents.Infrastructure.Metrics;
using Oscova.Agents.Middleware;
using Oscova.Agents.Providers;
using Oscova.Agents.Workspace;

namespace Oscova.Agents.Infrastructure.Chat;

/// <summary>Executes the persisted agent turn shared by text messaging channels.</summary>
public sealed class TextChannelTurnProcessor(
    Oscova.Agents.Secrets.IContentProtector contentProtector,
    ILogger<TextChannelTurnProcessor> logger,
    RunContextAccessor runContextAccessor,
    IAgentRuntimeHookService runtimeHookService,
    IChatAttachmentService chatAttachmentService,
    ChatAttachmentManifestBuilder attachmentManifestBuilder,
    IMetricsEventStore metricsEventStore,
    IEgressAuditStore egressAuditStore,
    ThreadRunGuard threadRunGuard,
    IToolQuotaUsageStore quotaUsageStore,
    ChatSteeringRegistry steeringRegistry,
    ModelBudgetService budgets,
    ChannelConversationBindings bindings,
    ConversationCommandService commands,
    IUserPermissionService permissions)
{
    private const string RunFailureReply = "There was an error generating a response.";

    /// <summary>Admits one channel message and runs its selected agent.</summary>
    public async Task<string> ProcessAsync(TextChannelTurnInput input, CancellationToken ct = default)
    {
        if (!contentProtector.IsAvailable(input.OwnerUserId))
        {
            return "Unlock your Vault Password in Oscova before continuing.";
        }

        // A command answers here, before steering or waiting on the active run, so it never joins a live turn or
        // reaches the model. Only a request below a successful selection continues, as its own run under that choice.
        var selection = input.Command is not null;
        if (input.Command is { } command)
        {
            try
            {
                var (reply, request) = await RunCommandAsync(input, command, ct).ConfigureAwait(false);
                if (request is null) { return reply; }

                if (reply.Length > 0) { await SendReplyAsync(input.Origin, reply, ct).ConfigureAwait(false); }

                input = request;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Error running {Command} on {Channel} for user '{UserId}'.", command.Name, input.Channel, input.OwnerUserId);
                return RunFailureReply;
            }
        }

        // A text message sent during a live run on the current thread joins that run without a reply.
        if (!selection && await TrySteerAsync(input, ct).ConfigureAwait(false))
        {
            return string.Empty;
        }

        await input.UserScope.TextChannelRunGate.WaitAsync(ct).ConfigureAwait(false);
        var runCancellationToken = ct;
        try
        {
            return await ProcessCoreAsync(input, ct, token => runCancellationToken = token).ConfigureAwait(false);
        }
        catch (HookDeniedException)
        {
            throw;
        }
        catch (OperationCanceledException) when (runCancellationToken.IsCancellationRequested)
        {
            return string.Empty;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error processing {Channel} message from {SenderId} for user '{UserId}'.",
                input.Channel, input.SenderId, input.OwnerUserId);
            // A reached call limit tells the sender which tool stopped the reply and when it resets.
            return ex is ToolQuotaExceededException limit ? limit.UserMessage : RunFailureReply;
        }
        finally
        {
            input.UserScope.TextChannelRunGate.Release();
        }
    }

    /// <summary>Records a channel reply in the owner's Egress Audit, then sends it, so every text that can leave has a row.</summary>
    public async Task SendReplyAsync(PluginElicitationOrigin origin, string text, CancellationToken ct, string? threadId = null, string? agentId = null)
    {
        await egressAuditStore.AppendAsync(origin.Key.OwnerId, new EgressAuditRecord
        {
            Kind = EgressAuditKinds.Tool,
            Source = EgressAuditKinds.SourceChat,
            ThreadId = threadId,
            AgentId = agentId,
            ToolName = $"{origin.Key.ChannelId}_reply"
        }, ct).ConfigureAwait(false);
        await origin.SendAsync(text, ct).ConfigureAwait(false);
    }

    private async Task<bool> TrySteerAsync(TextChannelTurnInput input, CancellationToken ct)
    {
        if (IsNewConversation(input.Text) || input.RawAttachments.Count > 0 || string.IsNullOrWhiteSpace(input.Text))
        {
            return false;
        }

        var (_, thread) = await ResolveConversationAsync(input, create: false, applyResumeWindow: false, ct).ConfigureAwait(false);
        if (thread is not { ArchivedAt: null } || !await IsProjectAvailableAsync(input.UserScope, thread, ct).ConfigureAwait(false))
        {
            return false;
        }

        var message = new ChatDisplayMessage
        {
            MessageId = $"msg_{Guid.NewGuid():N}",
            Channel = input.Route.HookKind,
            From = MessageOwner.User,
            Text = input.Text
        };
        return await steeringRegistry.TrySteerAsync(
            input.OwnerUserId,
            thread.Id,
            message,
            input.Route.HookKind,
            input.Route.ChannelId,
            ct).ConfigureAwait(false) is not null;
    }

    private static async Task<AgentDefinition> ResolveAgentDefinitionAsync(TextChannelTurnInput input)
    {
        var appService = input.UserScope.AppService;
        await appService.ReloadAgentDefinitionsAsync().ConfigureAwait(false);
        return appService.ResolveAgentDefinition(input.Route.AgentId);
    }

    internal static bool IsNewConversation(string text)
        => string.Equals(text.Trim(), "/new", StringComparison.OrdinalIgnoreCase);

    // Runs the command against the chat the sender's next message would reach. A request is returned only after a
    // successful selection, already routed to the selected chat.
    private async Task<(string Reply, TextChannelTurnInput? Request)> RunCommandAsync(
        TextChannelTurnInput input, ConversationCommand command, CancellationToken ct)
    {
        var (_, current) = command.Error is null
            ? await ResolveConversationAsync(input, create: false, applyResumeWindow: true, ct).ConfigureAwait(false) : default;
        // A chat first created over a channel has no saved choice, so a draft reports the agent's own policy.
        var result = await commands.ExecuteAsync(input.UserScope, command, current, ChatPermissionPreset.UseAgentPolicy,
            async token => (await ResolveConversationAsync(input, create: true, applyResumeWindow: false, token).ConfigureAwait(false)).Thread!,
            label: null, ct).ConfigureAwait(false);
        if (result.ThreadId is not { } threadId) { return (result.Message, null); }

        var channelThreadId = input.Origin.Key.ThreadId;
        if (channelThreadId is null)
        {
            // The selection starts this channel's resume window, replacing any notification destination.
            bindings.Select(input.OwnerUserId, input.Route.ChannelId, threadId, input.UserScope.UiSettings.ChatResumeWindowMinutes);
        }
        else if (command.Name == ConversationCommand.Resume && !await input.UserScope.ChatThreadRepository.MoveChannelThreadAsync(
            input.OwnerUserId, threadId, input.Route.ChannelId, channelThreadId, ct).ConfigureAwait(false))
        {
            // The channel thread keeps the chat it reached before when the saved link cannot move.
            return ("That chat is no longer available. Send /resume to list recent chats.", null);
        }

        if (command.Request.Length == 0) { return (result.Message, null); }

        // An ordinary mode change above a request needs no separate confirmation message.
        var notice = command.Name == ConversationCommand.Resume || command.Preset == ChatPermissionPreset.FullAccess;
        return (notice ? result.Message : string.Empty, input with { Text = command.Request, Command = null, ThreadId = threadId });
    }

    // Both live steering and idle turns resolve a channel thread's own chat, then the notification destination, before web selection.
    // A chat selected by this message's own command wins over all of them.
    private async Task<(AgentDefinition Agent, ChatThread? Thread)> ResolveConversationAsync(
        TextChannelTurnInput input, bool create, bool applyResumeWindow, CancellationToken ct)
    {
        var selected = await ResolveAgentDefinitionAsync(input).ConfigureAwait(false);
        var scope = input.UserScope;
        var channelThreadId = input.Origin.Key.ThreadId;
        var boundId = input.ThreadId ?? (channelThreadId is null ? bindings.GetThreadId(input.OwnerUserId, input.Route.ChannelId)
            // An archived chat leaves its channel thread, so the thread's next message opens a new chat.
            : (await scope.ChatThreadRepository.GetThreadsAsync(input.OwnerUserId, ct).ConfigureAwait(false)).FirstOrDefault(thread =>
                thread.ArchivedAt is null && string.Equals(thread.ChannelId, input.Route.ChannelId, StringComparison.Ordinal) &&
                string.Equals(thread.ChannelThreadId, channelThreadId, StringComparison.Ordinal))?.Id);
        var bound = boundId is null ? null
            : await scope.ChatThreadRepository.GetThreadAsync(input.OwnerUserId, boundId, ct).ConfigureAwait(false);
        if (bound?.ArchivedAt is not null) { return (selected, bound); }

        if (bound is not null)
        {
            var agent = scope.AppService.ResolveAgentDefinition(bound.AgentId);
            // An unavailable shared agent cannot lend its conversation to the fallback agent.
            if (string.IsNullOrWhiteSpace(bound.AgentId) || string.Equals(agent.Id, bound.AgentId, StringComparison.Ordinal))
            {
                return (agent, bound);
            }

            bindings.Clear(input.OwnerUserId, input.Route.ChannelId);
        }

        if (channelThreadId is not null)
        {
            // A new channel thread opens its own chat, saved with the channel and thread that resume it. It never becomes
            // the agent's current chat, so messages without a thread keep their routing.
            if (!create) { return (selected, null); }

            var created = new ChatThread { AgentId = selected.Id, ChannelId = input.Route.ChannelId, ChannelThreadId = channelThreadId };
            await scope.ChatThreadRepository.CreateThreadAsync(input.OwnerUserId, created, setCurrent: false, ct: ct).ConfigureAwait(false);
            return (selected, created);
        }

        // A command asks about the chat the next message would continue, which the resume window decides.
        var thread = create
            ? await scope.CurrentChatThreadService.GetOrCreateCurrentThreadAsync(selected.Id, null, ct).ConfigureAwait(false)
            : applyResumeWindow
                ? await scope.CurrentChatThreadService.GetRecentCurrentThreadAsync(selected.Id, null, ct).ConfigureAwait(false)
                : await scope.CurrentChatThreadService.GetCurrentThreadAsync(selected.Id, null, ct).ConfigureAwait(false);
        return (selected, thread);
    }

    // A removed project, a missing folder or a withdrawn permission closes the chat to new messages, not to its commands.
    private static async Task<bool> IsProjectAvailableAsync(UserServiceScope scope, ChatThread thread, CancellationToken ct)
    {
        if (thread.ProjectId is null) { return true; }

        try
        {
            await scope.ProjectAccess.AuthorizeAsync(thread.ProjectId, ct).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is KeyNotFoundException or UnauthorizedAccessException or ArgumentException or IOException) { return false; }
    }

    private async Task<string> ProcessCoreAsync(TextChannelTurnInput input, CancellationToken ct,
        Action<CancellationToken> onRunCancellation)
    {
        var ownerUserId = input.OwnerUserId;
        var userScope = input.UserScope;
        var currentChatThreadService = userScope.CurrentChatThreadService;
        var chatThreadRepository = userScope.ChatThreadRepository;
        var appService = userScope.AppService;
        var channel = input.Route;
        // A request below /permissions or /resume is ordinary content, even when it reads like a command.
        if (input.ThreadId is null && IsNewConversation(input.Text))
        {
            // Consume the shared command before it can steer or become model input.
            bindings.Clear(ownerUserId, channel.ChannelId);
            var selected = await ResolveAgentDefinitionAsync(input).ConfigureAwait(false);
            await currentChatThreadService.StartNewConversationAsync(selected.Id, null, ct).ConfigureAwait(false);
            return "Started a new conversation.";
        }

        var (agentDefinition, resolvedThread) = await ResolveConversationAsync(input, create: true, applyResumeWindow: false, ct).ConfigureAwait(false);
        var thread = resolvedThread!;
        var runId = Guid.NewGuid().ToString("N");
        // A message that could not steer waits for the live run on this thread to finish.
        using var runLease = await threadRunGuard.AcquireAsync(ownerUserId, thread.Id, runId, ct).ConfigureAwait(false);
        if (await chatThreadRepository.IsArchivedAsync(ownerUserId, thread.Id, ct).ConfigureAwait(false))
        {
            return "Restore this archived chat to reply here, or send /new to start a new conversation.";
        }

        // The sender learns how to continue, and the chat never runs without its project.
        if (!await IsProjectAvailableAsync(userScope, thread, ct).ConfigureAwait(false))
        {
            // A channel thread keeps its chat after /new, so only a new thread starts fresh there.
            var fresh = input.Origin.Key.ThreadId is null ? "send /new" : "start a new thread";
            return $"This chat's project is unavailable. Send /resume to open another chat, or {fresh} for a new conversation. If the project folder is missing, restoring it reopens this chat.";
        }

        using var runCancellation = CancellationTokenSource.CreateLinkedTokenSource(ct, runLease.CancellationToken);
        onRunCancellation(runCancellation.Token);
        var replacedWhileWaiting = false;
        var origin = input.Origin with
        {
            SendAsync = (text, token) => SendReplyAsync(input.Origin, text, token, thread.Id, agentDefinition.Id),
            CancelRun = () =>
            {
                replacedWhileWaiting = true;
                threadRunGuard.CancelExact(ownerUserId, thread.Id, runId);
            }
        };
        thread = await chatThreadRepository.GetThreadAsync(ownerUserId, thread.Id).ConfigureAwait(false) ?? thread;
        // The chat's saved choice sets this turn's approvals and shell target, as it does for a web turn.
        // Operator authority is rechecked on every run, before the message is saved or anything executes.
        var preset = await userScope.ConversationChoices.GetAsync(ownerUserId, thread, ct).ConfigureAwait(false);
        try { await ConversationExecutionAccess.RequireAsync(permissions, ownerUserId, preset, ct).ConfigureAwait(false); }
        catch (UnauthorizedAccessException ex) { return $"{ex.Message} Send /permissions default to continue here."; }

        var messageText = input.Text;
        var rawAttachments = input.RawAttachments.Take(ChatAttachmentLimits.MaxFilesPerMessage).ToArray();
        var airGapped = userScope.PrivacySettings.IsLocalOnly || agentDefinition.IsLocalOnly;
        var configuredProviderId = userScope.ExecutionSettings.ProviderId;
        string? shellExecutionMode = ConversationExecutionAccess.ResolveProviderId(preset, configuredProviderId);
        var projectDirectories = userScope.ProjectAccess.ResolveRunDirectories(thread.ProjectId, shellExecutionMode);
        var egressLedger = new EgressLedger();
        var usageLedger = new UsageLedger();
        var toolInvocationLedger = new ToolInvocationLedger();
        var fallbackSignal = new FallbackActivationSignal();
        IReadOnlyList<AllowedDirectory> preflightDirectories = ChatRunAccess.BuildStandardRunDirectories(
            chatAttachmentService,
            ownerUserId,
            thread).Concat(projectDirectories).ToArray();
        // The channel builds and executes the turn with one selection.
        var packages = await appService.CrewService.ResolvePackagesAsync(ownerUserId, agentDefinition, thread.ProjectId, ct).ConfigureAwait(false);
        var preflightRunContext = CreateRunContext(preflightDirectories);
        await using var preparationScope = runContextAccessor.SetContext(preflightRunContext).ConfigureAwait(false);
        var selectedProvider = appService.ResolveChatModelProvider(agentDefinition);
        // Initialization fallback may change which provider can inspect images.
        var (chatClient, effectiveProvider) = await appService.GetChatClientResolutionAsync(agentDefinition, selectedProvider).ConfigureAwait(false);

        var observerAccessor = new AgentRunObserverAccessor();
        var agent = await appService.GetOrCreateAgent(
            ownerUserId,
            agentDefinition,
            configureBuilder: builder => builder.UseAgentRunObserver(observerAccessor),
            extraProviders: effectiveProvider.SupportsImages
                ? [new VisionToolProvider(
                    chatClient,
                    () => runContextAccessor.Current?.AllowedDirectories ?? [])]
                : null,
            configureAgentBuilder: (definition, builder) => builder.UseAgentToolHooks(
                runtimeHookService,
                runContextAccessor,
                definition.Id,
                userScope.ToolGovernanceSettings,
                quotaUsageStore,
                userScope.CrewService.Tools.GetNetworkScope,
                logger)).ConfigureAwait(false);

        var sessionResult = await AgentSessionRecovery.GetOrCreateAsync(
            agent,
            thread.SessionElement,
            logger,
            thread.Id,
            runCancellation.Token).ConfigureAwait(false);
        var session = sessionResult.Session;

        var start = new SessionHookContext
        {
            UserId = ownerUserId,
            AgentId = agentDefinition.Id,
            ChatThreadId = thread.Id,
            ExecutionKind = channel.HookKind,
            ChannelId = channel.ChannelId
        };
        if (sessionResult.IsNew)
        {
            await runtimeHookService.DispatchSessionStartAsync(start, runCancellation.Token).ConfigureAwait(false);
        }

        await PluginContextState.StartSessionAsync(runtimeHookService, start, session, resume: false, runCancellation.Token).ConfigureAwait(false);
        if (sessionResult.IsNew)
        {
            // A denied first prompt still belongs to an initialized conversation. Save only its session.
            var initialized = await agent.SerializeSessionAsync(session, cancellationToken: runCancellation.Token).ConfigureAwait(false);
            thread.SessionElement = initialized;
            await chatThreadRepository.SaveSessionElementAsync(ownerUserId, thread.Id, initialized, agentDefinition.Id, runCancellation.Token).ConfigureAwait(false);
        }

        var (stagedAttachments, promptContext) = await ChannelAttachmentPreflight.StageAfterAuthorizationAsync(
            runtimeHookService,
            airGapped,
            new PromptHookContext
            {
                UserId = ownerUserId,
                AgentId = agentDefinition.Id,
                ChatThreadId = thread.Id,
                ExecutionKind = channel.HookKind,
                ChannelId = channel.ChannelId,
                PromptText = messageText,
                Attachments = rawAttachments
            },
            () => input.StageAttachmentsAsync(thread.Id, runCancellation.Token),
            runCancellation.Token).ConfigureAwait(false);

        if (stagedAttachments.Count == 0 && string.IsNullOrWhiteSpace(messageText))
        {
            return string.Empty;
        }

        PluginContextState.Append(session, promptContext);
        var runtimeUserText = attachmentManifestBuilder.Compose(
            messageText, stagedAttachments);
        var userMessage = new ChatDisplayMessage
        {
            Channel = channel.HookKind,
            From = MessageOwner.User,
            Text = messageText,
            Attachments = stagedAttachments
        };
        IReadOnlyList<AllowedDirectory> standardRunDirectories = ChatRunAccess.BuildStandardRunDirectories(
            chatAttachmentService,
            ownerUserId,
            thread,
            userMessage).Concat(projectDirectories).ToArray();
        var context = new ElicitationContext
        {
            UserId = ownerUserId,
            Channel = input.Channel,
            ChannelMetadata = new TextChannelElicitationMetadata
            {
                ChannelOriginator = origin
            }
        };

        // This run scope gives tools and MCP infrastructure one app-owned source of truth
        // for the active channel execution identity.
        // Disposal drains this run's subagents before the channel lease is released.
        await using var delegatedWork = new DelegatedWorkState(runCancellation.Token);
        var runContext = CreateRunContext(standardRunDirectories, context).With(delegatedWork: delegatedWork);
        var runContextScope = runContextAccessor.SetContext(runContext);
        await using (runContextScope.ConfigureAwait(false))
        {

            try
            {
                if (!await budgets.AdmitAsync(ownerUserId, effectiveProvider.Id, context, runCancellation.Token).ConfigureAwait(false))
                {
                    return await budgets.NoticeAsync(ownerUserId,
                        await budgets.GetAsync(ownerUserId, effectiveProvider.Id, runCancellation.Token).ConfigureAwait(false),
                        runCancellation.Token).ConfigureAwait(false);
                }

                // Only accepted work enters the saved conversation.
                if (string.IsNullOrWhiteSpace(thread.Title)) { thread.Title = channel.Title; }

                thread.AgentName = agentDefinition.Name;
                thread.DisplayMessages.Add(userMessage);
                await chatThreadRepository.SaveThreadAsync(ownerUserId, thread, setCurrent: thread.ChannelThreadId is null).ConfigureAwait(false);
                var chatOptions = selectedProvider.ChatOptions.Clone();
                var historyBeforeRun = session.TryGetInMemoryChatHistory(out var history) ? history.ToList() : [];
                var runOptions = new ChatClientAgentRunOptions { ChatOptions = chatOptions };
                var approvalContext = new ToolApprovalContext
                {
                    UserId = ownerUserId,
                    Channel = channel.ApprovalChannel,
                    RunMode = ConversationExecutionAccess.ResolveRunMode(preset),
                    ChannelMetadata = new TextChannelToolApprovalMetadata
                    {
                        ChannelOriginator = origin
                    }
                };
                var runLoop = new ToolApprovalRunLoop(userScope.ToolApprovalRouter);
                var steering = steeringRegistry.Register(
                    ownerUserId,
                    thread.Id,
                    agentDefinition.Id,
                    agent,
                    session,
                    runId,
                    runContext,
                    (message, _) => { thread.DisplayMessages.Add(message); return Task.CompletedTask; });
                AgentResponse result;
                try
                {
                    observerAccessor.Observer = new ChatRunSessionObserver(thread, steering);
                    // Stop requests cancel the lease, which must flow through approval and model execution.
                    result = await runLoop.RunAsync(
                        agent,
                        new ChatMessage(ChatRole.User, runtimeUserText),
                        session,
                        runOptions,
                        approvalContext,
                        runCancellation.Token).ConfigureAwait(false);
                    // A steer that arrived after the last model call still gets its own answer.
                    if (await steering.CloseAsync(runCancellation.Token).ConfigureAwait(false))
                    {
                        var followUp = await runLoop.RunAsync(
                            agent,
                            [],
                            session,
                            runOptions,
                            approvalContext,
                            runCancellation.Token).ConfigureAwait(false);
                        result = new AgentResponse([.. result.Messages, .. followUp.Messages]);
                    }
                }
                catch (OperationCanceledException) when (runCancellation.Token.IsCancellationRequested)
                {
                    if (replacedWhileWaiting)
                    {
                        // Retain the cancelled prompt outcome before /new clears the current selection.
                        const string cancelledText = "Pending prompt cancelled by /new.";
                        thread.DisplayMessages.Add(new ChatDisplayMessage
                        {
                            Channel = channel.HookKind,
                            From = MessageOwner.Bot,
                            Text = cancelledText,
                            Segments = [new ChatSegment(ChatSegmentType.Text, ChatSegmentState.Completed,
                            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, cancelledText, null)]
                        });
                        await chatThreadRepository.SaveThreadAsync(ownerUserId, thread, setCurrent: thread.ChannelThreadId is null).ConfigureAwait(false);
                    }

                    return string.Empty;
                }
                catch
                {
                    // Keep delivered corrections resumable, without carrying queued or unfinished tool input forward.
                    steering.Dispose();
                    try
                    {
                        InterruptedHistory.Restore(session, [.. historyBeforeRun, new(ChatRole.User, runtimeUserText),
                        .. steering.AppliedTexts.Select(text => new ChatMessage(ChatRole.User, text))]);
                        thread.SessionElement = await agent.SerializeSessionAsync(session, cancellationToken: CancellationToken.None).ConfigureAwait(false);
                        await chatThreadRepository.SaveThreadAsync(ownerUserId, thread, setCurrent: thread.ChannelThreadId is null).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Failed to preserve the partial session for channel thread {ThreadId}.", thread.Id);
                    }

                    throw;
                }
                finally
                {
                    steering.Dispose();
                    observerAccessor.Observer = null;

                    // Usage is captured after each completed model response, so persist it
                    // even when a later round exits early.
                    var metricsEvent = MetricsEventBuilder.BuildEvent(
                        runContext,
                        channel.MetricsSource,
                        usageLedger.Snapshot(),
                        toolInvocationLedger.Snapshot(),
                        fallbackSignal.Activated) with
                    {
                        RunId = runId
                    };
                    try
                    {
                        await metricsEventStore.AppendAsync(ownerUserId, metricsEvent, CancellationToken.None).ConfigureAwait(false);
                        await budgets.NotifyCompletedAsync(ownerUserId, metricsEvent).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Failed to append metrics event for {Channel} run {RunId}.", input.Channel, runId);
                    }
                }

                thread.SessionElement = await agent.SerializeSessionAsync(session).ConfigureAwait(false);
                var botSegment = new ChatSegment(
                    ChatSegmentType.Text,
                    ChatSegmentState.Completed,
                    DateTimeOffset.UtcNow,
                    DateTimeOffset.UtcNow,
                    result.Text ?? string.Empty,
                    null);

                var usage = usageLedger.Snapshot();
                var totals = MetricsEventBuilder.SumUsage(usage);
                var botMessage = new ChatDisplayMessage
                {
                    Channel = channel.HookKind,
                    From = MessageOwner.Bot,
                    Text = result.Text ?? string.Empty,
                    Segments = [botSegment]
                };
                if (usage.Count > 0)
                {
                    botMessage.InputTokens = totals.Input;
                    botMessage.OutputTokens = totals.Output;
                    botMessage.TotalTokens = totals.Total;
                }

                thread.DisplayMessages.Add(botMessage);

                var replyText = result.Text;

                // A file delivered to any channel already answered the user, so an empty final answer sends nothing more.
                var fileAuditNames = userScope.ChannelNotificationServices.OfType<PluginChannelNotificationService>()
                    .Select(service => TextChannelRoute.FileAuditName(service.Channel))
                    .Append(TextChannelRoute.FileAuditName(channel.ChannelId))
                    .ToHashSet(StringComparer.Ordinal);
                var fileDelivered = toolInvocationLedger.Snapshot().Any(record => record.Succeeded > 0 && fileAuditNames.Contains(record.ToolName));

                if (string.IsNullOrWhiteSpace(replyText) && !fileDelivered)
                {
                    logger.LogWarning(
                        "No response generated for {Channel} message from {SenderId} for user '{UserId}'.",
                        input.Channel, input.SenderId, ownerUserId);
                    replyText = RunFailureReply;
                }

                await chatThreadRepository.SaveThreadAsync(ownerUserId, thread, setCurrent: thread.ChannelThreadId is null).ConfigureAwait(false);

                if (string.IsNullOrWhiteSpace(replyText)) { return string.Empty; }

                // The channel reply is the outbound transport for this run; attachment downloads are ingress.
                try
                {
                    await origin.SendAsync(replyText, runCancellation.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (runCancellation.IsCancellationRequested) { throw; }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Channel reply failed for user {UserId} on {ChannelId}.", ownerUserId, channel.ChannelId);
                }

                return string.Empty;
            }
            finally
            {
                // Dispatched requests remain auditable when execution or reply delivery fails.
                try
                {
                    var auditLines = EgressAuditEventBuilder.BuildRunLines(
                        runContext,
                        egressLedger.Snapshot(),
                        toolInvocationLedger.Snapshot(),
                        EgressAuditKinds.SourceChat,
                        thread.Id,
                        null,
                        null,
                        DateTimeOffset.UtcNow);
                    await egressAuditStore.AppendRangeAsync(ownerUserId, auditLines, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Failed to append egress audit lines for {Channel} run {RunId}.", input.Channel, runId);
                }
            }
        }

        RunContext CreateRunContext(
            IReadOnlyList<AllowedDirectory> directories,
            ElicitationContext? elicitation = null) => new()
            {
                UserId = ownerUserId,
                ExecutionKind = channel.RunKind,
                ExecutionId = thread.Id,
                ProjectId = thread.ProjectId,
                IsIncognito = thread.IsIncognito,
                ChannelId = channel.ChannelId,
                Elicitation = elicitation,
                AirGapped = airGapped,
                ExecutionProviderId = shellExecutionMode,
                ConfiguredExecutionProviderId = configuredProviderId,
                PermissionPreset = preset,
                StandardRunDirectories = directories,
                Packages = packages,
                AllowedDirectories = appService.CrewService.ResolveAllowedDirectories(
                ownerUserId,
                agentDefinition,
                directories, packages),
                EgressLedger = egressLedger,
                UsageLedger = usageLedger,
                ToolInvocationLedger = toolInvocationLedger,
                FallbackSignal = fallbackSignal,
                CurrentAgentName = agentDefinition.Name,
                CurrentAgentId = agentDefinition.Id
            };
    }

}

/// <summary>Describes one authorized text-channel message and its transport callbacks.</summary>
public sealed record TextChannelTurnInput(
    ElicitationChannel Channel,
    string OwnerUserId,
    UserServiceScope UserScope,
    string Text,
    IReadOnlyList<ChatAttachmentInfo> RawAttachments,
    PluginElicitationOrigin Origin,
    string SenderId,
    Func<string, CancellationToken, Task<List<ChatAttachment>>> StageAttachmentsAsync,
    TextChannelRoute Route,
    ConversationCommand? Command = null)
{
    /// <summary>The chat a command in this message selected, which wins over the channel's ordinary routing.</summary>
    public string? ThreadId { get; init; }
}

/// <summary>Supplies private execution identity and agent selection independently from the plugin transport.</summary>
public sealed record TextChannelRoute(RunExecutionKind RunKind, string HookKind, ToolApprovalChannel ApprovalChannel,
    string Title, string MetricsSource, string? AgentId, string ChannelId)
{
    /// <summary>Maps plugin channels to host-owned run and hook identities.</summary>
    public static TextChannelRoute ForPlugin(string channelId, string title, string? agentId)
        => new(RunExecutionKind.ChannelChat, HookExecutionKinds.ChannelChat, ToolApprovalChannel.Plugin,
            title, channelId, agentId, channelId);

    /// <summary>Names a channel's audited file uploads, separate from its text replies.</summary>
    public static string FileAuditName(string channelId) => $"{channelId}_file";
}
