using System.Globalization;

namespace SqlTools.Breakdowns.LinqToSql;

// SQLite's rules (#180). What they write is read by SQLite 3.3.5 and later where it can be, so CASE rather than IIF,
// and 1 rather than TRUE.
public static partial class SqlDialectConverter
{
    private sealed partial class Run
    {
        private const string LocalTime = "DATETIME('now', 'localtime')";
        private const string LocalDate = "DATE('now', 'localtime')";
        private const string LocalClock = "TIME('now', 'localtime')";
        private const string UtcTime = "CURRENT_TIMESTAMP";

        // The other dialects' current time in SQLite, whose CURRENT_TIMESTAMP is UTC where theirs is local.
        private static readonly Dictionary<string, string> SqliteNow = new(StringComparer.OrdinalIgnoreCase)
        {
            ["GETDATE"] = LocalTime,
            ["SYSDATETIME"] = LocalTime,
            ["NOW"] = LocalTime,
            ["SYSDATE"] = LocalTime,
            ["SYSTIMESTAMP"] = LocalTime,
            ["CURRENT_TIMESTAMP"] = LocalTime,
            ["LOCALTIMESTAMP"] = LocalTime,
            ["CURDATE"] = LocalDate,
            ["CURRENT_DATE"] = LocalDate,
            ["CURTIME"] = LocalClock,
            ["CURRENT_TIME"] = LocalClock,
            ["GETUTCDATE"] = UtcTime,
            ["SYSUTCDATETIME"] = UtcTime,
            ["UTC_TIMESTAMP"] = UtcTime,
            ["UTC_DATE"] = "CURRENT_DATE",
            ["UTC_TIME"] = "CURRENT_TIME",
        };

        // Those that can be written without brackets.
        private static readonly HashSet<string> NowWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "SYSDATE", "SYSTIMESTAMP", "CURRENT_TIMESTAMP", "LOCALTIMESTAMP", "CURRENT_DATE", "CURRENT_TIME",
        };

        // The other dialects' functions that SQLite has by its own name, with how many arguments, in the same order.
        private static readonly Dictionary<string, (string Name, int Least, int Most)> SqliteNames = new(StringComparer.OrdinalIgnoreCase)
        {
            ["ISNULL"] = ("IFNULL", 2, 2),
            ["NVL"] = ("IFNULL", 2, 2),
            ["LEN"] = ("LENGTH", 1, 1),
            ["CHAR_LENGTH"] = ("LENGTH", 1, 1),
            ["CHARACTER_LENGTH"] = ("LENGTH", 1, 1),
            ["SUBSTRING"] = ("SUBSTR", 2, 3),
            ["STRPOS"] = ("INSTR", 2, 2),
            ["INSTR"] = ("INSTR", 2, 2),
            ["CHR"] = ("CHAR", 1, 1),
            ["UCASE"] = ("UPPER", 1, 1),
            ["LCASE"] = ("LOWER", 1, 1),
        };

        // The other dialects' functions, and the likes of CROSS APPLY (…), that SQLite doesn't have, or has with
        // another meaning.
        private static readonly HashSet<string> NotInSqlite = new(StringComparer.OrdinalIgnoreCase)
        {
            "ADD_MONTHS", "APPLY", "ARRAY_AGG", "CHARINDEX", "CONVERT", "DATALENGTH", "DATEADD", "DATEDIFF", "DATENAME", "DATEPART",
            "DATE_PART", "DATE_TRUNC", "DECODE", "EOMONTH", "EXTRACT", "FORMAT", "GENERATE_SERIES", "GREATEST", "IFF", "IIF", "LAST_DAY",
            "LATERAL", "LEAST", "LEFT", "LOCATE", "LPAD", "MONTHS_BETWEEN", "NEWID", "NVL2", "PATINDEX", "PIVOT", "POSITION", "RAND",
            "REGEXP_REPLACE", "REGEXP_SUBSTR", "RIGHT", "RPAD", "SPLIT_PART", "STUFF", "TO_CHAR", "TO_DATE", "TO_NUMBER", "TO_TIMESTAMP",
            "TRUNC", "TRY_CAST", "TRY_CONVERT", "UNPIVOT",
        };

        // SQLite's functions that the others don't have, or have with another meaning.
        private static readonly HashSet<string> OnlyInSqlite = new(StringComparer.OrdinalIgnoreCase)
        {
            "CHANGES", "DATETIME", "FORMAT", "GLOB", "IF", "IIF", "JULIANDAY", "LAST_INSERT_ROWID", "LIKELIHOOD", "LIKELY", "PRINTF", "RANDOM",
            "RANDOMBLOB", "STRFTIME", "TIMEDIFF", "TOTAL", "TOTAL_CHANGES", "TYPEOF", "UNIXEPOCH", "UNLIKELY", "ZEROBLOB",
        };

