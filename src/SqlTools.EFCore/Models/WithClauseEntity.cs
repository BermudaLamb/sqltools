namespace SqlTools.EFCore.Models;

/// <summary>
/// Represents a WITH clause (Common Table Expression) entity for Entity Framework Core mapping.
/// </summary>
public class WithClauseEntity
{
    /// <summary>
    /// Gets or sets the unique identifier for this WITH clause.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the parent query breakdown entity.
    /// </summary>
    public int QueryBreakdownEntityId { get; set; }

    /// <summary>
    /// Gets or sets the name of the CTE (Common Table Expression).
    /// </summary>
    public string CteName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the column list for the CTE (optional).
    /// </summary>
    public string? ColumnList { get; set; }

    /// <summary>
    /// Gets or sets the definition/query of the CTE.
    /// </summary>
    public string CteDefinition { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the order of this CTE in the WITH clause.
    /// </summary>
    public int OrderIndex { get; set; }

    /// <summary>
    /// Navigation property to the parent QueryBreakdownEntity.
    /// </summary>
    public virtual QueryBreakdownEntity? QueryBreakdownEntity { get; set; }
}
