# Runtime hooks

Use hooks for policy checks, audits, and automation at specific stages of an agent run. Each kind has a different trust boundary and direction:

| Surface | Direction | Purpose |
| --- | --- | --- |
| Runtime hook contracts | Inside an embedding host | Represent lifecycle events and normalized allow or deny results. |
| Configured command and HTTP hooks | Outbound from Oscova | Send selected runtime events to an administrator-controlled process or HTTP endpoint. |
| Task webhooks | Inbound to Oscova | Let an authenticated external caller start a webhook-enabled task and poll its status. |

A task webhook starts work through an HTTP API. A configured runtime hook observes or blocks work Oscova is preparing to perform.

## Use the public runtime contracts

The reusable `Oscova.Agents` project exposes the runtime hook vocabulary under `Oscova.Agents.Hooks`.

Send a `HookDispatchRequest` to `IAgentHookDispatcher.DispatchAsync` from your embedding host. Include:

- A `HookEnvelope` with the event and its context.
- `IsBlocking`, which tells the caller whether a deny decision can stop that lifecycle event.

Read the dispatcher's `HookDispatchResult`:

| Property | Meaning |
| --- | --- |
| `Decision` | `Allow` or `Deny`. |
| `Reason` and `Message` | Optional machine-readable reason and human-readable message. |
| `IsTransportFailure` | Distinguishes a handler failure from an explicit policy decision. |

Your embedding host chooses the transport (command or HTTP), handler order, timeout, and failure mapping. It also selects the handlers. The configured Oscova host implements this contract.

### Event set and blocking behavior

| `HookEventKind` | When it occurs | Blocking |
| --- | --- | --- |
| `TaskStart` | Before a scheduled, manual, chained, or externally triggered task begins work. | Yes |
| `TaskComplete` | After a task completes successfully. | No |
| `TaskFailed` | After a task fails, is cancelled, or is denied. | No |
| `SessionStart` | When a new agent conversation session starts. | No |
| `UserPromptSubmit` | After the user submits a prompt and before model execution. | Yes |
| `PreToolUse` | Before a tool invocation. | Yes |
| `PostToolUse` | After a tool succeeds, fails, or is denied before invocation. | No |

For a blocking request, an embedding host should stop the action when `HookDispatchResult.IsAllowed` is `false`. `HookDeniedException` is the public run-abort exception for carrying the event, optional tool name, message, and reason through an agent run.

Oscova awaits configured observe-only handlers in order, so they can add latency. Their decisions cannot reverse an action or fail a completed stage.

### Implement a dispatcher

This minimal dispatcher blocks one tool at the public contract boundary:

```csharp
using System.Text.Json;
using Oscova.Agents.Hooks;

public sealed class ShellGuardDispatcher : IAgentHookDispatcher
{
    public Task<HookDispatchResult> DispatchAsync(
        HookDispatchRequest request,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var payload = request.Envelope.Event;
        var blocksShell =
            request.IsBlocking &&
            request.Envelope.HookEventName == HookEventKind.PreToolUse &&
            payload.ValueKind == JsonValueKind.Object &&
            payload.TryGetProperty("tool_name", out var toolName) &&
            toolName.GetString() == "shell__exec";

        return Task.FromResult(blocksShell
            ? HookDispatchResult.Deny(
                "Shell execution is disabled by host policy.",
                "shell_disabled")
            : HookDispatchResult.Allow());
    }
}
```

Honor the supplied cancellation token. Caller cancellation is not a hook decision and should propagate to the run.

## Read the envelope

Oscova sends configured command and HTTP handlers schema version 1 as snake-case JSON. It omits null optional properties:

```json
{
  "schema_version": 1,
  "hook_event_name": "UserPromptSubmit",
  "hook_run_id": "4d2f1e0c2a3b4f6e8a9b0c1d2e3f4a5b",
  "timestamp": "2026-07-30T10:00:00.0000000+00:00",
  "event": {
    "chat_thread_id": "thread-id",
    "agent_id": "main",
    "execution_kind": "web_chat"
  },
  "user_id": "user-id",
  "agent_id": "main",
  "chat_thread_id": "thread-id",
  "execution_kind": "web_chat"
}
```

The top-level fields are stable across events:

| Field | Meaning |
| --- | --- |
| `schema_version` | Envelope schema version, currently `1`. |
| `hook_event_name` | A string value from `HookEventKind`. |
| `hook_run_id` | A unique identifier for this hook event dispatch. Matching handlers receive the same value. |
| `timestamp` | UTC creation timestamp. |
| `event` | Event-specific JSON payload. |
| `user_id`, `agent_id` | Associated identifiers when available. |
| `chat_thread_id` | Present for chat activity. |
| `task_id`, `task_run_id` | Present for task and task-tool activity. |
| `execution_kind` | `web_chat`, `channel`, `task_run`, or `unknown`. |

For channel sessions and prompts, find `channel_id` inside `event`. It has no top-level envelope field.

Event payloads contain:

| Events | Event-specific fields |
| --- | --- |
| `SessionStart` | `chat_thread_id`, `agent_id`, `execution_kind`, `channel_id` |
| `UserPromptSubmit` | `chat_thread_id`, `agent_id`, `execution_kind`, `channel_id` |
| `PreToolUse`, `PostToolUse` | `tool_name`, `tool_call_id`, `result_kind`, and chat or task context |
| `TaskStart`, `TaskComplete`, `TaskFailed` | `task_name`, `status`, `trigger_source` |

`PostToolUse.result_kind` is `succeeded`, `failed`, or `denied` when present. The payload reports the outcome without error content or the tool's returned value.

All agents include identity and lifecycle fields. Each event omits its content:

| Event | Fields omitted |
| --- | --- |
| UserPromptSubmit | prompt_text and attachments |
| Tool events | arguments, error_message and reason |
| Task events | parameters, result_summary and error |

> **Warning:**
> Hook envelopes contain identity and lifecycle fields without content. Treat every configured process and HTTP destination as a trusted recipient.

## Configure outbound handlers

On the **Hooks** settings page, configure system-wide command and HTTP handlers. Enable the handler, select at least one event, and supply the options its type requires.



Matching handlers execute sequentially in their saved order:

1. Disabled handlers and handlers that do not select the current event are skipped.
2. A blocking dispatch stops at the first explicit or fail-closed denial. Later matching handlers do not run.
3. A blocking allow or fail-open transport failure continues to the next handler.
4. Observe-only dispatch runs every matching handler. Deny results do not stop the lifecycle.
5. No matching handlers produces an allow result.

| Timeout setting or event | Behavior |
| --- | --- |
| Default | 10 seconds |
| Accepted range | 1 through 300 seconds. Oscova resets an out-of-range stored value to 10 seconds. |
| Handler timeout | Transport failure |
| Caller cancellation | Propagates as cancellation. It produces no allow or deny decision. |

### Command handlers

A command handler can be authored only in the administrator-controlled **Hooks** settings. Oscova starts the configured executable directly with its argument list.

The child process runs on the host, outside the agent command sandbox, without invoking the agent's shell tool. It inherits Oscova's full host environment and can use the configured working directory.

> **Warning:**
> A configured command handler has script-level access to the machine under Oscova's account. This unsandboxed Host authority is intentional. Treat every command as administrator-authored executable code.

Oscova writes one JSON envelope to standard input and then closes the stream. It also supplies:

| Environment variable | Value |
| --- | --- |
| `OSCOVA_HOOK_EVENT_NAME` | Event name. |
| `OSCOVA_HOOK_RUN_ID` | Individual dispatch identifier. |
| `OSCOVA_HOOK_SCHEMA_VERSION` | Envelope schema version. |
| `OSCOVA_HOOK_TIMESTAMP` | Envelope timestamp in round-trip format. |
| `OSCOVA_HOOK_USER_ID` | User identifier, when available. |
| `OSCOVA_HOOK_AGENT_ID` | Agent identifier, when available. |
| `OSCOVA_HOOK_CHAT_THREAD_ID` | Chat thread identifier, when available. |
| `OSCOVA_HOOK_TASK_ID` | Task identifier, when available. |
| `OSCOVA_HOOK_TASK_RUN_ID` | Task run identifier, when available. |
| `OSCOVA_HOOK_EXECUTION_KIND` | Runtime channel. |

Oscova reads standard output first. A valid decision object takes precedence over the exit code. Nonblank malformed JSON or an object without a decision causes an `invalid_response` transport failure. Only empty output falls back to the exit code:

| Exit code | Result |
| --- | --- |
| `0` | Allow |
| `2` | Deny, using standard error or standard output as the message |
| `3` | Deny because deferral is unsupported |
| Any other non-zero value | Transport failure |