        private static readonly HashSet<string> NotSqliteWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "APPLY", "INTERVAL", "LATERAL", "QUALIFY",
        };

        // SQLite gives a type it doesn't know an affinity by the letters in its name, and NUMERIC when they say
        // nothing, so CAST('a' AS STRING) is 0. These are the types to write instead.
        private static readonly Dictionary<string, string> SqliteTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            ["STRING"] = "TEXT",
            ["UUID"] = "TEXT",
            ["UNIQUEIDENTIFIER"] = "TEXT",
            ["SIGNED"] = "INTEGER",
            ["UNSIGNED"] = "INTEGER",
            ["BINARY"] = "BLOB",
            ["VARBINARY"] = "BLOB",
            ["BYTEA"] = "BLOB",
            ["BYTES"] = "BLOB",
            ["BOOL"] = "INTEGER",
        };

        private static readonly HashSet<string> NumericTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "DEC", "DECIMAL", "MONEY", "NUMBER", "NUMERIC", "SMALLMONEY",
        };

        // The parts of a type's name that SQLite finds an affinity in.
        private static readonly string[] AffinityNames = ["INT", "CHAR", "CLOB", "TEXT", "BLOB", "REAL", "FLOA", "DOUB"];

        // SQLite's own types, where the target doesn't have the name, or it holds less there.
        private static readonly Dictionary<(SqlDialect To, string Type), string> TypesFromSqlite = new()
        {
            [(SqlDialect.SqlServer, "TEXT")] = "NVARCHAR(MAX)",
            [(SqlDialect.SqlServer, "REAL")] = "FLOAT",
            [(SqlDialect.SqlServer, "BLOB")] = "VARBINARY(MAX)",
            [(SqlDialect.PostgreSql, "REAL")] = "DOUBLE PRECISION",
            [(SqlDialect.PostgreSql, "BLOB")] = "BYTEA",
            [(SqlDialect.Snowflake, "BLOB")] = "BINARY",
            [(SqlDialect.Oracle, "TEXT")] = "VARCHAR2(4000)",
            [(SqlDialect.MySql, "TEXT")] = "CHAR",
            [(SqlDialect.MySql, "INTEGER")] = "SIGNED",
            [(SqlDialect.MySql, "INT")] = "SIGNED",
            [(SqlDialect.MySql, "REAL")] = "DOUBLE",
            [(SqlDialect.MySql, "BLOB")] = "BINARY",
            [(SqlDialect.BigQuery, "TEXT")] = "STRING",
            [(SqlDialect.BigQuery, "INTEGER")] = "INT64",
            [(SqlDialect.BigQuery, "INT")] = "INT64",
            [(SqlDialect.BigQuery, "REAL")] = "FLOAT64",
            [(SqlDialect.BigQuery, "BLOB")] = "BYTES",
        };

        // The words that end an offset or a row count.
        private static readonly HashSet<string> PagingWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "ROWS", "ROW", "ONLY", "PERCENT", "OFFSET", "FETCH", "LIMIT", "FOR", "OPTION", "UNION",
        };

        // ---- Parameters and text ----

        // SQLite's own text as the rules for every dialect read it, with each ? and ?1 as the target's numbered one.
        private string ReadSqlite(string sql)
        {
            string Positional(int number, string written)
            {
                var text = to switch
                {
                    SqlDialect.SqlServer => $"@{FreeParameter(sql, $"p{number}")}",
                    SqlDialect.Oracle => $":{number}",
                    _ => $"${number}",
                };

                // MySQL, Snowflake and BigQuery (#181) have ? too: Placeholders puts it back.
                _asWritten[text] = written;
                if (!ToMySql && !ToWatcom && to is not (SqlDialect.Snowflake or SqlDialect.BigQuery)) Change($"{written} → {text}");
                return text;
            }

            var source = new SqliteSource(Positional, Change);
            var standard = source.Read(sql);
            _named.UnionWith(source.Named);
            return standard;
        }

        // p1 for ?1, or pp1 when the SQL has a parameter of that name.
        private static string FreeParameter(string sql, string name) =>
            ":@$".Any(sigil => sql.Contains(sigil + name, StringComparison.OrdinalIgnoreCase)) ? FreeParameter(sql, "p" + name) : name;

        // $1 and :1 as ?1; null for one to leave as it is, as SQLite reads :name, @name and $name. SQL Server's $1 is money.
        private string? ToSqliteParameter(string parameter) =>
            Source != SqlDialect.SqlServer && IsPositional(parameter) ? $"?{parameter[1..]}" : null;

        // A count or offset as the target writes it, when it's a parameter.
        private string? PagingParameter(string? value)
        {
            if (value is not { Length: > 1 } || value[0] is not (':' or '@' or '$') || Renamed(value) is not { } written)
            {
                return value;
            }

            Change($"{value} → {written}");
            return written;
        }

        // N'text' has no N in SQLite, and \ is only itself in its strings.
        private void TextToSqlite(string sql, SqlToken t, SqlToken? previous, SqlToken? next, List<Edit> edits)
        {
            if (sql[t.Start] is 'N' or 'n')
            {
                edits.Add(new Edit(t.Start, t.Start + 1, string.Empty));
                Change("N'text' → 'text'");
            }

            if (!t.Value.Contains('\\', StringComparison.Ordinal)) return;

            // PostgreSQL's E'…' is the word E with the string right after it.
            var start = previous is { Kind: SqlTokenKind.Word } word && word.End == t.Start ? word.Start : t.Start;
            if (start < t.Start || from == SqlDialect.Snowflake)
            {
                Keep($"{sql[start..t.End]} is kept as written, but \\ is an escape there in {Name(from)} and only itself in SQLite.");
            }
            else if (Source is SqlDialect.PostgreSql or SqlDialect.MySql && previous is { } like && (like.Is("LIKE") || like.Is("ILIKE"))
                && !(next is { } escape && escape.Is("ESCAPE")))
            {
                edits.Add(new Edit(t.End, t.End, " ESCAPE '\\'"));
                Change("ESCAPE '\\' added to LIKE: SQLite has no escape unless it's given");
            }
        }

        // ---- Operators ----

        // || comes before arithmetic in SQLite, and after it or with it in the others, so a + b || c isn't the same there.
        private void CheckJoinOrder(List<SqlToken> tokens, int i)
        {
            var start = OperandStart(tokens, i - 1);
            var end = OperandEnd(tokens, i + 1);
            var before = start > 1 && IsArithmetic(tokens[start - 1]) && EndsOperand(tokens[start - 2]);
            var after = end >= 0 && end + 1 < tokens.Count && IsArithmetic(tokens[end + 1]);
            if (before || after)
            {
                Keep($"|| comes before + - * and / in SQLite, but not in {Name(FromSqlite ? to : from)}, so put brackets round what should be worked out first.");
            }
        }

        private static bool IsArithmetic(SqlToken t) => t.Kind == SqlTokenKind.Symbol && t.Value is "+" or "-" or "*" or "/" or "%";

        // Whether a value ends at t, so a sign after it takes two values: not the - of SELECT -a.
        private static bool EndsOperand(SqlToken t) =>
            IsLiteral(t) || t.IsSymbol(")") || (IsName(t) && !Leads.Contains(t.Value));

        // IS and IS NOT compare any two values in SQLite, NULLs included; the others have IS [NOT] DISTINCT FROM, or
        // MySQL's <=>. Returns the index of the last token it read.
        private int NullSafe(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var not = IsAny(tokens, i + 1, "NOT");
            var at = not ? i + 2 : i + 1;
            var distinct = IsAny(tokens, at, "DISTINCT") && IsAny(tokens, at + 1, "FROM");
            if (!distinct && (ToSqlite || at >= tokens.Count || IsAny(tokens, at, "NULL", "TRUE", "FALSE")))
            {
                return i;
            }

            var last = distinct ? at + 1 : at - 1;
            var original = string.Join(' ', tokens.Skip(i).Take(last - i + 1).Select(t => t.Value.ToUpperInvariant()));
            var equal = not == distinct;
            if (ToOracle || ToSapAse || ToSqlAnywhere || (ToMySql && !equal && !Negate(tokens, i, edits)))
            {
                Keep($"{original} compares two values, NULLs included, and has no direct {Name(to)} form here, so it is kept as written.");
                return last;
            }

            var written = Target switch
            {
                SqlDialect.Sqlite => equal ? "IS" : "IS NOT",
                SqlDialect.MySql => "<=>",
                _ => equal ? "IS NOT DISTINCT FROM" : "IS DISTINCT FROM",
            };
            if (written != original)
            {
                var negated = ToMySql && !equal ? "NOT … " : string.Empty;
                var since = ToSqlServer ? ", which SQL Server has from 2022" : string.Empty;
                edits.Add(new Edit(tokens[i].Start, tokens[last].End, written));
                Change($"{original} → {negated}{written}{since}");
            }

            return last;
        }

        // Puts NOT before the value that ends at tokens[i - 1], when it's clear where it starts.
        private static bool Negate(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var start = OperandStart(tokens, i - 1);
            if (start < 0 || !CanStart(tokens, start - 1)) return false;

            edits.Add(new Edit(tokens[start].Start, tokens[start].Start, "NOT "));
            return true;
        }

        // MySQL's a <=> b as SQLite's a IS b, or the others' a IS NOT DISTINCT FROM b (#223). It's read as two symbols, <=
        // and >.
        private void NullSafeSymbol(string sql, SqlToken t, SqlToken? next, List<Edit> edits)
        {
            if (next is not { } more || !more.IsSymbol(">") || more.Start != t.End) return;
            if (ToOracle || ToSapAse || ToSqlAnywhere)
            {
                Keep($"<=> compares two values, NULLs included, and has no direct {Name(to)} form here, so it is kept as written.");
                return;
            }

            var written = ToSqlite ? "IS" : "IS NOT DISTINCT FROM";
            var before = t.Start > 0 && !char.IsWhiteSpace(sql[t.Start - 1]) ? " " : string.Empty;
            edits.Add(new Edit(t.Start, more.End, before + Spaced(sql, more, written)));
            Change($"<=> → {written}{(ToSqlServer ? ", which SQL Server has from 2022" : string.Empty)}");
        }

        // Text to put in place of t, with a space after it when there's none.
        private static string Spaced(string sql, SqlToken t, string text) =>
            t.End < sql.Length && !char.IsWhiteSpace(sql[t.End]) ? text + " " : text;

        // ---- Words ----

        private static bool AfterIs(List<SqlToken> tokens, int i) =>
            i > 0 && (tokens[i - 1].Is("IS") || (i > 1 && tokens[i - 1].Is("NOT") && tokens[i - 2].Is("IS")));

        // Whether a name is part of a dotted one, as the true in t.true.
        private static bool IsDotted(List<SqlToken> tokens, int i) =>
            (i > 0 && tokens[i - 1].IsSymbol(".")) || (i + 1 < tokens.Count && tokens[i + 1].IsSymbol("."));

        // Always true, so a rule can end with it.
        private bool ReplaceWord(SqlToken t, string text, List<Edit> edits)
        {
            edits.Add(new Edit(t.Start, t.End, text));
            Change($"{t.Value.ToUpperInvariant()} → {text}");
            return true;
        }

        private bool ReplaceBoolean(SqlToken t, List<Edit> edits) => ReplaceWord(t, t.Is("TRUE") ? "1" : "0", edits);

        // A word the other dialects have, as SQLite's, or kept as written with why. False for any other.
        private bool ToSqliteWord(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            if (IsDotted(tokens, i)) return false;
            if (t.Value[0] == '#')
            {
                KeepTemporaryTable(t, "# can't start a name in SQLite");
                return true;
            }

            var word = t.Value.ToUpperInvariant();
            switch (word)
            {
                // TRUE and FALSE came with 3.23, and are 1 and 0 there. x IS TRUE isn't x IS 1, though.
                case "TRUE" or "FALSE":
                    return AfterIs(tokens, i) || ReplaceBoolean(t, edits);
                case "ILIKE":
                    return ReplaceWord(t, "LIKE", edits);
                case "MINUS":
                    return ReplaceWord(t, "EXCEPT", edits);
                case "DATE" or "TIMESTAMP" when i + 1 < tokens.Count && tokens[i + 1].Kind == SqlTokenKind.String:
                    edits.Add(new Edit(t.Start, tokens[i + 1].Start, string.Empty));
                    Change($"{word} 'text' → 'text', as SQLite's dates are text");
                    return true;
                case "RIGHT" or "FULL" when IsAny(tokens, i + 1, "JOIN", "OUTER"):
                    Keep($"{word} JOIN is kept as written, but SQLite has it only from 3.39.");
                    return true;
            }

            if (NowWords.Contains(word))
            {
                // BigQuery's CURRENT_TIMESTAMP is UTC, as SQLite's is (#181).
                var now = Now(word);
                return now == word || ReplaceWord(t, now, edits);
            }

            if (!NotSqliteWords.Contains(word)) return false;

            Keep($"{word} has no direct SQLite form, so it is kept as written.");
            return true;
        }

        // Oracle's CURRENT_DATE has the time too, and Snowflake's SYSDATE() is UTC.
        private string Now(string name) => (from, name) switch
        {
            (SqlDialect.Oracle, "CURRENT_DATE") => LocalTime,
            (SqlDialect.Snowflake, "SYSDATE") => UtcTime,

            // #181: BigQuery's are UTC, as SQLite's own are.
            (SqlDialect.BigQuery, "CURRENT_TIMESTAMP") => UtcTime,
            (SqlDialect.BigQuery, "CURRENT_DATE" or "CURRENT_TIME") => name,
            _ => SqliteNow[name],
        };

        // A word that only SQLite has, as the target's, or kept as written with why. False for any other.
        private bool FromSqliteWord(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            var word = t.Value.ToUpperInvariant();
            if (IsDotted(tokens, i))
            {
                return word == "MAIN" && IsSchema(tokens, i) && i > 0 && IsAny(tokens, i - 1, "FROM", "JOIN", "INTO", "UPDATE")
                    && DropMain(t, tokens[i + 1], edits);
            }

            if (SqliteTime.Read(tokens, i, ToRedshift ? to : Target) is { } now) return ReplaceWord(t, now.Text, edits);

            switch (word)
            {
                case "TRUE" or "FALSE" when (ToSqlServer || ToOracle) && !AfterIs(tokens, i):
                    return ReplaceBoolean(t, edits);
                case "ISNULL" when to != SqlDialect.PostgreSql:
                    return ReplaceWord(t, "IS NULL", edits);
                case "NOTNULL" when to != SqlDialect.PostgreSql:
                    return ReplaceWord(t, "IS NOT NULL", edits);
            }

            var keeps = word switch
            {
                "TRUE" or "FALSE" => ToSqlServer || ToOracle,
                "CURRENT_TIME" or "GLOB" or "INDEXED" or "MATCH" or "NOCASE" => true,
                "ROWID" => !ToOracle,
                "REGEXP" => !ToMySql && to != SqlDialect.Snowflake,
                _ => false,
            };
            if (keeps) Keep($"{word} has no direct {Name(to)} form here, so it is kept as written.");
            return keeps;
        }

        // The main. of main.orders, with its dot.
        private bool DropMain(SqlToken main, SqlToken dot, List<Edit> edits)
        {
            edits.Add(new Edit(main.Start, dot.End, string.Empty));
            Change($"{main.Value}. dropped: it's SQLite's name for the database you're connected to");
            return true;
        }

        // ---- Functions, to SQLite ----

        // A function the other dialects have, as SQLite's, or kept as written with why. Returns where to go on, or -1
        // for a function that's the same, or that MySQL's rules handle.
        private int ToSqliteFunction(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var close = SqlQueryModel.Close(tokens, i + 1);
            if (!tokens[close].IsSymbol(")")) return -1;

            var arguments = Arguments(tokens, i, close);
            var name = tokens[i].Value.ToUpperInvariant();
            if (arguments.Count == 0 && SqliteNow.ContainsKey(name))
            {
                return NoBrackets(tokens, i, close, Now(name), edits);
            }

            switch (name)
            {
                case "CAST":
                    return CastToSqlite(sql, tokens, i, close, edits);
                case "DATEADD" when arguments.Count == 3:
                    return DateAdd(sql, tokens, i, close, SqlText.Between(sql, tokens, i, close), edits);
                case "IIF" or "IFF" or "IF" when arguments.Count == 3:
                    return CaseWhen(sql, tokens, i, close, edits);
                case "CHARINDEX" or "LOCATE" when arguments.Count == 2:
                    return SwapArguments(sql, tokens, i, close, "INSTR", edits);
                case "LEFT" or "RIGHT" when arguments.Count == 2:
                    return TextEnd(sql, tokens, i, arguments, edits);
                case "YEAR" or "MONTH" or "DAY" when arguments.Count == 1:
                    return DateNumber(tokens, i, close, edits);
                case "LENGTH" when FromMySql:
                case "OCTET_LENGTH" or "LENGTHB":
                    return BytesInSqlite(tokens, i, close, edits);
                case "STRING_AGG" or "LISTAGG" or "GROUP_CONCAT":
                    return GroupConcatToSqlite(sql, tokens, i, close, edits);
                case "GREATEST" or "LEAST" when arguments.Count > 1 && Source is SqlDialect.MySql or SqlDialect.Snowflake or SqlDialect.Oracle or SqlDialect.BigQuery:
                    return RenameCall(tokens, i, name == "GREATEST" ? "MAX" : "MIN", edits);
                case "RANDOM" when Source == SqlDialect.PostgreSql:
                    return KeepCall(sql, tokens, i);
                case "CONCAT" when arguments.Count > 0 && Source is SqlDialect.MySql or SqlDialect.Snowflake or SqlDialect.BigQuery:
                    return ConcatToSqlite(sql, tokens, i, arguments, edits);
                case "CONCAT" or "CONCAT_WS":
                    Keep($"{SqlText.Between(sql, tokens, i, close)} is kept as written, but SQLite has {name} only from 3.44. Earlier versions would use a || b, which is NULL when either is.");
                    return i + 1;
                case "ISNULL" when FromMySql:
                    return -1;
            }

            if (SqliteNames.TryGetValue(name, out var known))
            {
                return arguments.Count >= known.Least && arguments.Count <= known.Most
                    ? RenameCall(tokens, i, known.Name, edits)
                    : KeepCall(sql, tokens, i);
            }

            return NotInSqlite.Contains(name) || SqliteNow.ContainsKey(name) ? KeepCall(sql, tokens, i) : -1;
        }

        // IIF(a, b, c) → CASE WHEN a THEN b ELSE c END.
        private int CaseWhen(string sql, List<SqlToken> tokens, int i, int close, List<Edit> edits)
        {
            var arguments = Arguments(tokens, i, close);
            edits.Add(new Edit(tokens[i].Start, tokens[i + 1].End, "CASE WHEN "));
            edits.Add(InsteadOfComma(sql, tokens, arguments[0], " THEN"));
            edits.Add(InsteadOfComma(sql, tokens, arguments[1], " ELSE"));
            edits.Add(new Edit(tokens[close].Start, tokens[close].End, " END"));
            Change($"{tokens[i].Value.ToUpperInvariant()}() → CASE WHEN … THEN … ELSE … END");
            return i + 1;
        }

        // Text in place of the comma after an argument.
        private static Edit InsteadOfComma(string sql, List<SqlToken> tokens, (int First, int Last) argument, string text)
        {
            var comma = tokens[argument.Last + 1];
            return new Edit(comma.Start, comma.End, Spaced(sql, comma, text));
        }

        // CHARINDEX(part, text) → INSTR(text, part), and back.
        private int SwapArguments(string sql, List<SqlToken> tokens, int i, int close, string name, List<Edit> edits)
        {
            var arguments = Arguments(tokens, i, close);
            string Argument(int n) => Rewrite(sql[tokens[arguments[n].First].Start..tokens[arguments[n].Last].End]);
            var (first, second) = (Argument(0), Argument(1));
            edits.Add(new Edit(tokens[i].Start, tokens[close].End, $"{name}({second}, {first})"));
            Change($"{tokens[i].Value.ToUpperInvariant()}(a, b) → {name}(b, a)");
            return close + 1;
        }

        // LEFT(a, 3) → SUBSTR(a, 1, 3), and RIGHT(a, 3) → SUBSTR(a, -3) when the 3 is a number above 0: SUBSTR(a, -0)
        // is all of a.
        private int TextEnd(string sql, List<SqlToken> tokens, int i, List<(int First, int Last)> arguments, List<Edit> edits)
        {
            var (first, last) = arguments[1];
            if (tokens[i].Is("LEFT"))
            {
                edits.Add(InsteadOfComma(sql, tokens, arguments[0], ", 1,"));
            }
            else if (first == last && tokens[first].Kind == SqlTokenKind.Number && tokens[first].Value.Trim('0').Length > 0)
            {
                edits.Add(new Edit(tokens[first].Start, tokens[first].Start, "-"));
            }
            else
            {
                return KeepCall(sql, tokens, i);
            }

            return RenameCall(tokens, i, "SUBSTR", edits);
        }

        // YEAR(x) → CAST(STRFTIME('%Y', x) AS INTEGER), and the month and day.
        private int DateNumber(List<SqlToken> tokens, int i, int close, List<Edit> edits)
        {
            var name = tokens[i].Value.ToUpperInvariant();
            var code = name switch
            {
                "YEAR" => "%Y",
                "MONTH" => "%m",
                _ => "%d",
            };
            edits.Add(new Edit(tokens[i].Start, tokens[i + 1].End, $"CAST(STRFTIME('{code}', "));
            edits.Add(new Edit(tokens[close].Start, tokens[close].End, ") AS INTEGER)"));
            Change($"{name}(x) → CAST(STRFTIME('{code}', x) AS INTEGER)");
            return i + 1;
        }

        // A count of bytes: SQLite's LENGTH counts characters in text, and bytes in a BLOB.
        private int BytesInSqlite(List<SqlToken> tokens, int i, int close, List<Edit> edits)
        {
            edits.Add(new Edit(tokens[i].Start, tokens[i + 1].End, "LENGTH(CAST("));
            edits.Add(new Edit(tokens[close].Start, tokens[close].End, " AS BLOB))"));
            Change($"{tokens[i].Value.ToUpperInvariant()}(x) → LENGTH(CAST(x AS BLOB)), which counts bytes");
            return i + 1;
        }

        // CONCAT(a, b) → (a || b). Both are NULL when a or b is, in MySQL and Snowflake. || comes before arithmetic, so
        // what isn't one plain value gets brackets.
        private int ConcatToSqlite(string sql, List<SqlToken> tokens, int i, List<(int First, int Last)> arguments, List<Edit> edits)
        {
            edits.Add(new Edit(tokens[i].Start, tokens[i].End, string.Empty));
            foreach (var (first, last) in arguments.Where(a => OperandEnd(tokens, a.First) != a.Last))
            {
                edits.Add(new Edit(tokens[first].Start, tokens[first].Start, "("));
                edits.Add(new Edit(tokens[last].End, tokens[last].End, ")"));
            }

            edits.AddRange(arguments.SkipLast(1).Select(a => InsteadOfComma(sql, tokens, a, " ||")));
            Change("CONCAT(a, b) → (a || b)");
            return i + 1;
        }

        // Text joined over rows, as GROUP_CONCAT(a, ','). SQLite can't order it before 3.44, nor give DISTINCT a separator.
        private int GroupConcatToSqlite(string sql, List<SqlToken> tokens, int i, int close, List<Edit> edits)
        {
            var separator = tokens.FindIndex(i + 2, close - i - 2, t => t.Is("SEPARATOR"));
            var distinct = tokens[i + 2].Is("DISTINCT") && (!FromMySql || separator >= 0);
            var ordered = HasOrder(tokens, i, close) || IsAny(tokens, close + 1, "WITHIN");
            if (ordered || distinct || Arguments(tokens, i, close).Count != (FromMySql ? 1 : 2))
            {
                return KeepCall(sql, tokens, i);
            }

            if (separator >= 0)
            {
                edits.Add(new Edit(tokens[separator - 1].End, tokens[separator].End, ","));
                Change("GROUP_CONCAT(a SEPARATOR ',') → GROUP_CONCAT(a, ',')");
            }

            return RenameCall(tokens, i, "GROUP_CONCAT", edits);
        }

        private static bool HasOrder(List<SqlToken> tokens, int i, int close) => tokens.FindIndex(i, close - i, t => t.Is("ORDER")) >= 0;

        // DATEADD(day, -30, x) → DATETIME(x, '-30 day'). False when the amount isn't a whole number.
        private bool DateAddToSqlite(Edit call, string part, string? amount, List<Edit> edits)
        {
            if (!int.TryParse(amount, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)) return false;

            var (unit, times) = part switch
            {
                "week" => ("day", 7L),
                "quarter" => ("month", 3L),
                _ => (part, 1L),
            };
            var count = (number * times).ToString(CultureInfo.InvariantCulture);
            edits.Add(call with { Text = $"DATETIME({call.Text}, '{count} {unit}')" });
            Change($"DATEADD({part}, n, x) → DATETIME(x, 'n {unit}')");
            if (unit is "month" or "year")
            {
                Keep($"DATETIME(x, 'n {unit}') goes on into the next month when a month has no such day, where {Name(from)} stops at its last one: a month after 31 January is in March.");
            }

            return true;
        }

        // The AS of the CAST at tokens[i], or -1.
        private static int CastAs(List<SqlToken> tokens, int i, int close)
        {
            var at = tokens.FindLastIndex(close - 1, close - i - 2, t => t.Is("AS"));
            return at + 1 < close ? at : -1;
        }

        // CAST(x AS type): to a date type it's DATE(x) or DATETIME(x), since SQLite's CAST would give only the year.
        private int CastToSqlite(string sql, List<SqlToken> tokens, int i, int close, List<Edit> edits)
        {
            var at = CastAs(tokens, i, close);
            if (at < 0) return -1;

            var type = tokens[at + 1].Value.ToUpperInvariant();
            if (DateFunction(type) is { } function)
            {
                edits.Add(new Edit(tokens[i].Start, tokens[i].End, function));
                var (valueEnd, callEnd) = (tokens[at - 1].End, tokens[close].Start);
                edits.Add(new Edit(valueEnd, callEnd, string.Empty));
                Change($"CAST(x AS {type}) → {function}(x)");
                return i + 1;
            }

            var written = SqlText.Between(sql, tokens, at + 1, close - 1);
            var name = SqliteTypes.GetValueOrDefault(type);

            // SQL Server's NVARCHAR(MAX): SQLite's types take only numbers as their size.
            if (tokens[close - 2].Is("MAX")) name ??= "TEXT";
            if (name is not null)
            {
                edits.Add(new Edit(tokens[at + 1].Start, tokens[close - 1].End, name));
                Change($"CAST(x AS {written}) → CAST(x AS {name})");
            }
            else if (!NumericTypes.Contains(type) && !Array.Exists(AffinityNames, part => type.Contains(part, StringComparison.Ordinal)))
            {
                Keep($"CAST(x AS {written}) is kept as written, but SQLite has no {type} type, so it makes a number.");
            }
            else if (written.Contains('(', StringComparison.Ordinal))
            {
                Keep($"CAST(x AS {written}) is kept as written, but SQLite doesn't cut or round the value to the type's size.");
            }

            return i + 1;
        }

        // The function for a date type, or null for any other type. Oracle's DATE has the time too.
        private string? DateFunction(string type) => type switch
        {
            "DATE" => from == SqlDialect.Oracle ? "DATETIME" : "DATE",
            "DATETIME" or "DATETIME2" or "SMALLDATETIME" or "TIMESTAMP" or "TIMESTAMP_NTZ" => "DATETIME",
            "TIME" => "TIME",
            _ => null,
        };

        // ---- Functions, from SQLite ----

        // A function only SQLite has, as the target's, or kept as written with why. Returns where to go on, or -1 for a
        // function the others handle.
        private int FromSqliteFunction(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var close = SqlQueryModel.Close(tokens, i + 1);
            if (!tokens[close].IsSymbol(")")) return -1;

            if (SqliteTime.Read(tokens, i, ToRedshift ? to : Target) is { } now)
            {
                edits.Add(new Edit(tokens[i].Start, tokens[close].End, now.Text));
                Change($"{SqlText.Between(sql, tokens, i, close)} → {now.Text}");
                return close + 1;
            }

            var arguments = Arguments(tokens, i, close);
            var name = tokens[i].Value.ToUpperInvariant();
            switch (name)
            {
                case "CAST":
                    return CastFromSqlite(tokens, i, close, edits);
                case "DATE" when arguments.Count != 1 || ToSqlServer || ToOracle:
                case "TIME" when arguments.Count != 1 || !ToMySql:
                    return KeepCall(sql, tokens, i);
                case "IIF" or "IF" when arguments.Count == 3:
                    return IfCall(sql, tokens, i, close, edits);
                case "INSTR" when arguments.Count == 2 && to is SqlDialect.SqlServer or SqlDialect.Snowflake:
                    return SwapArguments(sql, tokens, i, close, "CHARINDEX", edits);
                case "INSTR" when Target == SqlDialect.PostgreSql:
                    return RenameCall(tokens, i, "STRPOS", edits);
                case "SUBSTR" or "SUBSTRING":
                    return Substring(sql, tokens, i, arguments, edits);
                case "OCTET_LENGTH":
                    return ByteLength(tokens, i, edits);
                case "CONCAT" when ToOracle && arguments.Count > 2:
                    return KeepOracleConcat(sql, tokens, i, close);
                case "CONCAT" when to is SqlDialect.Snowflake or SqlDialect.BigQuery:
                    KeepNullConcat(sql, tokens, i);
                    return i + 1;
                case "MAX" or "MIN" when arguments.Count > 1:
                    // Of two values or more, not of rows. SQL Server's and PostgreSQL's pass over a NULL; SQLite's is NULL.
                    if (Target is SqlDialect.SqlServer or SqlDialect.PostgreSql) return KeepCall(sql, tokens, i);
                    return RenameCall(tokens, i, name == "MAX" ? "GREATEST" : "LEAST", edits);
                case "GROUP_CONCAT" or "STRING_AGG":
                    return GroupConcatFromSqlite(sql, tokens, i, close, edits);
                case "RANDOM" when to == SqlDialect.Snowflake:
                    return i + 1;
                default:
                    return OnlyInSqlite.Contains(name) ? KeepCall(sql, tokens, i) : -1;
            }
        }

        private void KeepNullConcat(string sql, List<SqlToken> tokens, int i) =>
            Keep($"{SqlText.Between(sql, tokens, i, SqlQueryModel.Close(tokens, i + 1))} is kept as written, but it is NULL in {Name(to)} when any value is, and SQLite leaves NULLs out.");

        private int IfCall(string sql, List<SqlToken> tokens, int i, int close, List<Edit> edits) => Target switch
        {
            SqlDialect.SqlServer => RenameCall(tokens, i, "IIF", edits),
            SqlDialect.Snowflake => RenameCall(tokens, i, "IFF", edits),
            SqlDialect.MySql or SqlDialect.BigQuery => RenameCall(tokens, i, "IF", edits),
            _ => CaseWhen(sql, tokens, i, close, edits),
        };

        // SUBSTR(a, 2) goes on to the end, which SQL Server's can't, and SUBSTR(a, -2) counts from the end, which neither
        // SQL Server's nor PostgreSQL's does.
        private int Substring(string sql, List<SqlToken> tokens, int i, List<(int First, int Last)> arguments, List<Edit> edits)
        {
            var fromEnd = arguments.Count > 1 && tokens[arguments[1].First].IsSymbol("-");
            if ((ToSqlServer && arguments.Count != 3) || (fromEnd && Target is SqlDialect.SqlServer or SqlDialect.PostgreSql))
            {
                return KeepCall(sql, tokens, i);
            }

            if (ToSqlServer) return RenameCall(tokens, i, "SUBSTRING", edits);
            return ToOracle ? RenameCall(tokens, i, "SUBSTR", edits) : i + 1;
        }

        // GROUP_CONCAT(a, ';') as STRING_AGG, LISTAGG or MySQL's GROUP_CONCAT(a SEPARATOR ';'). With no separator it's
        // a comma.
        private int GroupConcatFromSqlite(string sql, List<SqlToken> tokens, int i, int close, List<Edit> edits)
        {
            var arguments = Arguments(tokens, i, close);
            var distinct = tokens[i + 2].Is("DISTINCT");
            if (arguments.Count is 0 or > 2 || HasOrder(tokens, i, close) || (distinct && ToSqlServer))
            {
                return KeepCall(sql, tokens, i);
            }

            if (ToMySql)
            {
                if (arguments.Count == 2) edits.Add(InsteadOfComma(sql, tokens, arguments[0], " SEPARATOR"));
                return RenameCall(tokens, i, "GROUP_CONCAT", edits);
            }

            // Oracle wants an order until 19c.
            var end = (arguments.Count == 1 ? ", ',')" : ")") + (ToOracle ? " WITHIN GROUP (ORDER BY NULL)" : string.Empty);
            edits.Add(new Edit(tokens[close].Start, tokens[close].End, end));
            return RenameCall(tokens, i, to is SqlDialect.SqlServer or SqlDialect.PostgreSql or SqlDialect.BigQuery ? "STRING_AGG" : "LISTAGG", edits);
        }

        private int CastFromSqlite(List<SqlToken> tokens, int i, int close, List<Edit> edits)
        {
            // Only a type of one word: one with a size isn't SQLite's own.
            if (CastAs(tokens, i, close) != close - 2) return i + 1;

            var type = tokens[close - 1];
            if (TypesFromSqlite.TryGetValue((Target, type.Value.ToUpperInvariant()), out var written))
            {
                ReplaceWord(type, written, edits);
            }
            else if (type.Is("NUMERIC") && to is not (SqlDialect.PostgreSql or SqlDialect.BigQuery))
            {
                Keep($"CAST(x AS NUMERIC) is kept as written, but it has no decimals in {Name(to)}, where SQLite keeps them. Give it a size, such as NUMERIC(18, 4).");
            }

            return i + 1;
        }

        // ---- Paging, to SQLite ----

        // LIMIT m OFFSET n, where either can be worked out, such as (@page - 1) * 10. SQLite has no OFFSET without LIMIT,
        // so an offset alone gets LIMIT -1, which is no limit. Returns where to go on.
        private int PagingToSqlite(string sql, List<SqlToken> tokens, int i, PagingTail tail, Scope scope, List<Edit> edits)
        {
            var isLimit = tokens[i].Is("LIMIT");
            scope.HasLimit |= isLimit && !tail.LimitAll;

            // SQLite reads LIMIT m, LIMIT m OFFSET n and MySQL's LIMIT n, m as they are.
            if (scope.HasLimit) return i + 1;

            var (limit, offset, next) = isLimit ? (null, PagingParameter(tail.Offset), tail.Last + 1) : ReadExpressions(sql, tokens, i);
            if (IsAny(tokens, next, "WITH", "PERCENT"))
            {
                return KeepPaging(sql, tokens, i, "SQLite's LIMIT takes a number of rows, without WITH TIES or PERCENT.");
            }

            if (offset is not null) limit ??= "-1";
            ReplacePaging(tokens, i, next - 1, SqlText.Between(sql, tokens, i, next - 1), LimitText(limit, offset), edits);
            return next;
        }

        // The OFFSET, FETCH and LIMIT clauses from tokens[i], with each value as SQLite writes it, and where they end.
        private (string? Limit, string? Offset, int Next) ReadExpressions(string sql, List<SqlToken> tokens, int i)
        {
            string? limit = null;
            string? offset = null;
            var at = i;
            while (at + 1 < tokens.Count && IsAny(tokens, at, "OFFSET", "FETCH", "LIMIT"))
            {
                var isOffset = tokens[at].Is("OFFSET");
                var first = tokens[at].Is("FETCH") ? at + 2 : at + 1;
                var last = ValueEnd(tokens, first);

                // FETCH FIRST ROW ONLY is one row.
                var value = last < first ? "1" : Rewrite(sql[tokens[first].Start..tokens[last].End]);
                if (isOffset) offset = value;
                else if (!value.Equals("ALL", StringComparison.OrdinalIgnoreCase)) limit = value;

                at = last + 1;
                while (IsAny(tokens, at, "ROWS", "ROW", "ONLY")) at++;
            }

            return (limit, offset, Math.Max(at, i + 1));
        }

        // The last token of the offset or row count that starts at tokens[first]; first - 1 when there's none.
        private static int ValueEnd(List<SqlToken> tokens, int first)
        {
            var depth = 0;
            var at = first;
            while (at < tokens.Count && (depth > 0 || !EndsValue(tokens[at])))
            {
                depth += Depth(tokens[at]);
                at++;
            }

            return at - 1;
        }

        private static bool EndsValue(SqlToken t) =>
            t.IsSymbol(")") || t.IsSymbol(";") || (t.Kind == SqlTokenKind.Word && PagingWords.Contains(t.Value));
    }
}
