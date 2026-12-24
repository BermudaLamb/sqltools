using System.Globalization;

namespace SqlTools.Breakdowns.LinqToSql;

// BigQuery's rules (#181), for GoogleSQL. Its strings read backslash escapes, as MySQL's do, its names go in backticks,
// with project.dataset.table in one pair, and its parameters are @name and ?.
public static partial class SqlDialectConverter
{
    private sealed partial class Run
    {
        // An OFFSET needs a LIMIT in BigQuery: the most rows an INT64 can count.
        private const string BigQueryAllRows = "9223372036854775807";

        private const string BigQueryDateAdd =
            "BigQuery's DATE_ADD takes a DATE. For a DATETIME or a TIMESTAMP it would be DATETIME_ADD or TIMESTAMP_ADD.";

        // The parts of a day that TIMESTAMP_ADD takes, and DATE_ADD doesn't.
        private static readonly HashSet<string> TimeParts = new(StringComparer.OrdinalIgnoreCase) { "hour", "minute", "second" };

        // The other dialects' functions that BigQuery has by another name, with the same arguments.
        private static readonly Dictionary<string, string> BigQueryNames = new(StringComparer.OrdinalIgnoreCase)
        {
            ["NVL"] = "IFNULL",
            ["IIF"] = "IF",
            ["IFF"] = "IF",
            ["LEN"] = "LENGTH",
            ["UCASE"] = "UPPER",
            ["LCASE"] = "LOWER",
            ["DATALENGTH"] = "BYTE_LENGTH",
            ["OCTET_LENGTH"] = "BYTE_LENGTH",
            ["LENGTHB"] = "BYTE_LENGTH",
        };

        // The other dialects' functions that BigQuery doesn't have, or has with other arguments.
        private static readonly HashSet<string> NotInBigQuery = new(StringComparer.OrdinalIgnoreCase)
        {
            "ADD_MONTHS", "CHARINDEX", "CONVERT", "DATEDIFF", "DATENAME", "DATEPART", "DATE_FORMAT", "DATE_PART", "DATE_TRUNC", "DECODE",
            "EOMONTH", "FORMAT", "GENERATE_SERIES", "GROUP_CONCAT", "LISTAGG", "LOCATE", "MONTHS_BETWEEN", "NEWID", "NVL2", "PATINDEX",
            "SPLIT_PART", "STR_TO_DATE", "STUFF", "TIMESTAMPADD", "TIMESTAMPDIFF", "TO_CHAR", "TO_DATE", "TO_NUMBER", "TRY_CONVERT",
        };

        // BigQuery's functions that the others don't have, or have with other arguments.
        private static readonly HashSet<string> OnlyInBigQuery = new(StringComparer.OrdinalIgnoreCase)
        {
            "APPROX_COUNT_DISTINCT", "ARRAY", "ARRAY_LENGTH", "BYTE_LENGTH", "COUNTIF", "CURRENT_DATETIME", "DATETIME_DIFF", "DATETIME_TRUNC",
            "DATE_DIFF", "DATE_TRUNC", "DIV", "FARM_FINGERPRINT", "FORMAT", "FORMAT_DATE", "FORMAT_DATETIME", "FORMAT_TIMESTAMP",
            "GENERATE_ARRAY", "GENERATE_DATE_ARRAY", "LOGICAL_AND", "LOGICAL_OR", "PARSE_DATE", "PARSE_DATETIME", "PARSE_TIMESTAMP",
            "REGEXP_CONTAINS", "REGEXP_EXTRACT", "SAFE_DIVIDE", "SPLIT", "STRUCT", "TIMESTAMP_DIFF", "TIMESTAMP_SECONDS",
            "TIMESTAMP_TRUNC", "UNIX_SECONDS", "UNNEST",
        };

