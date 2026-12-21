using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Utilities;
using MySqlStatementParser = SqlTools.Statements.MySql.StatementParser;
using MySqlText = SqlTools.Statements.MySql.MySqlText;

namespace SqlTools.Breakdowns.LinqToSql;

// MariaDB's rules (#179), for 10.6 and later in its default SQL mode: what it adds to MySQL's, and the conversion
// between the two. What each has of its own is from MariaDB's lists of its differences from MySQL 8.0.
public static partial class SqlDialectConverter
{
    private sealed partial class Run
    {
        private const string NextValue = "NEXTVAL";
        private const string LastValue = "LASTVAL";
        private const string CurrentValue = "CURRVAL";

        // MariaDB's functions that MySQL doesn't have.
        private static readonly HashSet<string> NotInMySqlFromMariaDb = new(StringComparer.OrdinalIgnoreCase)
        {
            "ADD_MONTHS", "CHR", "COLUMN_ADD", "COLUMN_CHECK", "COLUMN_CREATE", "COLUMN_DELETE", "COLUMN_EXISTS", "COLUMN_GET",
            "COLUMN_JSON", "COLUMN_LIST", "DECODE_ORACLE", "DES_DECRYPT", "DES_ENCRYPT", "JSON_COMPACT", "JSON_DETAILED", "JSON_EXISTS",
            "JSON_LOOSE", "JSON_QUERY", LastValue, "MEDIAN", NextValue, "NVL2", "PERCENTILE_CONT", "PERCENTILE_DISC", "ROWNUM", "SETVAL",
            "SYS_GUID", "TO_CHAR", "TRIM_ORACLE",
        };

        // MySQL's functions, and LATERAL (…), that MariaDB 10.6 doesn't have.
        private static readonly HashSet<string> NotInMariaDbFromMySql = new(StringComparer.OrdinalIgnoreCase)
        {
            "ANY_VALUE", "BIN_TO_UUID", "FORMAT_BYTES", "FORMAT_PICO_TIME", "GROUPING", "IS_UUID", "JSON_OVERLAPS", "JSON_SCHEMA_VALID",
            "JSON_SCHEMA_VALIDATION_REPORT", "JSON_STORAGE_FREE", "JSON_STORAGE_SIZE", "LATERAL", "RANDOM_BYTES", "REGEXP_LIKE", "UUID_TO_BIN",
        };

        // MariaDB's functions that no other dialect has, or only with another meaning.
        private static readonly HashSet<string> OnlyInMariaDb = new(StringComparer.OrdinalIgnoreCase)
        {
            "COLUMN_ADD", "COLUMN_CHECK", "COLUMN_CREATE", "COLUMN_DELETE", "COLUMN_EXISTS", "COLUMN_GET", "COLUMN_JSON", "COLUMN_LIST",
            "DECODE_ORACLE", "DES_DECRYPT", "DES_ENCRYPT", "JSON_COMPACT", "JSON_DETAILED", "JSON_LOOSE", "SETVAL", "TRIM_ORACLE",
        };

