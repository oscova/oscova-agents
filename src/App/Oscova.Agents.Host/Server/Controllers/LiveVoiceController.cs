using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Oscova.Agents.Host.Server.Security;
using Oscova.Agents.Host.Services;
using Oscova.Agents.Infrastructure.Users;
using Oscova.Agents.Secrets;
using Oscova.Agents.Speech;
using System.Net.WebSockets;
using System.Threading.Channels;

namespace Oscova.Agents.Host.Server.Controllers;

/// <summary>Accepts paired microphone and speaker audio only for the chat circuit that opened the session.</summary>
[ApiController, Authorize, RequireUnlockedVault, Route("api/live-voice")]
public sealed class LiveVoiceController(UserServiceManager users, IMemoryCache cache, IServiceScopeFactory scopes,
    IContentProtector vault, ILogger<LiveVoiceController> logger) : UserScopeControllerBase(users)
{
    [HttpGet("{id:guid}")]
    public async Task Stream(Guid id, CancellationToken ct)
    {
        if (!HttpContext.WebSockets.IsWebSocketRequest || Request.Headers.Origin != $"{Request.Scheme}://{Request.Host}")
        { Response.StatusCode = StatusCodes.Status400BadRequest; return; }

        if (!cache.TryGetValue((typeof(LiveVoiceCapture), id), out LiveVoiceCapture? capture) ||
            capture is null || capture.UserId != GetUserId())
        { Response.StatusCode = StatusCodes.Status404NotFound; return; }

        var user = await GetUserScopeAsync(ct);
        async Task<bool> HasAccess(CancellationToken token)
        {
            await BrowserViewerAccess.RequireAsync(User, cache, scopes);
            if (!vault.IsAvailable(user.UserId) || user.LiveVoice is null) { return false; }

            // A new chat starts listening before its first question creates a saved thread.
            if (!capture.SavedThread) { return true; }

            return await user.ChatThreadRepository.ThreadExistsAsync(user.UserId, capture.ThreadId, token) &&
                !await user.ChatThreadRepository.IsArchivedAsync(user.UserId, capture.ThreadId, token);
        }

        if (!await HasAccess(ct) || capture.Attach() is not { } sessionToken)
        { Response.StatusCode = StatusCodes.Status403Forbidden; return; }

        using var socket = await HttpContext.WebSockets.AcceptWebSocketAsync();
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(ct, sessionToken);
        // Final transcription may take seconds. Acoustic processing and playback feedback must keep up with the microphone.
        var events = Channel.CreateBounded<LiveVoiceFrame>(8);
        var notifications = NotifyAsync();
        var authorization = CheckAccessAsync();
        var bytes = new byte[1280];
        try
        {
            while (!ended.IsCancellationRequested)
            {
                int count = 0;
                ValueWebSocketReceiveResult message;
                do
                {
                    if (count == bytes.Length) { throw new InvalidDataException("Live Voice frame exceeds 1,280 bytes."); }

                    message = await socket.ReceiveAsync(bytes.AsMemory(count), ended.Token);
                    if (message.MessageType == WebSocketMessageType.Close) { return; }

                    if (message.MessageType != WebSocketMessageType.Binary) { throw new InvalidDataException("Expected a binary audio frame."); }

                    count += message.Count;
                } while (!message.EndOfMessage);

                if (count != bytes.Length) { throw new InvalidDataException("Expected 320 microphone and 320 speaker samples."); }

                var frame = capture.Process(bytes);
                if (frame.PossibleSpeech || frame.ConfirmedSpeech)
                {
                    await socket.SendAsync(frame.ConfirmedSpeech ? (byte[]) [2] : [1], WebSocketMessageType.Binary, true, ended.Token);
                }

                if ((frame.Wake || frame.ConfirmedSpeech || frame.Utterance is not null) && !events.Writer.TryWrite(frame))
                { throw new InvalidDataException("Live Voice could not process speech in real time."); }
            }
        }
        catch (OperationCanceledException) when (ended.IsCancellationRequested) { }
        catch (WebSocketException ex) { logger.LogDebug(ex, "Live Voice socket closed."); }
        finally
        {
            cache.Remove((typeof(LiveVoiceCapture), id));
            capture.Dispose();
            events.Writer.TryComplete();
            await ended.CancelAsync();
            await Task.WhenAll(notifications, authorization);

            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                try { await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, ct); }
                catch (WebSocketException ex) { logger.LogDebug(ex, "Live Voice peer disconnected."); }
            }
        }

        async Task NotifyAsync()
        {
            try
            {
                await foreach (var item in events.Reader.ReadAllAsync(ended.Token)) { await capture.NotifyAsync(item); }
            }
            catch (OperationCanceledException) when (ended.IsCancellationRequested) { }
            finally { await ended.CancelAsync(); }
        }

        async Task CheckAccessAsync()
        {
            try
            {
                using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
                while (await timer.WaitForNextTickAsync(ended.Token) && await HasAccess(ended.Token)) { }
            }
            catch (OperationCanceledException) when (ended.IsCancellationRequested) { }
            catch (UnauthorizedAccessException) { }
            finally { await ended.CancelAsync(); }
        }
    }
}
