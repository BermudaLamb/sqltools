using System.Globalization;
using SqlAnywhereSyntax = SqlTools.Breakdowns.SqlAnywhere.SqlAnywhereSyntax;

namespace SqlTools.Breakdowns.LinqToSql;

// SAP SQL Anywhere's rules (#184). SQL Anywhere reads SQL Server's Transact-SQL as well as its own Watcom SQL, so SQL
// Server's rules are its own, but for what these change. It pages with TOP n START AT m, which counts rows from 1, or
// with LIMIT when the reserved_keywords option has it, and its TOP takes a number or a variable without brackets.
// Watcom SQL's parameters are :name and ?, and Transact-SQL's are @name and ?. It reads "names" and [names] both, and
// joins text with || as well as +. Its current time is CURRENT TIMESTAMP (and NOW and GETDATE), its LENGTH counts
// characters, its LIST joins a group's values into one string, and a recursive CTE needs WITH RECURSIVE. It has no
// TOP PERCENT or WITH TIES, IIF, TRY_CONVERT, OUTPUT, RETURNING or ON CONFLICT. Going from SQL Anywhere, its TOP with
// START AT and its FIRST are read as the others' paging, CURRENT TIMESTAMP and the like as CURRENT_TIMESTAMP, its IF
// expressions as CASE, and each ? as the target's numbered parameter. KEY JOIN, FOR UPDATE, FOR READ ONLY, FOR XML,
// FOR JSON, OPTION, a LIST that can't be renamed, and its own functions are kept as written with why.
public static partial class SqlDialectConverter
{
    private sealed partial class Run
    {
        // SQL Anywhere's current time, its special value.
        private const string SqlAnywhereNow = "CURRENT TIMESTAMP";

        // The most rows LIMIT is written with for an offset alone, as SqlTools.SqlAnywhere writes it.
        private const string SqlAnywhereAllRows = "2147483647";

        // As SqlTools.SqlAnywhere notes a query read with LIMIT.
        private const string SqlAnywhereLimitNote =
            "LIMIT is a keyword only when the database's reserved_keywords option has it, which SQL Anywhere 12 doesn't by default: TOP n START AT m runs without it.";

        private const string SqlAnywhereCounts =
            "SQL Anywhere's TOP and START AT take a number or a variable, not an expression.";

        // The others' functions that SQL Anywhere doesn't have, with what it would use instead.
        private static readonly Dictionary<string, string> NotInSqlAnywhere = new(StringComparer.OrdinalIgnoreCase)
        {
            ["TRY_CONVERT"] = " SQL Anywhere would use CAST or CONVERT, which raise an error where TRY_CONVERT gives NULL.",
            ["TRY_CAST"] = " SQL Anywhere would use CAST, which raises an error where TRY_CAST gives NULL.",
            ["TRY_PARSE"] = " SQL Anywhere would use CAST or CONVERT.",
            ["PARSE"] = " SQL Anywhere would use CAST or CONVERT.",
            ["CHOOSE"] = " SQL Anywhere would use CASE.",
            ["CONCAT"] = " SQL Anywhere would join the values with ||, or with STRING(…), which takes a NULL as ''.",
            ["CONCAT_WS"] = " SQL Anywhere would join the values with ||.",
            ["STRING_SPLIT"] = " SQL Anywhere would use its sa_split_list procedure.",
            ["FORMAT"] = " SQL Anywhere would use DATEFORMAT for a date, or STR for a number.",
            ["EOMONTH"] = " SQL Anywhere would use DATEADD.",
            ["JSON_VALUE"] = string.Empty,
            ["JSON_QUERY"] = string.Empty,
            ["OPENJSON"] = string.Empty,
            ["ARRAY_AGG"] = " SQL Anywhere has no arrays in a query: LIST joins a group's values into one string.",
        };

        // SQL Anywhere's functions that the others don't have, or have with other arguments.
        private static readonly HashSet<string> OnlyInSqlAnywhere = new(StringComparer.OrdinalIgnoreCase)
        {
            "ARGN", "BYTE_LENGTH", "BYTE_SUBSTR", "CONNECTION_PROPERTY", "DATEFORMAT", "DB_PROPERTY", "DOW", "ERRORMSG",
            "HEXTOINT", "INTTOHEX", "NUMBER", "PROPERTY", "STRING", "TODAY", "TRACEBACK", "YMD",
        };

