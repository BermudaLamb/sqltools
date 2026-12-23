namespace SqlTools.Breakdowns.LinqToSql;

// Redshift's rules (#182). Redshift is built on PostgreSQL 8, so PostgreSQL's rules are its own, but for what these
// change: its strings read backslash escapes, its current time is GETDATE(), it has SQL Server's NVL, LEN, DATEADD,
// DATEDIFF and CHARINDEX, LISTAGG for STRING_AGG, VARCHAR(MAX) for TEXT, TOP as well as LIMIT, and no ON CONFLICT,
// RETURNING, DISTINCT ON, RANGE frames or worked-out paging.
public static partial class SqlDialectConverter
{
    private sealed partial class Run
    {
        // Redshift's current time: NOW() and CURRENT_TIMESTAMP run only on its leader node.
        private const string RedshiftNow = "GETDATE()";

        private const string RedshiftClock =
            "Redshift's GETDATE() is in the session's time zone, which is UTC unless it's set.";

        // The other dialects' types by Redshift's names for them. Its TEXT is only VARCHAR(256).
        private static readonly Dictionary<string, string> RedshiftTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            ["TEXT"] = "VARCHAR(MAX)",
            ["NTEXT"] = "VARCHAR(MAX)",
            ["CLOB"] = "VARCHAR(MAX)",
            ["STRING"] = "VARCHAR(MAX)",
            ["BYTEA"] = "VARBYTE",
            ["BLOB"] = "VARBYTE",
            ["BYTES"] = "VARBYTE",
            ["INT64"] = "BIGINT",
            ["FLOAT64"] = "DOUBLE PRECISION",
            ["DATETIME2"] = "TIMESTAMP",
            ["DATETIMEOFFSET"] = "TIMESTAMPTZ",
        };

        // The other dialects' functions that Redshift doesn't have, or runs only on its leader node.
        private static readonly HashSet<string> NotInRedshift = new(StringComparer.OrdinalIgnoreCase)
        {
            "AGE", "ARRAY_AGG", "DATENAME", "FORMAT", "GENERATE_SERIES", "GEN_RANDOM_UUID", "JSONB_AGG", "JSONB_BUILD_OBJECT",
            "JSON_AGG", "JSON_BUILD_OBJECT", "NEWID", "REGEXP_MATCHES", "STRING_TO_ARRAY", "TO_JSON", "TO_JSONB", "TRY_CAST",
            "TRY_CONVERT", "UNNEST",
        };

        // Redshift's functions that the others don't have, or have with other arguments.
        private static readonly HashSet<string> OnlyInRedshift = new(StringComparer.OrdinalIgnoreCase)
        {
            "CONVERT_TIMEZONE", "DATE_CMP", "DATE_CMP_TIMESTAMP", "JSON_EXTRACT_ARRAY_ELEMENT_TEXT", "JSON_EXTRACT_PATH_TEXT",
            "JSON_PARSE", "JSON_SERIALIZE", "STRTOL", "TIMEOFDAY",
        };

        private bool ToRedshift => to == SqlDialect.Redshift;

        private bool FromRedshift => from == SqlDialect.Redshift;

        // The dialects whose strings read a backslash as an escape, and keep the escapes of another that does.
        private bool ReadsBackslashEscapes => to is SqlDialect.Snowflake or SqlDialect.Redshift;

        // ---- Text read before the rest ----

        // Redshift's strings as the other dialects write them, before the rules that all of them share.
        private string ReadRedshift(string sql) => new RedshiftSource(Change, escapes: ReadsBackslashEscapes).Read(sql);

        // ---- To Redshift: words ----

        // A word Redshift writes another way, or has no form for, kept as written with why. False for any other.
        private bool ToRedshiftWord(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            var previous = i > 0 ? tokens[i - 1] : (SqlToken?)null;
            var next = i + 1 < tokens.Count ? tokens[i + 1] : (SqlToken?)null;
            if (previous is { } cast && cast.IsSymbol("::") && RedshiftTypes.TryGetValue(t.Value, out var type))
            {
                return ReplaceWord(t, type, edits);
            }

            if (IsDotted(tokens, i)) return false;
            if (IsAny(tokens, i, "CURRENT_TIMESTAMP", "LOCALTIMESTAMP") && !(next is { } open && open.IsSymbol("(")))
            {
                Keep(RedshiftClock);
                return ReplaceWord(t, RedshiftNow, edits);
            }

            var word = t.Value.ToUpperInvariant();
            var why = word switch
            {
                "CONFLICT" when previous is { } on && on.Is("ON") =>
                    "ON CONFLICT has no Redshift form, so it is kept as written. Redshift would use MERGE.",
                "RETURNING" => "RETURNING has no Redshift form, so it is kept as written.",
                "ON" when previous is { } distinct && distinct.Is("DISTINCT") =>
                    "DISTINCT ON has no Redshift form, so it is kept as written. Redshift would number the rows with ROW_NUMBER() and keep the first.",
                "RANGE" or "GROUPS" when IsAny(tokens, i + 1, "BETWEEN", "UNBOUNDED", "CURRENT") =>
                    $"A {word} window frame has no Redshift form, so it is kept as written. Redshift's frames are ROWS only.",
                _ => null,
            };
            if (why is null) return false;

            Keep(why);
            return true;
        }

        // ---- To Redshift: functions ----