Write only the decision JSON to standard output. Send diagnostics to standard error so extra text does not make the JSON unusable. On timeout, Oscova attempts to terminate the entire child process tree before applying the configured failure mode.

### HTTP handlers

An HTTP handler requires an absolute URL and always sends `POST` with the envelope as JSON. In addition to configured static and secret headers, the request includes:

- `X-Oscova-Hook-Event-Name`
- `X-Oscova-Hook-Run-Id`
- `X-Oscova-Hook-Schema-Version`
- `X-Oscova-Hook-Timestamp`
- `X-Oscova-Hook-User-Id`
- `X-Oscova-Hook-Agent-Id`
- `X-Oscova-Hook-Chat-Thread-Id`
- `X-Oscova-Hook-Task-Id`
- `X-Oscova-Hook-Task-Run-Id`
- `X-Oscova-Hook-Execution-Kind`

Optional context headers are omitted when their value is unavailable.

Static header values are stored with the hook configuration. Header names must be nonblank and unique across static and secret headers.

1. Configure the system credential before enabling the handler.
2. Store the header name and credential reference in the secret header. Oscova resolves the plaintext when it sends the request.

If the referenced secret or field has no value, Oscova returns a `missing_secret` transport failure without sending the request. The configured failure mode determines whether a blocking event continues.

## Return a decision

Command standard output and successful HTTP responses accept the same case-insensitive decision values:

```json
{ "decision": "allow" }
```

```json
{
  "decision": "deny",
  "reason": "policy_denied",
  "message": "This action is blocked by policy."
}
```

`reason` and `message` are optional. `defer` is recognized but unsupported, so it becomes a deny result with reason `deferral_not_supported`.

Response handling is transport-specific:

| Response | Outcome |
| --- | --- |
| Successful HTTP response, empty or whitespace-only body | Allow. |
| Nonblank malformed JSON, JSON `null`, or an object with a missing or blank decision | `invalid_response` transport failure. |
| Successful HTTP response, unsupported decision | Transport failure. |
| Non-success HTTP status | Transport failure. The response body or reason phrase supplies the diagnostic message. |
| Empty command standard output | Fall back to the exit code. |
| Invalid, nonblank command output | Transport failure, even if the process exits with `0`. |

An explicit deny always denies a blocking event, regardless of `HookFailureMode`. Failure mode applies only to transport or handler failures:

- `FailOpen` converts the failure to allow.
- `FailClosed` converts the failure to deny.

If the configured Oscova host cannot create its dispatcher scope, no handler or per-hook failure mode is available. That infrastructure failure denies blocking events and allows observe-only events.

Transport failures and handler exceptions are logged with the hook and event context. Blocking denials preserve the handler message and reason so chat or task execution can report why work stopped. For observe-only events, failures are logged but do not change the run outcome.

## Validate external-trigger parameters in an embedding host

Use `TaskExternalTriggerValidator` when your host accepts values for an `AgentTaskDefinition` with an enabled external trigger. Pass the task definition and an `IReadOnlyDictionary<string, JsonElement>`. The validator:

1. Matches supplied names without regard to case.
2. Checks each declared JSON value kind and required parameter.
3. Clones accepted values and returns them as an `IReadOnlyDictionary<string, JsonElement>` keyed by the declared names.

Validation failures throw `TaskExternalTriggerValidationException`. Use its `FailureKind`, `ParameterName`, and `ExpectedKind` properties as neutral facts. Your host maps those facts to its own response status and wording.

Pass validated values to `TaskInstructionRenderer` to render the instruction as a prompt template.

| Input | Rendering |
| --- | --- |
| Trigger values | Available under `parameters`, as in `{{parameters.<name>}}`. The renderer never parses these values as a template. |
| Other placeholders | Empty |
| Strings | Text without JSON quotes |
| Other JSON values, including objects and arrays | Raw JSON |

