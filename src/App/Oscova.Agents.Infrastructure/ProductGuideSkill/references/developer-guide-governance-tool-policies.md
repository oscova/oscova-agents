# Tool policies

Oscova makes two decisions when an agent uses a tool:

1. Tool exposure determines whether the model can see a selected tool and whether the tool requires an approval wrapper.
2. Run approval determines how to handle a request for a wrapped tool.

Selected tools remain subject to approval policy, folder permissions and Offline mode. Encryption of stored conversations does not add a separate agent category.

| Setting | Effect |
| --- | --- |
| `ToolApprovalMode.AutoApprove` | Agent policy. Exposes one tool without an approval wrapper. |
| `ToolApprovalRunMode.AutoApproveRequired` | Run setting. Approves any wrapped tool requested during that run. |



## Declare tool metadata

Reflected tool methods can declare an approval default and a network classification:

```csharp
using System.ComponentModel;
using System.Net.Http.Json;
using Oscova.Agents;
using Oscova.Agents.Policies;

public sealed class StatusToolset(HttpClient client) : IAgentToolset
{
    [AgentTool]
    [DisplayName("publish_status")]
    [Description("Publishes a status message to the configured service.")]
    [ToolPolicy(ApprovalMode = ToolApprovalMode.RequireApproval)]
    [ToolNetworkScope(NetworkScope.Egress)]
    public async Task<string> PublishStatusAsync(
        string message,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        using var response = await client.PostAsJsonAsync(
            "status",
            new { message },
            cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return "Published.";
    }
}
```

`ToolPolicyAttribute` and `ToolNetworkScopeAttribute` apply to methods. If an attribute is absent, the reflected defaults are `ToolApprovalMode.Default` and `NetworkScope.None`.

| Tool behavior | Declaration |
| --- | --- |
| Ordinary and encrypted file writes or edits | These tools declare `AutoApprove` within their existing writable grants. |
| Shell commands, file patches, outbound mutations, or destructive service calls | Normally declare `RequireApproval`. |
| Read-only access to an external service | Classify the tool as `Egress` when its purpose is to contact that service. Read-only access alone does not make it safe. |

## Resolve agent policy

An `AgentToolPolicy` is a sparse override keyed by the tool's qualified wire name:

```csharp
var policies = new[]
{
    new AgentToolPolicy
    {
        ToolName = "file__write",
        ApprovalMode = ToolApprovalMode.Deny
    }
};

var resolver = new ToolPolicyResolver(policies);
var effectiveMode = resolver.GetEffectiveApprovalMode(
    "file__write",
    ToolApprovalMode.AutoApprove);
```

Qualified names join normalized segments with `__`. For example, MCP server `github` and tool `list_issues` produce `github__list_issues`.

Build names with `ToolNaming.BuildQualifiedName`, `ToolNaming.BuildToolsetQualifiedName`, or `ToolNaming.BuildMcpQualifiedName`.

Policy lookup is case-insensitive. Resolution follows these rules:

1. A non-`Default` agent override wins.
2. A missing override, or an explicit `Default`, falls through to the method's declared default.
3. When duplicate policy entries name the same tool, the last entry wins.
4. Blank tool names are ignored.

Only named, non-`Default` entries are persisted as overrides. Returning a tool to `Default` removes the override and restores the declared behavior.

The effective approval modes are:

| Mode | Exposure behavior |
| --- | --- |
| `Default` | Uses the method's declared default. |
| `RequireApproval` | Exposes an approval-wrapped function. |
| `AutoApprove` | Exposes the raw function without a prompt. |
| `Deny` | Omits the tool. |

## Exposure order

The host applies runtime restrictions, then `AgentToolProvider` and `AgentToolResolver` apply policy before tools enter the model context:

1. The qualified name must be in the agent's allowed tool names and must resolve to a registered tool.
2. In air-gapped or local-only mode, an effective `NetworkScope.Egress` tool is omitted.
3. The effective approval mode is resolved from the agent override and declared default.
4. `Deny` omits the tool, `RequireApproval` wraps it, and other modes expose the raw tool.

The resolver skips unknown allowed names. For a called agent, it also omits approval-required tools on surfaces without an approval channel.

Oscova web chat provides that channel for delegated work and identifies the called agent on the approval request. See [Agent as Tool](references/developer-guide-runtime-agent-as-tool.md).

Tool search uses the same eligible set and resolver for pinned tools, search candidates, and newly loaded tools. A denied, or air-gap-filtered tool therefore cannot reappear through `search_tools`. Loaded tools stay available for the rest of the turn and called tools return later in the same thread, but that discovery state is not an approval decision.

## Choose a run approval mode

`ToolApprovalRunMode` applies only after a `RequireApproval` tool produces an approval request:

| Run mode | Approval-request behavior |
| --- | --- |
| `UseAgentPolicy` | Routes the request to the active interactive channel. |
| `AutoApproveRequired` | Approves wrapped calls without prompting. |
| `AutoRejectRequired` | Rejects wrapped calls without prompting. |

An approval or rejection applies to that pending tool call only. It does not rewrite `AgentToolPolicy`, create an "always allow" rule, or automatically decide later calls.

Interactive shell and skill-script approvals include the captured execution target and full arguments. Approving a skill script authorizes the complete script invocation. Commands inside the script do not produce separate approvals.

For background runs, configure `AutoApproveRequired` or `AutoRejectRequired`. A background task cannot wait for an interactive response, so `UseAgentPolicy` rejects a pending approval request.

Approval handling fails closed when a request cannot be routed. Missing channel metadata, cancellation, or a channel timeout does not execute the tool. An unsupported approval channel surfaces an error instead of silently approving the call.

> **Caution:**
> Auto-approval can execute every approval-wrapped tool available to the run. Host shell commands then run with Oscova's operating-system account permissions and can change that machine. Review the agent's allowed tools, credentials, network access, and workspace access before enabling it.

## Classify network access

`NetworkScope` describes why a tool uses the network:

| Scope | Meaning in tool filtering |
| --- | --- |
| `None` | The tool does not use the network. |
| `Incidental` | The tool performs local work that may reach the network as a side effect, such as a shell command. |
| `Egress` | The tool's purpose is outbound network access. |

Air-gapped filtering omits `Egress` tools. It does not omit `None` or `Incidental` tools solely because of their classification, so those tools still need their normal approval, sandbox, path, and input controls.

| Network scope operation | Result |
| --- | --- |
| `AgentToolCollection.TrySetNetworkScope` | Replaces a registered tool's effective classification. |
| `GetNetworkScope` | Returns the effective scope used for filtering. |
| `GetDeclaredNetworkScope` | Returns the source-declared scope for auditing. |

Network scope is governance metadata, not a firewall. A tool must still validate credentials, URLs, identifiers, and request bodies, and the execution environment must enforce any required network isolation.

## Missing and malformed policy data

| Persisted policy | Behavior |
| --- | --- |
| Missing or blank | No agent overrides. Declared tool defaults apply. |
| Blank tool name | Oscova ignores the entry. |
| Unregistered tool name | The policy cannot make the tool available. |

Malformed persisted YAML produces a load error. Keep that error visible so the operator can correct the policy. It must never grant implicit approval.

`AgentToolPolicy` is a policy model, not an input validator. Custom hosts that construct policies from untrusted data should reject undefined enum values before creating the resolver.

## Related articles

- [Toolsets](references/developer-guide-toolsets-toolsets.md)
- [Workspace Path Safety](references/developer-guide-governance-workspace-path-safety.md)
- [Tool Governance](references/user-guide-concepts-tool-governance.md)
