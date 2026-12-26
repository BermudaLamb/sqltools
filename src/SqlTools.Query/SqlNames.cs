namespace SqlTools.Query;

/// <summary>
/// The names a <see cref="QueryConfig"/> can hold: tables, aliases and columns. Each part is a plain name
/// (letters, digits, _ and $, not starting with a digit), so it can be written into SQL as it is, or quoted,
/// in every dialect, and nothing else can get into the SQL through it.
/// </summary>
internal static class SqlNames
{
    internal static bool IsPlain(string? name) =>
        !string.IsNullOrEmpty(name)
        && name.Length <= 128
        && (char.IsAsciiLetter(name[0]) || name[0] == '_')
        && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '$');

    /// <summary>A name's parts, split at its dots; null when one of them isn't plain.</summary>
    internal static string[]? Parts(string? name, int most)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var parts = name.Trim().Split('.');
        return parts.Length <= most && Array.TrueForAll(parts, IsPlain) ? parts : null;
    }

    internal static string CheckTable(string table, string parameter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        return Parts(table, 3) is not null
            ? table.Trim()
            : throw new ArgumentException($"A table is a plain name, with its schema in front if it needs one, such as dbo.Orders; not '{table}'.", parameter);
    }

    internal static string CheckAlias(string? alias, string parameter)
    {
        if (string.IsNullOrWhiteSpace(alias))
        {
            return string.Empty;
        }

        return IsPlain(alias.Trim())
            ? alias.Trim()
            : throw new ArgumentException($"A table's short name is a plain name, such as o; not '{alias}'.", parameter);
    }

    internal static string CheckColumn(string column, string parameter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(column);
        return Parts(column, 2) is not null
            ? column.Trim()
            : throw new ArgumentException($"A column is a plain name, with its table's short name in front, such as o.Total; not '{column}'.", parameter);
    }

    internal static string CheckColumnOrName(string column, string parameter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(column);
        return column.Trim();
    }
}