        // The other dialects' types by BigQuery's names for them. A size is dropped: STRING and BYTES hold any length.
        private static readonly Dictionary<string, string> BigQueryTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            ["VARCHAR"] = "STRING",
            ["NVARCHAR"] = "STRING",
            ["CHAR"] = "STRING",
            ["NCHAR"] = "STRING",
            ["TEXT"] = "STRING",
            ["NTEXT"] = "STRING",
            ["VARCHAR2"] = "STRING",
            ["NVARCHAR2"] = "STRING",
            ["CLOB"] = "STRING",
            ["UNIQUEIDENTIFIER"] = "STRING",
            ["UUID"] = "STRING",
            ["SIGNED"] = "INT64",
            ["UNSIGNED"] = "INT64",
            ["FLOAT"] = "FLOAT64",
            ["REAL"] = "FLOAT64",
            ["DOUBLE"] = "FLOAT64",
            ["BINARY_DOUBLE"] = "FLOAT64",
            ["BIT"] = "BOOL",
            ["DATETIME2"] = "DATETIME",
            ["SMALLDATETIME"] = "DATETIME",
            ["TIMESTAMP_NTZ"] = "DATETIME",
            ["DATETIMEOFFSET"] = "TIMESTAMP",
            ["TIMESTAMPTZ"] = "TIMESTAMP",
            ["TIMESTAMP_LTZ"] = "TIMESTAMP",
            ["TIMESTAMP_TZ"] = "TIMESTAMP",
            ["VARBINARY"] = "BYTES",
            ["BINARY"] = "BYTES",
            ["BLOB"] = "BYTES",
            ["BYTEA"] = "BYTES",
            ["MONEY"] = "NUMERIC",
            ["NUMBER"] = "NUMERIC",
        };

        // BigQuery's own types by the other dialects' names for them. MySQL's CAST takes only a few types.
        private static readonly Dictionary<(SqlDialect To, string Type), string> TypesFromBigQuery = new()
        {
            [(SqlDialect.SqlServer, "STRING")] = "NVARCHAR(MAX)",
            [(SqlDialect.SqlServer, "INT64")] = "BIGINT",
            [(SqlDialect.SqlServer, "FLOAT64")] = "FLOAT",
            [(SqlDialect.SqlServer, "BOOL")] = "BIT",
            [(SqlDialect.SqlServer, "BYTES")] = "VARBINARY(MAX)",
            [(SqlDialect.PostgreSql, "STRING")] = "TEXT",
            [(SqlDialect.PostgreSql, "INT64")] = "BIGINT",
            [(SqlDialect.PostgreSql, "FLOAT64")] = "DOUBLE PRECISION",
            [(SqlDialect.PostgreSql, "BYTES")] = "BYTEA",
            [(SqlDialect.Snowflake, "INT64")] = "BIGINT",
            [(SqlDialect.Snowflake, "FLOAT64")] = "FLOAT",
            [(SqlDialect.Snowflake, "BOOL")] = "BOOLEAN",
            [(SqlDialect.Snowflake, "BYTES")] = "BINARY",
            [(SqlDialect.Oracle, "STRING")] = "VARCHAR2(4000)",
            [(SqlDialect.Oracle, "INT64")] = "NUMBER(19)",
            [(SqlDialect.Oracle, "FLOAT64")] = "BINARY_DOUBLE",
            [(SqlDialect.MySql, "STRING")] = "CHAR",
            [(SqlDialect.MySql, "INT64")] = "SIGNED",
            [(SqlDialect.MySql, "FLOAT64")] = "DOUBLE",
            [(SqlDialect.MySql, "BYTES")] = "BINARY",
        };

        private bool ToBigQuery => to == SqlDialect.BigQuery;

        private bool FromBigQuery => from == SqlDialect.BigQuery;

        // ---- Text read before the rest ----