```csharp
using System;
using System.Collections.Generic;
using System.Text.Json;
using Oscova.Agents.Tasks;

var task = new AgentTaskDefinition
{
    Instruction = "Deploy {{parameters.branch}} with {{parameters.options}}.",
    ExternalTrigger = new TaskExternalTrigger
    {
        IsEnabled = true,
        Parameters =
        [
            new TaskExternalParameter
            {
                Name = "branch",
                Kind = TaskExternalParameterKind.String,
                IsRequired = true
            },
            new TaskExternalParameter
            {
                Name = "options",
                Kind = TaskExternalParameterKind.Json
            }
        ]
    }
};

var supplied = new Dictionary<string, JsonElement>
{
    ["BRANCH"] = JsonSerializer.SerializeToElement("main"),
    ["options"] = JsonSerializer.SerializeToElement(new { dryRun = true })
};

try
{
    var validated = TaskExternalTriggerValidator.ValidateParameters(task, supplied);
    Console.WriteLine(TaskInstructionRenderer.Render(task.Instruction, validated));
}
catch (TaskExternalTriggerValidationException exception)
{
    switch (exception.FailureKind)
    {
        case TaskExternalTriggerValidationFailureKind.TriggerDisabled:
        case TaskExternalTriggerValidationFailureKind.UnknownParameter:
        case TaskExternalTriggerValidationFailureKind.ParameterKindMismatch:
        case TaskExternalTriggerValidationFailureKind.RequiredParameterMissing:
            Console.Error.WriteLine(JsonSerializer.Serialize(new
            {
                exception.FailureKind,
                exception.ParameterName,
                exception.ExpectedKind
            }));
            break;
        default:
            throw new ArgumentOutOfRangeException(nameof(exception));
    }
}
```

These framework rules do not authenticate callers, authorize task access, define an endpoint, queue work, schedule runs, or execute the task. The embedding host owns those responsibilities.

## Call inbound task webhooks

To start a task through the authenticated inbound API, enable the target task and **Allow external webhook trigger**. The task must exist.

```http
POST /api/hooks/tasks/{slug}/runs
Authorization: Bearer <token>
Content-Type: application/json

{
  "parameters": {
    "customer": "Contoso"
  }
}
```

| Request requirement | What to supply |
| --- | --- |
| Task slug | Use the complete owner-qualified `{slug}`, such as `{ownerUserId}-nightly-build`, with the existing 80-character URL normalization. The task editor shows the complete endpoint. |
| Bearer token | Use an enabled task webhook key with the `tasks:run` scope. Its allowlist must include the complete normalized slug. An empty list authorizes no tasks. |
| Task owner | Oscova checks duplicate names within the owner's unlocked definitions. Webhook callers cannot access a locked owner. |

The plaintext token is shown only when the key is created. Later management responses expose metadata and a prefix, not the plaintext token or its stored hash.

Trigger responses use:

| Status | Meaning |
| --- | --- |
| `202 Accepted` | The scheduler accepted the run and returned `taskId`, `runId`, `status`, `message`, and a relative `statusUrl`. |
| `400 Bad Request` | Supplied parameters are missing or do not match the task's external parameter definitions. |
| `401 Unauthorized` | The bearer token is missing, invalid, deleted, or disabled. |
| `403 Forbidden` | The valid key lacks `tasks:run` or does not allow the normalized task slug. |
| `404 Not Found` | The task is unavailable, disabled, or not enabled for external triggers. |
| `409 Conflict` | The task owner's vault is locked, the slug is ambiguous, or the scheduler cannot start another run. |

1. The webhook returns `202` when the scheduler accepts the run.
2. When execution begins, the blocking `TaskStart` hook runs. If it denies the task, Oscova saves the run as failed.
3. The task owner can read the error through the authenticated Tasks API. The webhook status endpoint exposes status metadata without result or error content.

Poll the returned URL with the same bearer token:

```http
GET /api/hooks/tasks/{slug}/runs/{runId}
Authorization: Bearer <token>
```

The status response retains taskId, runId, status, triggerSource, startedAt and completedAt. resultSummary and error are omitted without opening encrypted run content. Scope and slug authorization are checked again on every poll.

## API reference

- HookEventKind
- HookEnvelope
- HookDispatchRequest
- HookDispatchResult
- HookDecision
- HookFailureMode
- IAgentHookDispatcher
- HookDeniedException
- TaskExternalTriggerValidator
- TaskInstructionRenderer
- TaskExternalTriggerValidationException
- TaskExternalTriggerValidationFailureKind

## Related articles

- [Agent Runtime](references/developer-guide-runtime-agent-runtime.md)
- [Hooks Settings](references/user-guide-settings-and-admin-hooks.md)
- [Agent Tasks](references/user-guide-automation-agent-tasks.md)
- [Tool Policies](references/developer-guide-governance-tool-policies.md)