        // What SQL Anywhere's own text was read as, before the rules: the text it became, and how it was written.
        private readonly List<(string Read, string Written)> _sqlAnywhereReads = [];

        private bool ToSqlAnywhere => to == SqlDialect.SqlAnywhere;

        private bool FromSqlAnywhere => from == SqlDialect.SqlAnywhere;

        // SQL Anywhere's own dialect, with :name and "names", rather than its Transact-SQL.
        private bool ToWatcom => ToSqlAnywhere && sqlAnywhere == SqlAnywhereSyntax.Watcom;

        // ---- Text read before the rest ----

        // SQL Anywhere's own text as the others' rules read it: TOP n START AT m as LIMIT n OFFSET m at the end of its
        // SELECT, FIRST as TOP 1, CURRENT TIMESTAMP and the like as CURRENT_TIMESTAMP, IF … ENDIF as CASE, and each ?
        // as the target's numbered parameter.
        private string ReadSqlAnywhere(string sql)
        {
            var tokens = SqlText.Tokens(sql);
            var edits = new List<Edit>();
            var count = 0;
            var k = 0;
            while (k < tokens.Count)
            {
                var t = tokens[k];
                var last = k;
                if (t.IsSymbol("?"))
                {
                    var written = SqlAnywherePlaceholder(sql, ref count);
                    if (written != "?") edits.Add(new Edit(t.Start, t.End, written));
                }
                else if (t.Is("SELECT"))
                {
                    last = ReadRowLimit(sql, tokens, k, edits);
                }
                else if (t.Is("CURRENT") && !IsDotted(tokens, k))
                {
                    last = ReadSpecialValue(tokens, k, edits);
                }

                k = last + 1;
            }

            IfExpressions(tokens, edits);
            return Apply(sql, edits);
        }

        // A ? as the target writes it: kept for the dialects that have ? too, numbered for the others.
        private string SqlAnywherePlaceholder(string sql, ref int count)
        {
            if (ToMySql || ToSqlite || ToBigQuery || to == SqlDialect.Snowflake) return MySqlQuery.Placeholder;

            count++;
            while (ToSqlServer && sql.Contains($"@p{count}", StringComparison.OrdinalIgnoreCase)) count++;
            var written = Target switch
            {
                SqlDialect.SqlServer => $"@p{count}",
                SqlDialect.Oracle => $":{count}",
                _ => $"${count}",
            };
            Change($"? → {written}");
            return written;
        }

        // SELECT [DISTINCT|ALL] FIRST, or TOP n START AT m. Returns the index of the last token it read.
        private int ReadRowLimit(string sql, List<SqlToken> tokens, int select, List<Edit> edits)
        {
            var at = select + 1;
            if (IsAny(tokens, at, "DISTINCT", "ALL")) at++;
            if (IsAny(tokens, at, "FIRST") && StartsColumn(tokens, at + 1))
            {
                edits.Add(new Edit(tokens[at].Start, tokens[at].End, "TOP 1"));
                _sqlAnywhereReads.Add(("TOP 1", "FIRST"));
                return at;
            }

            if (!IsAny(tokens, at, "TOP") || !IsAny(tokens, at + 2, "START") || !IsAny(tokens, at + 3, "AT") || at + 4 >= tokens.Count)
            {
                return select;
            }

            var (count, start) = (tokens[at + 1], tokens[at + 4]);
            var original = SqlText.Between(sql, tokens, at, at + 4);
            var end = SelectEnd(tokens, at + 5);
            var countIsValue = count.Is("ALL") || count.Kind is SqlTokenKind.Number or SqlTokenKind.Parameter;
            if (!countIsValue || !long.TryParse(start.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var row) || row < 1 || end < 0)
            {
                var why = end < 0
                    ? $"its SELECT is one of a UNION, INTERSECT or EXCEPT, where {Name(to)} would page the whole query."
                    : $"START AT counts rows from 1, and {Name(to)}'s offset is the rows skipped, so it's converted only when it's a number.";
                Keep($"{original} is kept as written: {why}");
                return at + 4;
            }

            // TOP n START AT m skips m - 1 rows.
            var offset = (row - 1).ToString(CultureInfo.InvariantCulture);
            var paging = count.Is("ALL") ? $"OFFSET {offset}" : $"LIMIT {count.Value} OFFSET {offset}";
            edits.Add(new Edit(tokens[at].Start, at + 5 < tokens.Count ? tokens[at + 5].Start : tokens[at + 4].End, string.Empty));
            edits.Add(new Edit(tokens[end].End, tokens[end].End, $" {paging}"));
            _sqlAnywhereReads.Add((paging, original));
            return at + 4;
        }