        // BigQuery's strings, comments, names and ? as the other dialects write them, before the rules that all of them share.
        private string ReadBigQuery(string sql)
        {
            var count = 0;
            string Placeholder()
            {
                // SQLite's ? is BigQuery's, and the paging keeps their order. SQL Anywhere has ? too (#184).
                if (ToSqlite || ToSqlAnywhere) return MySqlQuery.Placeholder;

                count++;
                while (ToSqlServer && sql.Contains($"@p{count}", StringComparison.OrdinalIgnoreCase)) count++;
                var written = Target switch
                {
                    SqlDialect.SqlServer => $"@p{count}",
                    SqlDialect.Oracle => $":{count}",
                    _ => $"${count}",
                };

                // MySQL and Snowflake have ? too: Placeholders puts it back.
                _asWritten[written] = MySqlQuery.Placeholder;
                if (!ToMySql && to != SqlDialect.Snowflake) Change($"? → {written}");
                return written;
            }

            var source = new BigQuerySource(Placeholder, Change, escapes: ReadsBackslashEscapes);
            var text = source.Read(sql);
            if (source.HasBytes)
            {
                Keep($"b'…' is kept as written, but it's bytes in BigQuery, which {Name(to)} writes another way.");
            }

            KeepProjects(text);
            return text;
        }

        // A table named project.dataset.table, which only SQL Server's and Snowflake's three-part names can say.
        private void KeepProjects(string sql)
        {
            if (to is SqlDialect.SqlServer or SqlDialect.Snowflake) return;

            var tokens = SqlText.Tokens(sql);
            for (var i = 1; i + 4 < tokens.Count; i++)
            {
                if (IsAny(tokens, i - 1, "FROM", "JOIN", "INTO", "UPDATE") && IsName(tokens[i]) && tokens[i + 1].IsSymbol(".")
                    && IsName(tokens[i + 2]) && tokens[i + 3].IsSymbol(".") && IsName(tokens[i + 4]))
                {
                    Keep($"{SqlText.Between(sql, tokens, i, i + 4)} is kept as written, but a {Name(to)} table has no project: write it as dataset.table.");
                }
            }
        }

        // ---- To BigQuery: names, text and parameters ----

        // A string with its \ and ' escaped, as BigQuery reads them, and its line breaks too: one in single quotes can't
        // hold any. N'text' has no N. Snowflake's \ is an escape already, and so is one in PostgreSQL's E'…'.
        private void TextToBigQuery(string sql, SqlToken t, SqlToken? previous, List<Edit> edits)
        {
            var written = sql[t.Start..t.End];
            if (previous is { Kind: SqlTokenKind.Word } word && word.End == t.Start)
            {
                return;
            }

            var value = from == SqlDialect.Snowflake ? t.Value : t.Value.Replace("\\", "\\\\", StringComparison.Ordinal);
            var text = "'" + value.Replace("'", "\\'", StringComparison.Ordinal)
                .Replace("\n", "\\n", StringComparison.Ordinal).Replace("\r", "\\r", StringComparison.Ordinal) + "'";
            if (text == written) return;

            edits.Add(new Edit(t.Start, t.End, text));
            if (sql[t.Start] is 'N' or 'n') Change("N'text' → 'text'");
            if (value != t.Value) Change("\\ in text → \\\\, as BigQuery reads \\ as an escape");
            if (t.Value.Contains('\'', StringComparison.Ordinal)) Change("'' in text → \\'");
            if (t.Value.Contains('\n', StringComparison.Ordinal)) Change("a line break in text → \\n, as BigQuery's 'text' can't hold one");
        }

        // :name and $name as BigQuery's @name; null for one to leave as it is. $1 and :1 are left to Placeholders.
        private static string? BigQueryParameter(string parameter) =>
            parameter[0] == '@' || IsPositional(parameter) ? null : $"@{parameter[1..]}";

        // ---- To BigQuery: words ----

