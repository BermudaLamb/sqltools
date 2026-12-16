namespace SqlTools.SqlBreakdown.Utilities;

/// <summary>
/// What a dialect's strings and comments have beyond standard SQL, for telling them from the code around them (#230).
/// </summary>
[Flags]
public enum SqlTextRules
{
    /// <summary>Strings end at the next quote, and comments are <c>--</c> and <c>/* */</c>.</summary>
    None = 0,

    /// <summary>A backslash in a string takes the next character with it, as in <c>'it\'s'</c>.</summary>
    BackslashEscapes = 1,

    /// <summary><c>#</c> starts a comment that runs to the end of its line.</summary>
    HashComments = 2
}