        // Whether a column can start at tokens[k], so a FIRST before it is SQL Anywhere's, not a column named first, as
        // SqlTools.SqlAnywhere reads it.
        private static bool StartsColumn(List<SqlToken> tokens, int k) =>
            k < tokens.Count && !IsAny(tokens, k, "FROM", "AS", "INTO")
            && (tokens[k].Kind is SqlTokenKind.Word or SqlTokenKind.QuotedName or SqlTokenKind.Number or SqlTokenKind.Parameter or SqlTokenKind.String
                || tokens[k].IsSymbol("*") || tokens[k].IsSymbol("(") || tokens[k].IsSymbol("?"));

        // The last token of the SELECT whose columns start at tokens[from]: before a ) or ; that closes it, or the FOR
        // and OPTION that SQL Anywhere has after ORDER BY. -1 when a UNION, INTERSECT or EXCEPT comes first.
        private static int SelectEnd(List<SqlToken> tokens, int from)
        {
            var depth = 0;
            for (var k = from; k < tokens.Count; k++)
            {
                var t = tokens[k];
                if (t.IsSymbol("(")) depth++;
                else if (t.IsSymbol(")")) depth--;
                if (depth < 0 || (depth == 0 && EndsSelect(tokens, k))) return k - 1;
                if (depth == 0 && IsAny(tokens, k, "UNION", "INTERSECT", "EXCEPT")) return -1;
            }

            return tokens.Count - 1;
        }

        // A ; or what SQL Anywhere has after ORDER BY: FOR UPDATE, FOR READ ONLY, FOR XML, FOR JSON and OPTION (…).
        private static bool EndsSelect(List<SqlToken> tokens, int k) =>
            tokens[k].IsSymbol(";")
            || (tokens[k].Is("FOR") && IsAny(tokens, k + 1, "UPDATE", "READ", "XML", "JSON"))
            || (tokens[k].Is("OPTION") && k + 1 < tokens.Count && tokens[k + 1].IsSymbol("("));

        // CURRENT TIMESTAMP, CURRENT DATE, CURRENT TIME and CURRENT USER as the ANSI words with an underscore. Returns
        // the index of the last token it read.
        private int ReadSpecialValue(List<SqlToken> tokens, int k, List<Edit> edits)
        {
            if (IsAny(tokens, k + 1, "UTC") && IsAny(tokens, k + 2, "TIMESTAMP"))
            {
                Keep($"CURRENT UTC TIMESTAMP is SQL Anywhere's time in UTC, which {Name(to)} writes another way, so it is kept as written.");
                return k + 2;
            }

            if (!IsAny(tokens, k + 1, "TIMESTAMP", "DATE", "TIME", "USER") || IsDotted(tokens, k + 1)) return k;

            var word = tokens[k + 1].Value.ToUpperInvariant();
            edits.Add(new Edit(tokens[k].Start, tokens[k + 1].End, $"CURRENT_{word}"));
            _sqlAnywhereReads.Add(($"CURRENT_{word}", $"CURRENT {word}"));
            return k + 1;
        }

        // IF a THEN b ELSE c ENDIF, SQL Anywhere's IF expression, as CASE WHEN a THEN b ELSE c END. An IF statement,
        // which ends with END IF, is left as it is.
        private void IfExpressions(List<SqlToken> tokens, List<Edit> edits)
        {
            var open = new Stack<int>();
            for (var k = 0; k < tokens.Count; k++)
            {
                if (tokens[k].Is("IF") && !IsAny(tokens, k - 1, "END") && !IsAny(tokens, k + 1, "EXISTS") && !(k + 1 < tokens.Count && tokens[k + 1].IsSymbol("(")))
                {
                    open.Push(k);
                }
                else if ((tokens[k].Is("ENDIF") || (tokens[k].Is("IF") && IsAny(tokens, k - 1, "END"))) && open.Count > 0)
                {
                    var start = open.Pop();
                    if (!tokens[k].Is("ENDIF")) continue;

                    edits.Add(new Edit(tokens[start].Start, tokens[start].End, "CASE WHEN"));
                    edits.Add(new Edit(tokens[k].Start, tokens[k].End, "END"));
                    Change("IF … THEN … ELSE … ENDIF → CASE WHEN … THEN … ELSE … END");
                }
            }
        }