        // A word BigQuery writes another way, or has no form for, kept as written with why. False for any other.
        private bool ToBigQueryWord(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            if ((t.Is("dbo") || t.Is("public")) && IsSchema(tokens, i) && !(i > 0 && tokens[i - 1].IsSymbol(".")))
            {
                Keep($"{t.Value}. is kept as written, but it's a dataset's name in BigQuery: write the dataset the table is in.");
                return true;
            }

            if (IsDotted(tokens, i)) return false;
            if (t.Value[0] == '#')
            {
                KeepTemporaryTable(t, "# starts a comment in BigQuery");
                return true;
            }

            if (t.Is("MINUS")) return ReplaceWord(t, "EXCEPT DISTINCT", edits);
            if (t.Is("EXCLUDE") && from == SqlDialect.Snowflake && AfterStar(tokens, i)) return ReplaceWord(t, "EXCEPT", edits);
            if (IsSetOperation(tokens, i)) return SetQuantifier(tokens, i, edits);
            if (!t.Is("ILIKE")) return false;

            Keep("ILIKE has no BigQuery form, so it is kept as written. BigQuery would use LOWER(a) LIKE LOWER(b).");
            return true;
        }

        // UNION, INTERSECT or EXCEPT between two queries: not the EXCEPT of SELECT * EXCEPT (…).
        private static bool IsSetOperation(List<SqlToken> tokens, int i) =>
            IsAny(tokens, i, "UNION", "INTERSECT", "EXCEPT") && !AfterStar(tokens, i);

        // A word after *, as the EXCEPT of SELECT * EXCEPT (a).
        private static bool AfterStar(List<SqlToken> tokens, int i) => i > 0 && tokens[i - 1].IsSymbol("*");

        // BigQuery's UNION, INTERSECT and EXCEPT need ALL or DISTINCT, and DISTINCT is what the others mean without one.
        private bool SetQuantifier(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            if (IsAny(tokens, i + 1, "ALL", "DISTINCT")) return true;

            var word = tokens[i].Value.ToUpperInvariant();
            edits.Add(new Edit(tokens[i].End, tokens[i].End, " DISTINCT"));
            Change($"{word} → {word} DISTINCT, as BigQuery needs ALL or DISTINCT");
            return true;
        }

        // ---- To BigQuery: functions ----

        // To BigQuery: a function it has by another name, DATEADD, a CAST to another type's name, or one it doesn't have.
        // Returns where to go on, or -1 for a function the others handle.
        private int ToBigQueryFunction(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            // UNION (SELECT …) and * EXCLUDE (a) read as calls.
            if (ToBigQueryWord(tokens, i, edits)) return i + 1;

            var close = SqlQueryModel.Close(tokens, i + 1);
            if (!tokens[close].IsSymbol(")")) return -1;

            var name = tokens[i].Value.ToUpperInvariant();
            switch (name)
            {
                case "DATEADD":
                    return DateAdd(sql, tokens, i, close, SqlText.Between(sql, tokens, i, close), edits);
                case "CHARINDEX" or "LOCATE" when Arguments(tokens, i, close).Count == 2:
                    return SwapArguments(sql, tokens, i, close, "STRPOS", edits);
                case "CAST" or "TRY_CAST":
                    return CastToBigQuery(sql, tokens, i, close, edits);
                case "DATE_ADD" or "DATE_SUB":
                    // MySQL's, which BigQuery reads as it is.
                    Keep(BigQueryDateAdd);
                    return i + 1;
            }

            if (BigQueryNames.TryGetValue(name, out var written)) return RenameCall(tokens, i, written, edits);
            return NotInBigQuery.Contains(name) ? KeepCall(sql, tokens, i) : -1;
        }

