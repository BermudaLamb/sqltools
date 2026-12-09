namespace SqlTools.SqlBreakdown.Enums.SQL;

/// <summary>
/// Specifies the type of SQL trigger.
/// </summary>
[Flags]
public enum TriggerTypes
{
    /// <summary>
    /// Trigger fires after the action.
    /// </summary>
    After = 1,

    /// <summary>
    /// Trigger fires instead of the action.
    /// </summary>
    InsteadOf = 2,

    /// <summary>
    /// Both after and instead of triggers.
    /// </summary>
    Both = 3
}
