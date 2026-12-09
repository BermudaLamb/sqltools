namespace SqlTools.SqlBreakdown.Utilities;

/// <summary>
/// Shared defaults for <see cref="System.Text.RegularExpressions.Regex"/> usage across the SQL tools.
/// </summary>
public static class RegexDefaults
{
    /// <summary>
    /// Default match timeout applied to regular expressions to guard against catastrophic
    /// backtracking / ReDoS denial-of-service attacks (SonarQube rule S6444). Regular expressions
    /// in this library process arbitrary SQL text, so every pattern is given a bounded execution time.
    /// </summary>
    public static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);
}