        // DATEADD(day, n, x) → DATE_ADD(x, INTERVAL n DAY), or TIMESTAMP_ADD for hours, minutes and seconds, which
        // DATE_ADD doesn't take. The text, and how the change is shown.
        private (string Text, string Form) DateAddInBigQuery(string value, string amount, string unit)
        {
            var function = TimeParts.Contains(unit) ? "TIMESTAMP_ADD" : "DATE_ADD";
            Keep(function == "DATE_ADD" ? BigQueryDateAdd : "BigQuery's TIMESTAMP_ADD takes a TIMESTAMP. For a DATETIME it would be DATETIME_ADD.");
            return ($"{function}({value}, INTERVAL {amount} {unit})", $"{function}(x, INTERVAL n {unit})");
        }

        // CAST(x AS VARCHAR(50)) → CAST(x AS STRING), and TRY_CAST → SAFE_CAST.
        private int CastToBigQuery(string sql, List<SqlToken> tokens, int i, int close, List<Edit> edits)
        {
            if (tokens[i].Is("TRY_CAST")) RenameCall(tokens, i, "SAFE_CAST", edits);

            var at = CastAs(tokens, i, close);
            if (at < 0 || !BigQueryTypes.TryGetValue(tokens[at + 1].Value, out var type)) return i + 1;

            edits.Add(new Edit(tokens[at + 1].Start, tokens[close - 1].End, type));
            Change($"CAST(x AS {SqlText.Between(sql, tokens, at + 1, close - 1)}) → CAST(x AS {type})");
            return i + 1;
        }

        // ---- From BigQuery: words ----

        // A word only BigQuery has, as the target's, or kept as written with why. False for any other.
        private bool FromBigQueryWord(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            if (t.Is("SAFE") && i + 1 < tokens.Count && tokens[i + 1].IsSymbol("."))
            {
                Keep($"SAFE. gives NULL where the function would fail in BigQuery, which {Name(to)} has no form for, so it is kept as written.");
                return true;
            }

            if (IsDotted(tokens, i)) return false;
            if (AfterStar(tokens, i) && IsAny(tokens, i, "EXCEPT", "REPLACE"))
            {
                return StarModifier(t, edits);
            }

            if (IsSetOperation(tokens, i) && IsAny(tokens, i + 1, "DISTINCT"))
            {
                var word = t.Value.ToUpperInvariant();
                edits.Add(new Edit(t.End, tokens[i + 1].End, string.Empty));
                Change($"{word} DISTINCT → {word}");
                return true;
            }

            if (t.Is("SYSTEM_TIME") && IsAny(tokens, i - 1, "FOR"))
            {
                Keep($"FOR SYSTEM_TIME AS OF is kept as written, but {Name(to)} {(to is SqlDialect.SqlServer or SqlDialect.MariaDb ? "reads it only from a temporal table" : "has no direct form for it")}.");
                return true;
            }

            if (!t.Is("WINDOW") || to is not (SqlDialect.Snowflake or SqlDialect.Oracle or SqlDialect.Redshift) || !IsAny(tokens, i + 2, "AS")) return false;

            Keep($"WINDOW has no direct {Name(to)} form, so it is kept as written. {Name(to)} would write each window in its OVER (…).");
            return true;
        }

        // SELECT * EXCEPT (a) and * REPLACE (x AS a): Snowflake has them, with EXCLUDE for EXCEPT.
        private bool StarModifier(SqlToken t, List<Edit> edits)
        {
            if (to == SqlDialect.Snowflake)
            {
                return !t.Is("EXCEPT") || ReplaceWord(t, "EXCLUDE", edits);
            }

            Keep($"* {t.Value.ToUpperInvariant()} (…) has no direct {Name(to)} form, so it is kept as written. {Name(to)} would list the columns.");
            return true;
        }

        // ---- From BigQuery: functions ----