        // The notes of what SQL Anywhere's own text was read as, with it as it was written; or a note of its own when
        // the rules left what it was read as alone.
        private void SqlAnywhereNotes()
        {
            foreach (var (read, written) in _sqlAnywhereReads)
            {
                var changed = Rewritten(Converted, read, written);
                var kept = Rewritten(Kept, read, written);
                if (!changed && !kept) Change($"{written} → {read}");
            }
        }

        private static bool Rewritten(List<string> notes, string read, string written)
        {
            var said = false;
            for (var n = 0; n < notes.Count; n++)
            {
                if (!notes[n].StartsWith(read + " ", StringComparison.Ordinal)) continue;
                notes[n] = written + notes[n][read.Length..];
                said = true;
            }

            return said;
        }

        // ---- To SQL Anywhere: names and parameters ----

        // To Watcom SQL, which reads "names" and [names] both: a backtick name as "name". To Transact-SQL, whose
        // quoted_identifier option is off for Open Client and jConnect, SQL Server's [names]. False to leave it to
        // the others' rules.
        private bool QuoteToSqlAnywhere(SqlToken t, bool backtick, List<Edit> edits)
        {
            if (!ToWatcom) return false;
            if (backtick)
            {
                edits.Add(new Edit(t.Start, t.End, $"\"{t.Value.Replace("\"", "\"\"", StringComparison.Ordinal)}\""));
                Change("`names` → \"names\"");
            }

