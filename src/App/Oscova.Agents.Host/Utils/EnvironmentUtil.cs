namespace Oscova.Agents.Host.Utils
{
    /// <summary>
    /// Environment helpers.
    /// </summary>
    public static class EnvironmentUtil
    {
        /// <summary>Returns current process environment-variable names only.</summary>
        public static IReadOnlyList<string> GetEnvironmentVariableNames() =>
            [.. Environment.GetEnvironmentVariables().Keys
                .Cast<string>()
                .OrderBy(name => name, StringComparer.Ordinal)];
    }
}
