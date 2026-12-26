using System.Text.Json.Serialization;

namespace SqlTools.Query;

/// <summary>A column to sort the results by (ORDER BY).</summary>
public sealed class Sort
{
    /// <summary>Sorts by a column, or by the name of a <see cref="Row"/> or <see cref="Value"/>.</summary>
    /// <param name="column">A column, such as o.OrderDate, or a row's or value's name, such as Revenue.</param>
    /// <param name="direction">Asc for A to Z and oldest first; Desc for the other way.</param>
    [JsonConstructor]
    public Sort(string column, SortDirection direction = SortDirection.Asc)
    {
        Column = SqlNames.CheckColumnOrName(column, nameof(column));
        Direction = direction;
    }

    /// <summary>The column, or the row's or value's name.</summary>
    public string Column { get; }

    /// <summary>The direction to sort it in.</summary>
    public SortDirection Direction { get; }
}
