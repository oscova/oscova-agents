namespace Oscova.Agents.Host.Server.Hubs;

internal static class HubGroupNames
{
    public static string ForUser(string userId) => $"user:{userId}";
}
