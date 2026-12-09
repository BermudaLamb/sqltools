using System.Collections;

namespace SqlTools.SqlBreakdown.Interfaces;

/// <summary>
/// Represents a SQL statement breakdown that can be composed and rendered as SQL.
/// </summary>
public interface ISqlBreakdown : ICloneable
{
    /// <summary>
    /// Gets or sets the setup clauses to execute before the main statement.
    /// </summary>
    List<string> SetupClauses { get; set; }

    /// <summary>
    /// Gets or sets the raw/original SQL statement before parsing and breakdown.
    /// </summary>
    /// <remarks>
    /// This property stores the original SQL text that was parsed to create this breakdown.
    /// It's useful for auditing, logging, and batch statement retrieval.
    /// </remarks>
    string? RawSql { get; set; }

    /// <summary>
    /// Gets a value indicating whether setup clauses are being used.
    /// </summary>
    bool IsUsingSetupClause { get; }

    /// <summary>
    /// Gets or sets the finish clauses to execute after the main statement.
    /// </summary>
    ArrayList FinishClauses { get; set; }

    /// <summary>
    /// Gets a value indicating whether finish clauses are being used.
    /// </summary>
    bool IsUsingFinishClause { get; }

    /// <summary>
    /// Gets the complete SQL statement including optional setup and finish clauses.
    /// </summary>
    /// <param name="includeSetupFinish">Whether to include setup and finish clauses.</param>
    /// <returns>The complete SQL statement string.</returns>
    string GetSql(bool includeSetupFinish = true);
}

