using System.Globalization;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>Makes a SQLite query's breakdown one the LINQ and entity writers can read (#180).</summary>
internal static class SqliteQuery
{
    /// <summary>
    /// A copy of a SQLite query in plain SQL, with a name for each <c>?</c> and <c>?1</c> that C# can use:
    /// <c>@p1</c>, <c>@p2</c> … by the number SQLite gives it, and <c>@skip</c> and <c>@take</c> in its LIMIT.
    /// SQLite's current time, which is UTC, is written as SQL Server's.
    /// </summary>
    internal static SqlServerQueryBreakdown AsStandard(SqlServerQueryBreakdown query)
    {
        var all = StandardQuery.Text(query);
        var names = new Dictionary<int, string>();
        string? page = null;

        string Positional(int number, string _)
        {
            if (!names.TryGetValue(number, out var name))
            {
                name = "@" + StandardQuery.Free(page ?? $"p{number}", all);
                names[number] = name;
            }

            return name;
        }

        var source = new SqliteSource(Positional);
        string Read(string sql) => SqliteTime.AsSqlServer(source.Read(sql));

        string Paging(string name, string sql)
        {
            page = name;
            return Read(sql);
        }

        var standard = StandardQuery.Copy(query, Read, sql => Paging("skip", sql), sql => Paging("take", sql));
        foreach (var (key, value) in query.GetMergedParameters())
        {
            var numbered = key[0] == '?' && int.TryParse(key.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                ? names.GetValueOrDefault(number)
                : null;
            standard.Parameters[numbered ?? key] = value;
        }

        return standard;
    }
}
