using Microsoft.Extensions.AI;
using Oscova.Agents.Runtime;

namespace Oscova.Agents.Core.Mcp
{
    public interface IMcpServerHub : IAsyncDisposable
    {
        IReadOnlyList<AIFunction> Tools { get; }

        /// <summary>
        /// Per-tool metadata keyed by qualified tool name.
        /// Provides the original tool name, server name, and declared network scope.
        /// </summary>
        IReadOnlyDictionary<string, ExternalToolMetadata> ToolMetadata { get; }

        /// <summary>
        /// Refreshes consumers when the listed tools change.
        /// </summary>
        Action? ToolCollectionChanged { get; set; }

        /// <summary>Starts listing each server's tools and returns without waiting for any of them.</summary>
        void LoadTools(IEnumerable<McpServerConfig> servers);

        Task<McpServerConnectionResult> AddServerAsync(McpServerConfig server, CancellationToken cancellationToken);

        Task RemoveServerAsync(Guid serverId, CancellationToken cancellationToken);
    }
}
