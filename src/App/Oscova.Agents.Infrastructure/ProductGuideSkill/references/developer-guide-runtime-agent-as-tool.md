# Agent as tool

An agent can call an exposed specialist through a normal AI function. Each call starts a separate run of the specialist agent.



> **Note:**
> Expose a specialist as a tool when another agent needs it for focused work.

## Definition and discovery contract

Two definition properties control delegation:

| Definition | Delegation setting |
| --- | --- |
| Specialist | `AgentDefinition.IsExposedAsTool` makes a custom agent eligible for calls. |
| Caller | `AgentDefinition.AgentToolIds` lists the exposed agent IDs it may use. |

Both conditions must hold. `AgentOrchestrator` resolves IDs only from the definitions the host supplies and builds a reference only while the target has `IsExposedAsTool` enabled. Oscova supplies definitions visible to the current user. It omits missing, hidden, or no-longer-exposed targets and removes stale cached instances.

The build walk starts with the requested agent ID in a `HashSet<string>`. Repeated IDs, self-references, and cycles therefore stop at their first visit instead of expanding indefinitely. There is no separate numeric delegation-depth setting: the finite definition graph and this build guard bound construction.

> **Important:**
> `AgentAsToolProvider` itself preserves the supplied ID order and does not remove duplicate IDs. Host editors should persist unique selections, and callers that construct the public provider directly should deduplicate their input.

## Callable name and function contract

`AgentAsToolProvider` creates an AI function for each resolved `ChatClientAgent`. Oscova sets the function name by normalizing the agent display name: each run of characters outside ASCII letters and digits becomes `_`. The agent description remains the function description.

Agent saves reject normalized-name collisions between non-main agents whose user audiences overlap. This prevents two visible agents such as `Release Notes` and `Release-Notes` from both becoming `Release_Notes`.

The reusable provider's function contract is:

| Function contract | Behavior |
| --- | --- |
| Input | One required `query` string and one optional `conversation` string. |
| Synchronous result | The agent's final answer and distinct HTTP or HTTPS URLs from its provider's web search, with titles when available. If the answer has no text, the caller receives an explicit message and any available search URLs. |
| Cancellation | The function passes its token to the called run. |
| Failure | Child-run exceptions propagate through the caller's function-invocation pipeline. |
| Session | Reusing a conversation name resumes the child conversation within the same parent session. A missing or blank name selects that child's default conversation. |

Framework run-option `AdditionalProperties` from the current function-invocation context are copied into the child run. This lets host run metadata continue across the delegation boundary.

### Oscova web-chat destinations

In Oscova web chat, separate delegated work is the default. An invited agent's tool also offers `destination` and `includeChatHistory` when the agent is available for a shared reply.

| Destination or option | Effect |
| --- | --- |
| `delegated` | Runs separate work with the named child conversation. |
| `chat` | Consults an agent the user has already invited to the discussion. Omit `conversation`. |
| `chat` with `includeChatHistory: false` | Answers in a fresh session and preserves the retained shared session. The consulted agent still receives its configured memory and skills. |

Shared-chat consultations use the agent's saved choice of the caller's chat model or its own configured provider. Separate delegated work uses the child's own provider selection. These destinations are application behavior. The reusable `AgentAsToolProvider` exposes only `query` and `conversation`.

## Conversation lifecycle

Each parent session stores one child session for every called agent and conversation name. The child agent ID is the stable identity. Conversation names are trimmed and compared without case sensitivity, so `Research` and `research` continue the same line of work.

| Call outcome or context | Child session |
| --- | --- |
| Successful call | Saves the child session. |
| Failure or cancellation | Keeps the last successful snapshot. |
| No parent session | Every delegated call starts fresh and remains stateless. |

The child keeps its configured compaction behavior. When compaction reduces its history, the reduced conversation is the history that remains available. Function invocation for this provider must stay serial because two calls must not mutate the same child session concurrently.

The Host lists child conversations under the open chat and refreshes their status and read-only transcripts while the parent run is active. Incognito parent and child sessions retain their history in memory.

## Background work and same-agent subagents

With a parent session, the provider calls `resolveWork`. If it returns a `DelegatedWorkState`, the provider starts background work and returns a handle. The parent receives the answer and available search URLs when it waits or before it finishes. Without a work state, calls run synchronously.

To ask the same custom agent a follow-up, pass the handle to `continue_subagent`. To get an independent answer, call the custom agent again with a new conversation name.

With a work state and a `createSelfWorker` factory, the parent also receives same-agent subagent tools. A subagent is a separate instance of the parent definition with a fresh history.

| Tool | Purpose |
|---|---|
| `start_subagent` | Starts a subagent with a self-contained `task` and a required `name` of 1 to 40 characters. |
| `subagent_status` | Lists every subagent in the conversation, or shows 1 to 20 recent messages for one handle. Each message is cut to 1,000 characters. |
| `message_subagent` | Sends a message to a running subagent. |
| `interrupt_subagent` | Stops a running subagent. |
| `continue_subagent` | Starts a new run on a finished or interrupted subagent's retained history. |

The parent waits through `WaitToolset` by passing subagent handles to its wait tool. These rules bound the work:

- At most `DelegatedWorkState.MaxActiveWorkers` (4) workers run at once for one work state.
- Workers receive no agent-as-tool or subagent tools, so they cannot start further subagents. They also cannot ask the user questions.
- Every result is delivered to the parent before its run finishes.
- Disposing the work state stops its running workers.

In Oscova, `AgentDefinition.IsSubagentDelegationEnabled` (shown as **Use subagents**, on by default) controls whether the self-worker factory is supplied. Tasks can override it in their run scope.

## Runtime flow

The host prepares an `AgentBuildRequest` with the requested definition, definitions visible to the user, model-client and context-provider factories, workspace resolution, and optional run middleware. `AgentOrchestrator.GetOrCreateAgentAsync()` then:

1. Walks `AgentToolIds` and builds nested exposed dependencies before their parents.
2. Builds every exposed agent from that agent's definition.
3. Adds built exposed agents to `AIAgentCollection`.
4. Builds the requested agent.
5. Lets `AgentAsToolProvider` capture the already-built child instances and expose them as functions.

Populate `AIAgentCollection` before constructing `AgentAsToolProvider`. The provider captures the child instances at construction and uses that snapshot on later requests.

## Called-agent runtime shape

The called agent does not inherit the caller's entire context. Oscova rebuilds a restricted sub-agent:

| Concern | Delegated behavior |
|---|---|
| Model and model options | Uses the called definition's default model provider, or the app default, plus that provider's chat options. |
| Standing instruction | Uses the called definition's system instruction and its resolved variables. |
| Ordinary tools | Uses the called definition's allowlist and tool policies. |
| Nested agent tools | Uses the called definition's `AgentToolIds`, subject to the same exposure and cycle rules. |
| Workspaces | Resolves the called definition's own grants. In web chat, it also carries the current project and shared run grants, excluding the caller's private folder. Read-only restrictions remain in force. |
| Compaction | Uses the called definition's compaction setting and reducer. |
| Local-only posture | Inherits the initiating run's air gap and can tighten it with the called definition's `IsLocalOnly`. It cannot loosen the caller's posture. |
| Memory and skills | Not attached to delegated sub-agent builds, even when enabled or assigned on the called definition. |
| Private notes, Library, task list, and extra request providers | Attached only to the active requested agent, not the delegated build. |

Calling that same definition directly makes it the active requested agent, so its enabled memory, assigned skills, and other active-agent providers apply normally.

## When to use it

| Caller | Task for the specialist |
| --- | --- |
| Support agent | Ask a billing specialist to look up billing information. |
| Writing assistant | Ask a research agent to gather source notes. |
| Project coordinator | Ask a scheduler agent to prepare task instructions. |

> **Caution:**
> Avoid circular delegation patterns. The builder guard prevents infinite construction, but there is no global runtime delegation-depth counter. Each nested agent run receives its own function-loop limits, so do not use the construction guard as a runtime recursion policy.

## Governance and failure limits

Permission to call an agent tool does not bypass the called agent's policies. `AgentToolProvider` or tool search resolves that definition's ordinary tools independently:

- `Deny` tools are omitted.
- In Oscova web chat, `RequireApproval` calls reach the interactive approval loop with the called agent's identity. Admission rechecks the delegation chain, current access, workspace grants, and policy before continuing after an approval.
- On surfaces without a child approval route, approval-required tools are omitted. The explicit Host Shell tool is also omitted there, even if its policy is auto-approve.
- Air-gapped runs omit tools classified as network egress.
- Default and auto-approved tools remain available when otherwise allowed.

When the host supplies agent-specific runtime middleware, it is installed on every built agent. Tool hooks, quotas, workspace validation, tool-failure reporting, and accounting therefore record the called agent's identity rather than treating its work as a tool call by the parent.

| Framework function-loop limit | Per-agent behavior |
| --- | --- |
| Iterations | Up to 40 per request. |
| Consecutive tool errors | Up to three. Tool results omit detailed exception text from the model's view. |

Each nested child invocation is a separate request with the same caps.

## Caching and lifetimes

Oscova normally caches exposed agents in `AgentOrchestrator.AIAgents` for reuse across builds. It caches the requested agent only when all three conditions hold:

- The agent is not exposed.
- The request has no customizers.
- The request permits caching.

Run-specific general builder and options customizers apply only to the requested agent. The per-agent builder customizer applies to exposed agents as well. When present, exposed dependencies are rebuilt and replace their collection entries so host middleware matches the current run. Providers that already captured an earlier child keep that captured instance for their run.

Evict the affected agent or invalidate the agent cache after changing an exposed definition, provider, tools, context, or execution policy. Host save and settings flows perform the relevant invalidation. Integrations that use the public runtime types directly must do so themselves.

## Related articles

- [Custom Agents](references/user-guide-chat-and-agents-custom-agents.md)
- [Shared Agents](references/user-guide-chat-and-agents-shared-agents.md)
- [Tool Policies](references/developer-guide-governance-tool-policies.md)
- AgentDefinition
- AgentBuildRequest
- AgentOrchestrator
- AgentAsToolProvider
- AgentToolProvider