        // A function only BigQuery has, as the target's, or kept as written with why. Returns where to go on, or -1 for
        // a function the others handle.
        private int FromBigQueryFunction(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            // * EXCEPT (a) and * REPLACE (x AS a) read as calls.
            if (FromBigQueryWord(tokens, i, edits)) return i + 1;

            var close = SqlQueryModel.Close(tokens, i + 1);
            if (!tokens[close].IsSymbol(")")) return -1;

            var arguments = Arguments(tokens, i, close);
            var name = tokens[i].Value.ToUpperInvariant();
            switch (name)
            {
                case "CURRENT_TIMESTAMP" or "CURRENT_DATE" when arguments.Count == 0:
                    return CurrentTimeFromBigQuery(tokens, i, close, edits);
                case "IF" when arguments.Count == 3:
                    return IfCall(sql, tokens, i, close, edits);
                case "STRPOS" when arguments.Count == 2:
                    return StrPos(sql, tokens, i, close, edits);
                case "SUBSTR":
                    return Substring(sql, tokens, i, arguments, edits);
                case "CONCAT" when ToOracle && arguments.Count > 2:
                    return KeepOracleConcat(sql, tokens, i, close);
                case "CAST":
                    return CastFromBigQuery(tokens, i, close, edits);
                case "SAFE_CAST" when to is SqlDialect.SqlServer or SqlDialect.Snowflake:
                    RenameCall(tokens, i, "TRY_CAST", edits);
                    return CastFromBigQuery(tokens, i, close, edits);
                case "SAFE_CAST":
                    return KeepCall(sql, tokens, i);
                case "DATE_ADD" or "DATE_SUB" or "DATETIME_ADD" or "DATETIME_SUB" or "TIMESTAMP_ADD" or "TIMESTAMP_SUB":
                    return IntervalFromBigQuery(sql, tokens, i, close, edits);
                default:
                    return OnlyInBigQuery.Contains(name) ? KeepCall(sql, tokens, i) : -1;
            }
        }

        // BigQuery's CURRENT_TIMESTAMP() is a moment, and its CURRENT_DATE() is the date in UTC. Snowflake writes them as
        // they are, and SQLite's are UTC too, which its own rules give.
        private int CurrentTimeFromBigQuery(List<SqlToken> tokens, int i, int close, List<Edit> edits)
        {
            var date = tokens[i].Is("CURRENT_DATE");
            var now = (date, Target) switch
            {
                (false, SqlDialect.SqlServer) => "GETUTCDATE()",
                (false, SqlDialect.PostgreSql) => "NOW()",
                (false, SqlDialect.MySql) => "UTC_TIMESTAMP()",
                (false, SqlDialect.Oracle) => "SYSTIMESTAMP",
                (true, SqlDialect.SqlServer) => "CAST(GETUTCDATE() AS DATE)",
                (true, SqlDialect.PostgreSql) => "CAST(NOW() AT TIME ZONE 'UTC' AS DATE)",
                (true, SqlDialect.MySql) => "UTC_DATE()",
                (true, SqlDialect.Oracle) => "TRUNC(SYS_EXTRACT_UTC(SYSTIMESTAMP))",
                _ => null,
            };
            if (now is null) return i + 1;

            edits.Add(new Edit(tokens[i].Start, tokens[close].End, now));
            Change($"{tokens[i].Value.ToUpperInvariant()}() → {now}");
            return close + 1;
        }

        // STRPOS(text, part): SQL Server's and Snowflake's CHARINDEX take them the other way round.
        private int StrPos(string sql, List<SqlToken> tokens, int i, int close, List<Edit> edits) => Target switch
        {
            SqlDialect.SqlServer or SqlDialect.Snowflake => SwapArguments(sql, tokens, i, close, "CHARINDEX", edits),
            SqlDialect.MySql or SqlDialect.Oracle => RenameCall(tokens, i, "INSTR", edits),
            _ => i + 1,
        };

        // CAST(x AS INT64) → CAST(x AS BIGINT), for a type of one word.
        private int CastFromBigQuery(List<SqlToken> tokens, int i, int close, List<Edit> edits)
        {
            if (CastAs(tokens, i, close) != close - 2) return i + 1;

            var type = tokens[close - 1];
            if (TypesFromBigQuery.TryGetValue((Target, type.Value.ToUpperInvariant()), out var written))
            {
                ReplaceWord(type, written, edits);
            }

            return i + 1;
        }

