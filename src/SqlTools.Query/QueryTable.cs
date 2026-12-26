using System.Text.Json.Serialization;

namespace SqlTools.Query;

/// <summary>The table a query starts from (FROM), and the short name its columns are given with.</summary>
public sealed class QueryTable
{
    /// <summary>A table, such as dbo.Orders, and its short name, such as o.</summary>
    /// <param name="table">The table's name, with its schema (and database) in front if it needs them: Orders, dbo.Orders or sales.dbo.Orders.</param>
    /// <param name="alias">The short name to give it, such as o; leave it out to use the table's own name.</param>
    [JsonConstructor]
    public QueryTable(string table, string? alias = null)
    {
        Table = SqlNames.CheckTable(table, nameof(table));
        Alias = SqlNames.CheckAlias(alias, nameof(alias));
    }

    /// <summary>The table's name, such as dbo.Orders.</summary>
    public string Table { get; }

    /// <summary>The table's short name, such as o; empty when it has none.</summary>
    public string Alias { get; }
}
