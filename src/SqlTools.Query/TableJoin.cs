using System.Text.Json.Serialization;

namespace SqlTools.Query;

/// <summary>A table joined to the ones before it (JOIN … ON …).</summary>
public sealed class TableJoin
{
    /// <summary>A table to join, its short name, and how its rows match the rows before.</summary>
    /// <param name="type">How it's joined: Inner, Left, Right, Full or Cross.</param>
    /// <param name="table">The table's name, such as dbo.Orders.</param>
    /// <param name="alias">Its short name, such as o; leave it empty to use the table's own name.</param>
    /// <param name="on">
    /// How its rows match: columns compared, joined with AND, such as <c>o.CustomerId = c.CustomerId</c>.
    /// A Cross join has none.
    /// </param>
    [JsonConstructor]
    public TableJoin(JoinType type, string table, string? alias, string? on)
    {
        Type = type;
        Table = SqlNames.CheckTable(table, nameof(table));
        Alias = SqlNames.CheckAlias(alias, nameof(alias));
        if (type == JoinType.Cross)
        {
            if (!string.IsNullOrWhiteSpace(on))
            {
                throw new ArgumentException("A cross join has no ON: it pairs every row with every row.", nameof(on));
            }

            On = null;
        }
        else
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(on);
            JoinCondition.Check(on, nameof(on));
            On = on;
        }
    }

    /// <summary>How it's joined.</summary>
    public JoinType Type { get; }

    /// <summary>The table's name, such as dbo.Orders.</summary>
    public string Table { get; }

    /// <summary>Its short name, such as o; empty when it has none.</summary>
    public string Alias { get; }

    /// <summary>How its rows match the rows before, such as o.CustomerId = c.CustomerId; null for a cross join.</summary>
    public string? On { get; }
}
