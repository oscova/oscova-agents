using Oscova.Agents.Core.Notifications;

namespace Oscova.Agents.Core.ApiContracts.Channels;

/// <summary>Returns one user's saved channel agent and current status without credentials.</summary>
public sealed record ChannelConfiguration(string? AgentId, ChannelStatus Status);
