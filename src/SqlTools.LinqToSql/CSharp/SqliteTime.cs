using System.Text;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>
/// SQLite's current time, in the other dialects (#180). <c>CURRENT_TIMESTAMP</c> and <c>datetime('now')</c> are UTC
/// in SQLite, where the others' current time is local; <c>datetime('now', 'localtime')</c> is SQLite's local one.
/// </summary>
internal static class SqliteTime
{
    private const string DateTimeName = "DATETIME";
    private const string DateName = "DATE";
    private const string TimeName = "TIME";

    private static readonly Dictionary<(SqlDialect To, string Function), (string Utc, string Local)> Forms = new()
    {
        [(SqlDialect.SqlServer, DateTimeName)] = ("GETUTCDATE()", "GETDATE()"),
        [(SqlDialect.SqlServer, DateName)] = ("CAST(GETUTCDATE() AS DATE)", "CAST(GETDATE() AS DATE)"),
        [(SqlDialect.SqlServer, TimeName)] = ("CAST(GETUTCDATE() AS TIME)", "CAST(GETDATE() AS TIME)"),
        [(SqlDialect.PostgreSql, DateTimeName)] = ("(NOW() AT TIME ZONE 'UTC')", "NOW()"),
        [(SqlDialect.PostgreSql, DateName)] = ("CAST(NOW() AT TIME ZONE 'UTC' AS DATE)", "CURRENT_DATE"),
        [(SqlDialect.PostgreSql, TimeName)] = ("CAST(NOW() AT TIME ZONE 'UTC' AS TIME)", "LOCALTIME"),
        // Snowflake's SYSDATE() is UTC, unlike Oracle's SYSDATE.
        [(SqlDialect.Snowflake, DateTimeName)] = ("SYSDATE()", "CURRENT_TIMESTAMP()"),
        [(SqlDialect.Snowflake, DateName)] = ("CAST(SYSDATE() AS DATE)", "CURRENT_DATE()"),
        [(SqlDialect.Snowflake, TimeName)] = ("CAST(SYSDATE() AS TIME)", "CURRENT_TIME()"),
        [(SqlDialect.Oracle, DateTimeName)] = ("SYS_EXTRACT_UTC(SYSTIMESTAMP)", "SYSTIMESTAMP"),
        [(SqlDialect.Oracle, DateName)] = ("TRUNC(SYS_EXTRACT_UTC(SYSTIMESTAMP))", "TRUNC(SYSDATE)"),
        [(SqlDialect.MySql, DateTimeName)] = ("UTC_TIMESTAMP()", "NOW()"),
        [(SqlDialect.MySql, DateName)] = ("UTC_DATE()", "CURDATE()"),
        [(SqlDialect.MySql, TimeName)] = ("UTC_TIME()", "CURTIME()"),
        // #182: Redshift's clock is the session's time zone, UTC unless it's set; NOW() runs only on its leader node.
        [(SqlDialect.Redshift, DateTimeName)] = ("GETDATE()", "GETDATE()"),
        [(SqlDialect.Redshift, DateName)] = ("TRUNC(GETDATE())", "CURRENT_DATE"),
        [(SqlDialect.Redshift, TimeName)] = ("CAST(GETDATE() AS TIME)", "CAST(GETDATE() AS TIME)"),
    };

    /// <summary>
    /// The current time at <paramref name="tokens"/>[<paramref name="i"/>] as <paramref name="to"/> writes it, and its
    /// last token. Null when it isn't the current time, or <paramref name="to"/> has no form for it.
    /// </summary>
    internal static (string Text, int Last)? Read(List<SqlToken> tokens, int i, SqlDialect to)
    {
        if (tokens[i].Kind != SqlTokenKind.Word || (i > 0 && tokens[i - 1].IsSymbol("."))) return null;

        var name = tokens[i].Value.ToUpperInvariant();
        var called = i + 1 < tokens.Count && tokens[i + 1].IsSymbol("(");
        var function = called ? name : Word(name);
        if (function is null || !Forms.TryGetValue((to, function), out var form)) return null;
        if (!called) return (form.Utc, i);

        var close = SqlQueryModel.Close(tokens, i + 1);
        if (!tokens[close].IsSymbol(")")) return null;

        // A word, such as a column's name, isn't any of these.
        var arguments = tokens.Skip(i + 2).Take(close - i - 2)
            .Select(t => t.Kind == SqlTokenKind.Word ? string.Empty : t.Value.ToLowerInvariant()).ToArray();
        if (arguments is [] or ["now"]) return (form.Utc, close);

        return arguments is ["now", ",", "localtime"] ? (form.Local, close) : null;
    }

    /// <summary>SQLite text with its current times as SQL Server's, which the C# writers know.</summary>
    internal static string AsSqlServer(string sql)
    {
        var tokens = SqlText.Tokens(sql);
        var text = new StringBuilder();
        var at = 0;
        var i = 0;
        while (i < tokens.Count)
        {
            if (Read(tokens, i, SqlDialect.SqlServer) is { } now)
            {
                text.Append(sql, at, tokens[i].Start - at).Append(now.Text);
                at = tokens[now.Last].End;
                i = now.Last;
            }

            i++;
        }

        return text.Append(sql, at, sql.Length - at).ToString();
    }

    // The function that a word without brackets is short for.
    private static string? Word(string name) => name switch
    {
        "CURRENT_TIMESTAMP" => DateTimeName,
        "CURRENT_DATE" => DateName,
        "CURRENT_TIME" => TimeName,
        _ => null,
    };
}