            return true;
        }

        // A parameter as Watcom SQL writes it: @name as :name. A $1 and a :1 are left for Placeholders, which writes ?.
        private static string? WatcomParameter(string parameter) =>
            parameter[0] == '@' ? $":{parameter[1..]}" : null;

        // ---- To SQL Anywhere: paging ----

        // SELECT TOP: TOP (10) → TOP 10, TOP (@n) → TOP :n. Returns the index of the last token it read.
        private int TopToSqlAnywhere(string sql, List<SqlToken> tokens, int at, List<Edit> edits)
        {
            if (at + 1 >= tokens.Count) return at;

            var bracketed = tokens[at + 1].IsSymbol("(");
            var last = bracketed ? SqlQueryModel.Close(tokens, at + 1) : at + 1;
            var count = bracketed ? SqlText.Between(sql, tokens, at + 2, last - 1) : tokens[last].Value;
            var original = SqlText.Between(sql, tokens, at, last);
            if (IsAny(tokens, last + 1, "PERCENT") || (IsAny(tokens, last + 1, "WITH") && IsAny(tokens, last + 2, "TIES")))
            {
                var kind = IsAny(tokens, last + 1, "PERCENT") ? "PERCENT" : "WITH TIES";
                Keep($"{original} {kind} has no SQL Anywhere form, so it is kept as written. SQL Anywhere's TOP takes a number of rows only.");
                return last;
            }

            var single = bracketed ? last == at + 3 : last == at + 1;
            var value = tokens[last - (bracketed ? 1 : 0)];
            if (!single || value.Kind is not (SqlTokenKind.Number or SqlTokenKind.Parameter) || (value.Kind == SqlTokenKind.Number && !IsWholeNumber(count)))
            {
                Keep($"{original} is kept as written: {SqlAnywhereCounts}");
                return last;
            }

            var written = value.Kind == SqlTokenKind.Parameter ? Renamed(count) ?? count : count;
            if (bracketed || written != count)
            {
                edits.Add(new Edit(tokens[at].Start, tokens[last].End, $"TOP {written}"));
                Change($"{original} → TOP {written}");
            }

            return last;
        }

        // To SQL Anywhere: TOP n for a number of rows alone, TOP n START AT m with an offset that's a number, and
        // LIMIT n OFFSET m with one that's a variable. Returns where to go on.
        private int PagingToSqlAnywhere(string sql, List<SqlToken> tokens, int i, PagingTail tail, string original, Scope scope, List<Edit> edits)
        {
            if (tail.WithTies || tail.Percent)
            {
                return KeepPaging(sql, tokens, i, $"SQL Anywhere has no {(tail.Percent ? "PERCENT" : "WITH TIES")} in its paging: its TOP takes a number of rows only.");
            }

            var (offset, limit, last) = (tail.Offset, tail.Limit, tail.Last);
            var before = i > 0 ? tokens[i - 1].End : tokens[i].Start;
            if (limit is null && offset is null)
            {
                // LIMIT ALL: no limit at all.
                if (tail.LimitAll)
                {
                    edits.Add(new Edit(before, tokens[last].End, string.Empty));
                    Change($"{original} dropped");
                }

                return last + 1;
            }

            long? startAt = null;
            if (long.TryParse(offset, NumberStyles.None, CultureInfo.InvariantCulture, out var skipped)) startAt = skipped + 1;
            if (scope.AfterSelect is { } select && (offset is null || startAt is not null))
            {
                var top = $"TOP {limit ?? "ALL"}" + (startAt is null ? string.Empty : string.Create(CultureInfo.InvariantCulture, $" START AT {startAt}"));
                edits.Add(new Edit(before, tokens[last].End, string.Empty));
                edits.Add(new Edit(select, select, $" {top}"));
                Change($"{original} → {top}");
                return last + 1;
            }

            var text = $"LIMIT {limit ?? SqlAnywhereAllRows}" + (offset is null ? string.Empty : $" OFFSET {offset}");
            ReplacePaging(tokens, i, last, original, text, edits);
            Keep(SqlAnywhereLimitNote);
            return last + 1;
        }

        // ---- To SQL Anywhere: words ----

        // A word SQL Anywhere writes another way, or has no form for, kept as written with why. False for any other.
        private bool ToSqlAnywhereWord(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            var previous = i > 0 ? tokens[i - 1] : (SqlToken?)null;
            var next = i + 1 < tokens.Count ? tokens[i + 1] : (SqlToken?)null;
            if (IsDotted(tokens, i)) return false;
            var called = next is { } open && open.IsSymbol("(");
            if (IsAny(tokens, i, "CURRENT_TIMESTAMP", "LOCALTIMESTAMP", "SYSDATE", "SYSTIMESTAMP") && !called)
            {
                return ReplaceWord(t, SqlAnywhereNow, edits);
            }

            if (IsAny(tokens, i, "CURRENT_DATE", "CURRENT_TIME") && !called)
            {
                return ReplaceWord(t, t.Value.ToUpperInvariant().Replace('_', ' '), edits);
            }

            var word = t.Value.ToUpperInvariant();
            var why = word switch
            {
                "OUTPUT" when IsAny(tokens, i + 1, "INSERTED", "DELETED") =>
                    "OUTPUT has no SQL Anywhere form, so it is kept as written. SQL Anywhere would query the rows before or after the statement.",
                "RETURNING" => "RETURNING has no SQL Anywhere form, so it is kept as written. SQL Anywhere would query the rows after the statement.",
                "CONFLICT" when previous is { } on && on.Is("ON") =>
                    "ON CONFLICT has no SQL Anywhere form, so it is kept as written. SQL Anywhere would use INSERT … ON EXISTING UPDATE, or MERGE.",
                "ON" when previous is { } distinct && distinct.Is("DISTINCT") =>
                    "DISTINCT ON has no SQL Anywhere form, so it is kept as written. SQL Anywhere would number the rows with ROW_NUMBER() and keep the first.",
                "PATH" when IsAny(tokens, i - 1, "XML", "JSON") && IsAny(tokens, i - 2, "FOR") =>
                    $"FOR {tokens[i - 1].Value.ToUpperInvariant()} PATH has no SQL Anywhere form, so it is kept as written. SQL Anywhere has FOR {tokens[i - 1].Value.ToUpperInvariant()} RAW, AUTO and EXPLICIT.",
                _ => null,
            };
            if (why is null) return false;

            Keep(why);
            return true;
        }

        // ---- To SQL Anywhere: functions ----

        // To SQL Anywhere: its current time, LENGTH, LIST, YMD and CASE, or what it has no form for. Returns where to
        // go on, or -1 for a function SQL Server's rules handle.
        private int ToSqlAnywhereFunction(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            if (ToSqlAnywhereWord(tokens, i, edits)) return i + 1;

            var close = SqlQueryModel.Close(tokens, i + 1);
            if (!tokens[close].IsSymbol(")")) return -1;

            var arguments = Arguments(tokens, i, close).Count;
            var name = tokens[i].Value.ToUpperInvariant();
            var call = SqlText.Between(sql, tokens, i, close);
            var within = IsAny(tokens, close + 1, "WITHIN");
            switch (name)
            {
                case "NOW" or "GETDATE" when arguments == 0:
                    // SQL Anywhere has both.
                    return close + 1;
                case "CURRENT_TIMESTAMP" or "LOCALTIMESTAMP" or "SYSDATETIME" or "SYSDATE" or "SYSTIMESTAMP" when arguments == 0:
                    return InPlaceOfCall(tokens, i, close, SqlAnywhereNow, edits);
                case "GETUTCDATE" or "SYSUTCDATETIME" or "UTC_TIMESTAMP" when arguments == 0:
                    return InPlaceOfCall(tokens, i, close, "CURRENT UTC TIMESTAMP", edits);
                case "CURRENT_DATE" when arguments == 0:
                    return InPlaceOfCall(tokens, i, close, "CURRENT DATE", edits);
                case "NOW" or "CURRENT_TIMESTAMP" or "LOCALTIMESTAMP" or "SYSDATETIME" or "SYSTIMESTAMP" or "CURRENT_DATE":
                    return KeepCall(sql, tokens, i);
                case "LEN":
                    return RenameCall(tokens, i, "LENGTH", edits);
                case "LENGTH" when !FromMySql:
                case "CHAR_LENGTH":
                    // SQL Anywhere's count characters. MySQL's LENGTH counts bytes, which its rules write as DATALENGTH.
                    return i + 1;
                case "DATEFROMPARTS" when arguments == 3:
                    return RenameCall(tokens, i, "YMD", edits);
                case "IIF" or "IFF" when arguments == 3:
                case "IF" when arguments == 3 && (FromMySql || FromBigQuery):
                    return CaseWhen(sql, tokens, i, close, edits);
                case "STRING_AGG" or "LISTAGG" when arguments == 2 && !within:
                case "GROUP_CONCAT" when arguments == 1 && FromMySql && !HasSeparator(tokens, i, close):
                case "GROUP_CONCAT" when arguments is 1 or 2 && FromSqlite:
                    // SQL Anywhere's LIST(value, separator ORDER BY …) is PostgreSQL's STRING_AGG, and ',' by default.
                    return RenameCall(tokens, i, "LIST", edits);
                case "STRING_AGG" or "LISTAGG" or "GROUP_CONCAT":
                    Keep($"{call}{(within ? " WITHIN GROUP (…)" : string.Empty)} has no direct SQL Anywhere form, so it is kept as written. SQL Anywhere would use LIST(value, separator ORDER BY …).");
                    return i + 1;
                default:
                    if (!NotInSqlAnywhere.TryGetValue(name, out var instead)) return -1;
                    Keep($"{call} has no SQL Anywhere form, so it is kept as written.{instead}");
                    return i + 1;
            }
        }

        // A call with no arguments, as SYSDATETIME(), in place of which SQL Anywhere has a word, as CURRENT TIMESTAMP.
        private int InPlaceOfCall(List<SqlToken> tokens, int i, int close, string text, List<Edit> edits)
        {
            edits.Add(new Edit(tokens[i].Start, tokens[close].End, text));
            Change($"{tokens[i].Value.ToUpperInvariant()}() → {text}");
            return close + 1;
        }

        // MySQL's GROUP_CONCAT(… SEPARATOR '…').
        private static bool HasSeparator(List<SqlToken> tokens, int i, int close) =>
            tokens.FindIndex(i, close - i, t => t.Is("SEPARATOR") || t.Is("ORDER")) >= 0;

        // ---- From SQL Anywhere ----

        // A word only SQL Anywhere has, kept as written with why. False for any other.
        private bool FromSqlAnywhereWord(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            if (IsDotted(tokens, i)) return false;

            var word = t.Value.ToUpperInvariant();
            var next = IsAny(tokens, i + 1, "UPDATE", "READ", "XML", "JSON") ? tokens[i + 1].Value.ToUpperInvariant() : null;
            var why = word switch
            {
                "KEY" when IsAny(tokens, i + 1, "JOIN") =>
                    $"KEY JOIN joins on the foreign key between the tables, which {Name(to)} has no form for, so it is kept as written. {Name(to)} would use JOIN … ON with the key's columns.",
                "NATURAL" when IsAny(tokens, i + 1, "JOIN") && to is SqlDialect.SqlServer or SqlDialect.SapAse or SqlDialect.BigQuery =>
                    $"NATURAL JOIN has no {Name(to)} form, so it is kept as written. {Name(to)} would use JOIN … ON with the columns of the same name.",
                "FOR" when next == "READ" => $"FOR READ ONLY has no {Name(to)} form in a query, so it is kept as written.",
                "FOR" when next == "UPDATE" && to is not (SqlDialect.PostgreSql or SqlDialect.Oracle or SqlDialect.MySql or SqlDialect.MariaDb or SqlDialect.SapAse) =>
                    $"FOR UPDATE has no {Name(to)} form in a query, so it is kept as written. {Name(to)} would lock the rows another way.",
                "FOR" when next == "XML" && to is not (SqlDialect.SqlServer or SqlDialect.SapAse) => $"FOR XML has no {Name(to)} form, so it is kept as written.",
                "FOR" when next == "JSON" && to != SqlDialect.SqlServer => $"FOR JSON has no {Name(to)} form, so it is kept as written.",
                "OPTION" when i + 1 < tokens.Count && tokens[i + 1].IsSymbol("(") =>
                    $"OPTION (…) sets SQL Anywhere's options for the query, which {Name(to)} has no form for, so it is kept as written.",
                _ => null,
            };
            if (why is null) return false;

            Keep(why);
            return true;
        }

        // LIST, ISNULL and IFNULL as the target writes them, or a function only SQL Anywhere has. Returns where to go
        // on, or -1 for a function the others handle.
        private int FromSqlAnywhereFunction(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            if (FromSqlAnywhereWord(tokens, i, edits)) return i + 1;

            var close = SqlQueryModel.Close(tokens, i + 1);
            if (!tokens[close].IsSymbol(")")) return -1;

            var arguments = Arguments(tokens, i, close);
            var name = tokens[i].Value.ToUpperInvariant();
            switch (name)
            {
                case "LIST":
                    return ListFromSqlAnywhere(sql, tokens, i, close, arguments, edits);
                case "IFNULL" when arguments.Count == 3:
                    Keep($"{SqlText.Between(sql, tokens, i, close)} is SQL Anywhere's IFNULL(a, b, c), b when a is NULL and c when it isn't, which {Name(to)} has no form for, so it is kept as written. {Name(to)} would use CASE.");
                    return i + 1;
                case "ISNULL" when arguments.Count > 2 && ToSqlServer:
                    // SQL Anywhere's ISNULL takes any number, as COALESCE does; SQL Server's takes two.
                    return RenameCall(tokens, i, "COALESCE", edits);
                default:
                    return OnlyInSqlAnywhere.Contains(name) ? KeepCall(sql, tokens, i) : -1;
            }
        }

        // SQL Anywhere's LIST(value [, separator] [ORDER BY …]), whose separator is ',' unless it's given.
        private int ListFromSqlAnywhere(string sql, List<SqlToken> tokens, int i, int close, List<(int First, int Last)> arguments, List<Edit> edits)
        {
            // Oracle's LISTAGG needs WITHIN GROUP, and MySQL's GROUP_CONCAT takes its separator after SEPARATOR.
            var aggregate = to switch
            {
                SqlDialect.SqlServer or SqlDialect.PostgreSql or SqlDialect.BigQuery => "STRING_AGG",
                SqlDialect.Snowflake or SqlDialect.Redshift => "LISTAGG",
                SqlDialect.Sqlite => "GROUP_CONCAT",
                SqlDialect.MySql or SqlDialect.MariaDb when arguments.Count == 1 => "GROUP_CONCAT",
                _ => null,
            };
            var ordered = HasOrder(tokens, i, close);
            var distinct = IsAny(tokens, i + 2, "DISTINCT");
            if (aggregate is null || arguments.Count is 0 or > 2 || ordered || distinct)
            {
                Keep($"{SqlText.Between(sql, tokens, i, close)} is SQL Anywhere's LIST, which joins a group's values into one string. {Name(to)} has no form for it as written, so it is kept as written.");
                return i + 1;
            }

            edits.Add(new Edit(tokens[i].Start, tokens[i].End, aggregate));
            if (arguments.Count == 1 && !ToMySql) edits.Add(new Edit(tokens[close].Start, tokens[close].Start, ", ','"));
            Change($"LIST() → {aggregate}()");
            return i + 1;
        }
    }
}