        // To Redshift: its current time, the functions it shares with SQL Server, a CAST to another type's name, or one
        // it doesn't have. Returns where to go on, or -1 for a function the others handle.
        private int ToRedshiftFunction(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            if (ToRedshiftWord(tokens, i, edits)) return i + 1;

            var close = SqlQueryModel.Close(tokens, i + 1);
            if (!tokens[close].IsSymbol(")")) return -1;

            var arguments = Arguments(tokens, i, close).Count;
            var name = tokens[i].Value.ToUpperInvariant();
            switch (name)
            {
                case "GETDATE" or "GETUTCDATE" or "SYSDATETIME" or "NOW" or "CURRENT_TIMESTAMP" or "LOCALTIMESTAMP" or "SYSDATE" when arguments == 0:
                    return CurrentTimeInRedshift(tokens, i, close, edits);
                case "CURRENT_DATE" when arguments == 0:
                    return NoBrackets(tokens, i, close, "CURRENT_DATE", edits);
                case "ISNULL" or "IFNULL" when arguments == 2:
                    return RenameCall(tokens, i, "NVL", edits);
                case "NVL" or "NVL2" or "LEN":
                case "DATEADD" or "DATEDIFF" when arguments == 3:
                case "CHARINDEX" when arguments == 2:
                case "CONVERT" when arguments == 2 && !FromMySql:
                    // Redshift has them, with the same arguments. MySQL's CONVERT(value, type) has them the other way round.
                    return i + 1;
                case "DATEPART" when arguments == 2:
                    return RenameCall(tokens, i, "DATE_PART", edits);
                case "EOMONTH" when arguments == 1:
                    return RenameCall(tokens, i, "LAST_DAY", edits);
                case "IIF" or "IFF" when arguments == 3:
                    return CaseWhen(sql, tokens, i, close, edits);
                case "STRING_AGG" when !HasOrder(tokens, i, close):
                    return RenameCall(tokens, i, "LISTAGG", edits);
                case "STRING_AGG":
                    Keep($"{SqlText.Between(sql, tokens, i, close)} has no direct Redshift form, so it is kept as written. Redshift would use LISTAGG(value, separator) WITHIN GROUP (ORDER BY …).");
                    return i + 1;
                case "CAST":
                    return CastToRedshift(sql, tokens, i, close, edits);
                case "CHARINDEX" or "CONVERT" when !FromMySql:
                    return KeepCall(sql, tokens, i);
                default:
                    return NotInRedshift.Contains(name) ? KeepCall(sql, tokens, i) : -1;
            }
        }

        // The current time as Redshift's GETDATE(). Its SYSDATE is the same, but for being the transaction's start.
        private int CurrentTimeInRedshift(List<SqlToken> tokens, int i, int close, List<Edit> edits)
        {
            if (!tokens[i].Is("GETDATE"))
            {
                if (!tokens[i].Is("SYSDATETIME")) Keep(RedshiftClock);
                edits.Add(new Edit(tokens[i].Start, tokens[close].End, RedshiftNow));
                Change($"{tokens[i].Value.ToUpperInvariant()}() → {RedshiftNow}");
            }

            return close + 1;
        }

        // CAST(x AS TEXT) → CAST(x AS VARCHAR(MAX)), for a type of one word. -1 for any other, which the others handle.
        private int CastToRedshift(string sql, List<SqlToken> tokens, int i, int close, List<Edit> edits)
        {
            var at = CastAs(tokens, i, close);
            if (at != close - 2 || !RedshiftTypes.TryGetValue(tokens[close - 1].Value, out var type)) return -1;

            edits.Add(new Edit(tokens[close - 1].Start, tokens[close - 1].End, type));
            Change($"CAST(x AS {SqlText.Between(sql, tokens, close - 1, close - 1)}) → CAST(x AS {type})");
            return i + 1;
        }

        // ---- From Redshift ----

        // A word only Redshift has, kept as written with why. False for any other.
        private bool FromRedshiftWord(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            if (!t.Is("APPROXIMATE") || !IsAny(tokens, i + 1, "COUNT", "PERCENTILE_DISC") || IsDotted(tokens, i)) return false;

            Keep($"APPROXIMATE {tokens[i + 1].Value.ToUpperInvariant()} is Redshift's estimate, which {Name(to)} has no form for, so it is kept as written. Without APPROXIMATE it is counted exactly.");
            return true;
        }

        // A function only Redshift has, or its LISTAGG where the target has none. Returns where to go on, or -1 for a
        // function the others handle.
        private int FromRedshiftFunction(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            if (FromRedshiftWord(tokens, i, edits)) return i + 1;

            var close = SqlQueryModel.Close(tokens, i + 1);
            if (!tokens[close].IsSymbol(")")) return -1;

            var name = tokens[i].Value.ToUpperInvariant();
            if (name == "LISTAGG" && to == SqlDialect.PostgreSql)
            {
                Keep($"{SqlText.Between(sql, tokens, i, close)} has no direct PostgreSQL form, so it is kept as written. PostgreSQL would use STRING_AGG(value, separator ORDER BY …).");
                return i + 1;
            }

            return OnlyInRedshift.Contains(name) ? KeepCall(sql, tokens, i) : -1;
        }

        // A SUPER path's subscript, as the [0] of c.orders[0], which is no other dialect's.
        private void KeepSubscript(string sql, SqlToken t) =>
            Keep($"{sql[t.Start..t.End]} is kept as written, but it's a subscript of a SUPER value in Redshift, which {Name(to)} has no form for.");
    }
}