        // DATE_ADD(x, INTERVAL n DAY), and the others of its kind, with a number of days, months and the like: MySQL
        // has DATE_ADD and DATE_SUB, SQL Server and Snowflake DATEADD, PostgreSQL x + INTERVAL and SQLite DATETIME.
        // Returns where to go on.
        private int IntervalFromBigQuery(string sql, List<SqlToken> tokens, int i, int close, List<Edit> edits)
        {
            var name = tokens[i].Value.ToUpperInvariant();
            var arguments = Arguments(tokens, i, close);
            if (ToOracle || arguments.Count != 2 || ReadInterval(sql, tokens, arguments[1]) is not { } interval)
            {
                return KeepCall(sql, tokens, i);
            }

            var subtracts = name.EndsWith("_SUB", StringComparison.Ordinal);
            if (ToMySql)
            {
                return RenameCall(tokens, i, $"DATE_{(subtracts ? "SUB" : "ADD")}", edits);
            }

            var (amount, part) = interval;
            var value = Rewrite(sql[tokens[arguments[0].First].Start..tokens[arguments[0].Last].End]);
            var signed = subtracts ? Negated(amount) : amount;
            var call = new Edit(tokens[i].Start, tokens[close].End, value);
            if (ToSqlite)
            {
                return DateAddToSqlite(call, part, signed, edits) ? close + 1 : KeepCall(sql, tokens, i);
            }

            var sign = subtracts ? "-" : "+";
            var minus = subtracts ? "-" : string.Empty;
            var (text, form) = to == SqlDialect.PostgreSql
                ? ($"({value} {sign} INTERVAL '{amount} {part}')", $"x {sign} INTERVAL 'n {part}'")
                : ($"DATEADD({part}, {signed}, {value})", $"DATEADD({part}, {minus}n, x)");
            edits.Add(call with { Text = text });
            Change($"{name}(x, INTERVAL n {part.ToUpperInvariant()}) → {form}");
            return close + 1;
        }

        // INTERVAL n DAY, with a number and a part DATEADD knows: the number, and the part in lower case. Null for any other.
        private static (string Amount, string Part)? ReadInterval(string sql, List<SqlToken> tokens, (int First, int Last) interval)
        {
            var (first, last) = interval;
            if (last - first < 2 || !tokens[first].Is("INTERVAL") || !DateParts.Contains(tokens[last].Value)) return null;

            var amount = SqlText.Between(sql, tokens, first + 1, last - 1).Replace(" ", string.Empty, StringComparison.Ordinal);
            return decimal.TryParse(amount, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _)
                ? (amount, tokens[last].Value.ToLowerInvariant())
                : null;
        }

        private static string Negated(string amount) => amount.StartsWith('-') ? amount[1..] : "-" + amount.TrimStart('+');

        // ---- Paging ----

        // To BigQuery: LIMIT m OFFSET n, where each is a number or a parameter. An offset with no limit gets the most
        // rows there are. Returns where to go on.
        private int PagingToBigQuery(string sql, List<SqlToken> tokens, int i, PagingTail tail, List<Edit> edits)
        {
            if (IsExpression(tokens, tail))
            {
                return KeepPaging(sql, tokens, i, "BigQuery's LIMIT and OFFSET take a number or a parameter, not an expression.");
            }

            var offset = Bound(tail.Offset);
            var limit = Bound(tail.Limit) ?? (offset is null ? null : BigQueryAllRows);
            var original = SqlText.Between(sql, tokens, i, tail.Last);
            var text = LimitText(limit, offset);
            if (!text.Equals(original, StringComparison.OrdinalIgnoreCase))
            {
                ReplacePaging(tokens, i, tail.Last, original, text, edits);
            }

            return tail.Last + 1;
        }
    }
}