        // A sequence's name in PostgreSQL's NEXTVAL('s'), when it needs no quotes.
        private static readonly Regex SequenceName = new(
            @"^(?:public\.)?(?<name>[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)?)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexDefaults.MatchTimeout);

        // ---- Sequences ----

        // What goes before and after a sequence's name to take its next value, or to give the last one taken; null when
        // the target has no sequences, or nothing that gives the last value.
        private (string Before, string After)? SequenceForm(bool next) => (to, next) switch
        {
            (SqlDialect.SqlServer, true) => ("NEXT VALUE FOR ", string.Empty),
            (SqlDialect.PostgreSql, _) => ($"{(next ? NextValue : CurrentValue)}('", "')"),
            (SqlDialect.Oracle, _) => (string.Empty, next ? $".{NextValue}" : $".{CurrentValue}"),
            (SqlDialect.Snowflake, true) => (string.Empty, $".{NextValue}"),
            _ => null,
        };

        private void SequenceChange(string written, (string Before, string After) form) => Change($"{written} → {form.Before}s{form.After}");

        // NEXTVAL(s) or LASTVAL(s). The name is left to the rules for names. Returns where to go on.
        private int SequenceCall(string sql, List<SqlToken> tokens, int i, int close, List<Edit> edits)
        {
            if (SequenceForm(tokens[i].Is(NextValue)) is not { } form) return KeepCall(sql, tokens, i);

            edits.Add(new Edit(tokens[i].Start, tokens[i + 1].End, form.Before));
            edits.Add(new Edit(tokens[close].Start, tokens[close].End, form.After));
            SequenceChange($"{tokens[i].Value.ToUpperInvariant()}(s)", form);
            return i + 1;
        }

        private static bool IsValueFor(List<SqlToken> tokens, int i) =>
            IsAny(tokens, i, "NEXT", "PREVIOUS") && IsAny(tokens, i + 1, "VALUE") && IsAny(tokens, i + 2, "FOR")
            && i + 3 < tokens.Count && IsName(tokens[i + 3]);

        // NEXT VALUE FOR s or PREVIOUS VALUE FOR s.
        private void SequenceWords(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var next = tokens[i].Is("NEXT");
            var written = next ? "NEXT VALUE FOR" : "PREVIOUS VALUE FOR";
            if (SequenceForm(next) is not { } form)
            {
                Keep($"{written} has no direct {Name(to)} form, so it is kept as written.");
                return;
            }

            if (next && ToSqlServer) return;

            var last = i + 3;
            while (last + 2 < tokens.Count && tokens[last + 1].IsSymbol(".") && IsName(tokens[last + 2])) last += 2;
            edits.Add(new Edit(tokens[i].Start, tokens[i + 3].Start, form.Before));
            edits.Add(new Edit(tokens[last].End, tokens[last].End, form.After, IsSuffix: true));
            SequenceChange($"{written} s", form);
        }

        // ---- To MariaDB ----

        // Oracle's and Snowflake's s.NEXTVAL, Oracle's MINUS, and what SQL Server's temporal tables have that MariaDB's
        // don't. False for any other word.
        private bool ToMariaDbWord(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            if (t.Is(NextValue) || t.Is(CurrentValue))
            {
                return from is SqlDialect.Oracle or SqlDialect.Snowflake && i > 1 && tokens[i - 1].IsSymbol(".") && ReadSequence(tokens, i, edits);
            }

            if (t.Is("MINUS") && !IsDotted(tokens, i)) return ReplaceWord(t, "EXCEPT", edits);
            if (!t.Is("SYSTEM_TIME") || !IsAny(tokens, i - 1, "FOR")) return false;

            Keep(IsAny(tokens, i + 1, "CONTAINED")
                ? "FOR SYSTEM_TIME CONTAINED IN has no direct MariaDB form, so it is kept as written."
                : TemporalTimes);
            return true;
        }

        private const string TemporalTimes =
            "FOR SYSTEM_TIME is in both, but SQL Server reads its time as UTC, and MariaDB as the session's time zone.";

        // s.NEXTVAL → NEXTVAL(s), and s.CURRVAL → LASTVAL(s).
        private bool ReadSequence(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var start = OperandStart(tokens, i);
            var function = tokens[i].Is(NextValue) ? NextValue : LastValue;
            edits.Add(new Edit(tokens[start].Start, tokens[start].Start, $"{function}("));
            edits.Add(new Edit(tokens[i - 1].Start, tokens[i].End, ")"));
            Change($"s.{tokens[i].Value.ToUpperInvariant()} → {function}(s)");
            return true;
        }

        // A function MariaDB has and MySQL doesn't. Returns where to go on, or -1 for one that MySQL's rules handle.
        private int ToMariaDbFunction(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var close = SqlQueryModel.Close(tokens, i + 1);
            switch (tokens[i].Value.ToUpperInvariant())
            {
                case "NVL" or "NVL2":
                    return i + 1;
                case "TO_CHAR":
                    Keep($"{SqlText.Between(sql, tokens, i, close)} is kept as written, but MariaDB's TO_CHAR takes only dates and times, with fewer format codes.");
                    return i + 1;
                case NextValue or CurrentValue when from == SqlDialect.PostgreSql && close == i + 3 && tokens[i + 2].Kind == SqlTokenKind.String:
                    return SequenceText(sql, tokens, i, edits);
                default:
                    return -1;
            }
        }

        // PostgreSQL's NEXTVAL('s') → NEXTVAL(s), and CURRVAL('s') → LASTVAL(s).
        private int SequenceText(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var name = SequenceName.Match(tokens[i + 2].Value);
            if (!name.Success) return KeepCall(sql, tokens, i);

            var function = tokens[i].Is(NextValue) ? NextValue : LastValue;
            edits.Add(new Edit(tokens[i].Start, tokens[i + 3].End, $"{function}({name.Groups["name"].Value})"));
            Change($"{tokens[i].Value.ToUpperInvariant()}('s') → {function}(s)");
            return i + 4;
        }

        // OFFSET n ROWS FETCH FIRST n ROWS ONLY, or one of its two parts, in the order MariaDB wants them.
        private static bool IsOffsetFetch(List<SqlToken> tokens, int i, PagingTail tail)
        {
            var isOffset = tokens[i].Is("OFFSET") && IsAny(tokens, i + 2, "ROWS", "ROW");
            var isFetch = tokens[i].Is("FETCH") && tail.Offset is null;
            return (isOffset || isFetch) && !tokens.Skip(i).Take(tail.Last - i + 1).Any(t => t.Is("LIMIT"));
        }

        private void CheckFetch(PagingTail tail)
        {
            CheckLimit(Bound(tail.Offset), "OFFSET");
            CheckLimit(Bound(tail.Limit), "FETCH");
        }

        // ---- From MariaDB ----

        // A word that only MariaDB has, as the target's, or kept as written with why. False for any other.
        private bool FromMariaDbWord(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            if (IsDotted(tokens, i)) return false;

            if (IsValueFor(tokens, i))
            {
                SequenceWords(tokens, i, edits);
                return true;
            }

            if (t.Is("SYSTEM_TIME") && IsAny(tokens, i - 1, "FOR"))
            {
                Keep(ToSqlServer ? TemporalTimes : $"FOR SYSTEM_TIME has no direct {Name(to)} form, so it is kept as written.");
                return true;
            }

            // SQL Server's FOR SYSTEM_TIME AS OF takes the text alone.
            if (ToSqlServer && t.Is("TIMESTAMP") && IsAny(tokens, i - 1, "OF") && i + 1 < tokens.Count && tokens[i + 1].Kind == SqlTokenKind.String)
            {
                edits.Add(new Edit(t.Start, tokens[i + 1].Start, string.Empty));
                Change("AS OF TIMESTAMP 'text' → AS OF 'text'");
                return true;
            }

            if (!t.Is("RETURNING") || to is not (SqlDialect.SqlServer or SqlDialect.Snowflake or SqlDialect.BigQuery)) return false;

            Keep($"RETURNING has no direct {Name(to)} form, so it is kept as written.");
            return true;
        }

        // A function that MariaDB has and MySQL doesn't. Returns where to go on, or -1 for one that MySQL's rules handle.
        private int FromMariaDbFunction(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var close = SqlQueryModel.Close(tokens, i + 1);
            var name = tokens[i].Value.ToUpperInvariant();
            switch (name)
            {
                case NextValue or LastValue when close > i + 2:
                    return SequenceCall(sql, tokens, i, close, edits);
                case "ROWNUM" when ToOracle:
                    return NoBrackets(tokens, i, close, name, edits);
                case "LENGTHB":
                    return ByteLength(tokens, i, edits);
                case "CHR" when ToSqlServer:
                    return RenameCall(tokens, i, "CHAR", edits);
                case "ROWNUM":
                case "ADD_MONTHS" or "SYS_GUID" or "NVL2" when ToSqlServer || to == SqlDialect.PostgreSql:
                case "SYS_GUID" when !ToOracle:
                    return KeepCall(sql, tokens, i);
                default:
                    return OnlyInMariaDb.Contains(name) ? KeepCall(sql, tokens, i) : -1;
            }
        }

        // MariaDB's LIMIT … ROWS EXAMINED n, in the paging at tokens[i].
        private static bool HasRowsExamined(List<SqlToken> tokens, int i) =>
            tokens[i].Is("LIMIT") && tokens.Skip(i).Take(PagingEnd(tokens, i) - i + 1).Any(t => t.Is("EXAMINED"));

        // ---- Between MySQL and MariaDB ----

        // The two read nearly all of each other's SQL, so only what differs is rewritten: strings, names, comments and
        // parameters stay as they are. The tokens are read with strings and comments blanked, at the same places. A --
        // left after that is two minus signs.
        private string BetweenMySqlAndMariaDb(string sql)
        {
            VersionComments(sql);
            var tokens = SqlText.Tokens(MySqlSource.Mask(sql).Replace("--", "-+", StringComparison.Ordinal));
            var edits = new List<Edit>();
            var i = 0;
            while (i < tokens.Count)
            {
                var next = ToMariaDb ? MySqlToMariaDb(sql, tokens, i, edits) : MariaDbToMySql(sql, tokens, i, edits);
                i = Math.Max(next, i + 1);
            }

            return Apply(sql, edits);
        }

        // Comments whose text one of the two runs and the other skips: MariaDB's /*M! … */, and those for a version that
        // MariaDB takes as MySQL's own, or that MySQL hasn't come to.
        private void VersionComments(string sql)
        {
            var i = 0;
            while (i < sql.Length)
            {
                var end = MySqlText.Skip(sql, i);
                if (end > i) VersionComment(sql[i..end]);
                i = Math.Max(end, i + 1);
            }
        }

        private void VersionComment(string piece)
        {
            var own = piece.StartsWith("/*M!", StringComparison.Ordinal);
            if (!own && !piece.StartsWith("/*!", StringComparison.Ordinal)) return;

            var digits = string.Concat(piece.Skip(own ? 4 : 3).TakeWhile(char.IsDigit));
            var version = int.TryParse(digits, out var number) ? number : 0;
            var skipped = ToMariaDb ? !own && version is >= 50700 and <= 99999 : own || version >= 100000;
            if (skipped)
            {
                var start = $"/*{(own ? "M" : string.Empty)}!{digits}";
                Keep($"{Name(from)} runs what is in {start} … */, but it is only a comment in {Name(to)}. It is kept as written.");
            }
        }

        private static bool IsCall(List<SqlToken> tokens, int i) =>
            tokens[i].Kind == SqlTokenKind.Word && i + 1 < tokens.Count && tokens[i + 1].IsSymbol("(") && !(i > 0 && tokens[i - 1].IsSymbol("."));

        private int MySqlToMariaDb(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            if (t.IsSymbol(">") && i > 0 && tokens[i - 1].IsSymbol("-") && tokens[i - 1].End == t.Start)
            {
                return JsonArrow(sql, tokens, i, edits);
            }

            if (t.Kind != SqlTokenKind.Word || IsDotted(tokens, i)) return i + 1;
            if (IsCall(tokens, i) && NotInMariaDbFromMySql.Contains(t.Value)) return KeepCall(sql, tokens, i);

            if (t.Is("FOR") && IsAny(tokens, i + 1, "SHARE", "UPDATE"))
            {
                return Lock(tokens, i, edits);
            }

            var why = t.Value.ToUpperInvariant() switch
            {
                "MEMBER" when IsAny(tokens, i + 1, "OF") => "MEMBER OF has no direct MariaDB form",
                "JSON" when IsAny(tokens, i - 1, "AS") && i + 1 < tokens.Count && tokens[i + 1].IsSymbol(")") => "CAST(x AS JSON) has no direct MariaDB form: its JSON is text",
                var word when word.StartsWith("UTF8MB4_0900_", StringComparison.Ordinal) => $"{t.Value} is MySQL's collation, which MariaDB has only from 11.4",
                _ => null,
            };
            if (why is not null) Keep($"{why}, so it is kept as written.");
            return i + 1;
        }

        // FOR SHARE → LOCK IN SHARE MODE. Neither it nor FOR UPDATE takes OF table in MariaDB.
        private int Lock(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var share = tokens[i + 1].Is("SHARE");
            if (IsAny(tokens, i + 2, "OF"))
            {
                Keep($"FOR {(share ? "SHARE" : "UPDATE")} OF has no direct MariaDB form, so it is kept as written: MariaDB locks the rows of every table.");
            }
            else if (share)
            {
                edits.Add(new Edit(tokens[i].Start, tokens[i + 1].End, "LOCK IN SHARE MODE"));
                Change("FOR SHARE → LOCK IN SHARE MODE");
            }

            return i + 2;
        }

        // a->'$.b' → JSON_EXTRACT(a, '$.b'), and a->>'$.b' → JSON_UNQUOTE(JSON_EXTRACT(a, '$.b')), as MySQL defines them.
        // tokens[i] is the arrow's first >.
        private int JsonArrow(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var unquotes = i + 1 < tokens.Count && tokens[i + 1].IsSymbol(">") && tokens[i + 1].Start == tokens[i].End;
            var last = unquotes ? i + 1 : i;
            var arrow = unquotes ? "->>" : "->";
            var path = tokens[last].End;
            while (path < sql.Length && char.IsWhiteSpace(sql[path])) path++;
            var start = OperandStart(tokens, i - 2);
            if (start < 0 || path == sql.Length || sql[path] is not ('\'' or '"'))
            {
                Keep($"{arrow} has no direct MariaDB form here, so it is kept as written. MariaDB would use JSON_EXTRACT(a, path).");
                return last + 1;
            }

            var end = MySqlText.Skip(sql, path);
            edits.Add(new Edit(tokens[start].Start, tokens[start].Start, unquotes ? "JSON_UNQUOTE(JSON_EXTRACT(" : "JSON_EXTRACT("));
            edits.Add(new Edit(tokens[i - 2].End, path, ", "));
            edits.Add(new Edit(end, end, unquotes ? "))" : ")"));
            Change(unquotes ? "a->>path → JSON_UNQUOTE(JSON_EXTRACT(a, path))" : "a->path → JSON_EXTRACT(a, path)");
            return last + 1;
        }

        private int MariaDbToMySql(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            if (t.Kind != SqlTokenKind.Word || IsDotted(tokens, i)) return i + 1;

            // A column can be named offset.
            if (t.Is("LIMIT") || t.Is("FETCH") || (t.Is("OFFSET") && IsAny(tokens, i + 2, "ROWS", "ROW")))
            {
                return PagingFromMariaDb(sql, tokens, i, edits);
            }

            if (IsCall(tokens, i))
            {
                var name = t.Value.ToUpperInvariant();
                return name switch
                {
                    "NVL" => RenameCall(tokens, i, "IFNULL", edits),
                    "LENGTHB" => RenameCall(tokens, i, "LENGTH", edits),
                    "VALUE" => RenameCall(tokens, i, "VALUES", edits),
                    _ when NotInMySqlFromMariaDb.Contains(name) => KeepCall(sql, tokens, i),
                    _ => i + 1,
                };
            }

            if (IsValueFor(tokens, i))
            {
                SequenceWords(tokens, i, edits);
                return i + 3;
            }

            KeepMariaDbWord(tokens, i);
            return i + 1;
        }

        private void KeepMariaDbWord(List<SqlToken> tokens, int i)
        {
            var word = tokens[i].Value.ToUpperInvariant();
            var none = word switch
            {
                "SYSTEM_TIME" when IsAny(tokens, i - 1, "FOR") => "FOR SYSTEM_TIME",
                "PORTION" when IsAny(tokens, i - 1, "FOR") && IsAny(tokens, i + 1, "OF") => "FOR PORTION OF",
                "WAIT" when IsAny(tokens, i - 1, "UPDATE", "MODE") => "WAIT",
                "RETURNING" => word,
                _ => null,
            };
            if (none is not null) Keep($"{none} has no direct MySQL form, so it is kept as written.");
            if (word is "INTERSECT" or "EXCEPT") Keep($"{word} is kept as written, but MySQL has it only from 8.0.31.");
        }

        // OFFSET … FETCH → LIMIT.
        private int PagingFromMariaDb(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            if (HasRowsExamined(tokens, i))
            {
                return KeepPaging(sql, tokens, i, "MySQL's LIMIT has no ROWS EXAMINED.");
            }

            if (tokens[i].Is("LIMIT")) return i + 1;

            var tail = ReadPaging(tokens, i);
            if (tail.WithTies)
            {
                return KeepPaging(sql, tokens, i, "MySQL has no WITH TIES in its paging.");
            }

            if (tail is { Limit: null, Offset: null }) return i + 1;

            ReplacePaging(tokens, i, tail.Last, SqlText.Between(sql, tokens, i, tail.Last), LimitForMySql(tail), edits);
            return tail.Last + 1;
        }

        // With a ? for both the offset comes first, as the values do.
        private static string LimitForMySql(PagingTail tail) =>
            tail is { Offset: MySqlQuery.Placeholder, Limit: MySqlQuery.Placeholder }
                ? $"LIMIT {tail.Offset}, {tail.Limit}"
                : LimitText(tail.Limit ?? MySqlStatementParser.AllRows, tail.Offset);
    }
}
