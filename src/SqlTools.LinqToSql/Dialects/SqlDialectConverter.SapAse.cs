using System.Globalization;

namespace SqlTools.Breakdowns.LinqToSql;

// SAP ASE's rules (#183). ASE's Transact-SQL is the language SQL Server's grew from, so SQL Server's rules are its own,
// but for what these change: its TOP takes a number, without brackets, and pages with an offset as ROWS LIMIT n
// OFFSET m (16.0 SP03 and later); it joins text with || as well as +; and it has no CTEs, window functions, INTERSECT
// or EXCEPT, FULL or CROSS JOIN, APPLY, more than one row of VALUES, WITH TIES, PERCENT, or SQL Server's newer
// functions, such as TRY_CONVERT and FORMAT. Going from ASE, its ROWS LIMIT is the others' LIMIT, and its old outer
// joins (*= and =*), COMPUTE, AT ISOLATION, FOR BROWSE, PLAN and #temp tables are kept as written with why.
public static partial class SqlDialectConverter
{
    private sealed partial class Run
    {
        // SAP ASE's current time.
        private const string SapAseNow = "GETDATE()";

        // The most rows ROWS LIMIT is written with for an offset alone, as SqlTools.SapAse writes it.
        private const string SapAseAllRows = "2147483647";

        private const string RowsLimitNote = "ROWS LIMIT needs SAP ASE 16.0 SP03 or later: earlier versions have only SELECT TOP n.";

        private const string SapAseCounts =
            "SAP ASE's TOP takes a number, and its ROWS LIMIT and OFFSET a number or a variable, not an expression.";

        // SQL Server's functions that SAP ASE doesn't have, with what it would use instead.
        private static readonly Dictionary<string, string> NotInSapAse = new(StringComparer.OrdinalIgnoreCase)
        {
            ["TRY_CONVERT"] = " SAP ASE would use CONVERT, which raises an error where TRY_CONVERT gives NULL.",
            ["TRY_CAST"] = " SAP ASE would use CAST or CONVERT, which raise an error where TRY_CAST gives NULL.",
            ["TRY_PARSE"] = " SAP ASE would use CONVERT.",
            ["PARSE"] = " SAP ASE would use CONVERT.",
            ["CHOOSE"] = " SAP ASE would use CASE.",
            ["CONCAT_WS"] = " SAP ASE would join the values with +.",
            ["STRING_SPLIT"] = string.Empty,
            ["FORMAT"] = " SAP ASE would use CONVERT with a style, or STR.",
            ["EOMONTH"] = " SAP ASE would use DATEADD.",
            ["DATEFROMPARTS"] = " SAP ASE would use CONVERT.",
            ["JSON_VALUE"] = string.Empty,
            ["JSON_QUERY"] = string.Empty,
            ["OPENJSON"] = string.Empty,
        };

        // SAP ASE's functions that the others don't have.
        private static readonly HashSet<string> OnlyInSapAse = new(StringComparer.OrdinalIgnoreCase)
        {
            "STR_REPLACE", "SORTKEY", "COMPARE", "TO_UNICHAR", "UHIGHSURR", "ULOWSURR", "USCALAR", "PROC_ROLE", "SHOW_ROLE",
        };

        // Whether the source's ROWS LIMIT was read as LIMIT, so the notes can say ROWS LIMIT.
        private bool _rowsLimit;

        private bool ToSapAse => to == SqlDialect.SapAse;

        private bool FromSapAse => from == SqlDialect.SapAse;

        // ---- Text read before the rest ----

        // SAP ASE's ROWS LIMIT n [OFFSET m] is the others' LIMIT n [OFFSET m], so it's read as that.
        private string ReadSapAse(string sql)
        {
            var tokens = SqlText.Tokens(sql);
            var edits = new List<Edit>();
            for (var k = 0; k + 1 < tokens.Count; k++)
            {
                if (tokens[k].Is("ROWS") && tokens[k + 1].Is("LIMIT") && !IsAny(tokens, k - 1, "FETCH", "FIRST", "NEXT"))
                {
                    edits.Add(new Edit(tokens[k].Start, tokens[k + 1].Start, string.Empty));
                    _rowsLimit = true;
                }
            }

            return Apply(sql, edits);
        }

        // The notes of a ROWS LIMIT that was read as LIMIT, with the ROWS put back.
        private void RowsLimitNotes()
        {
            if (!_rowsLimit) return;

            var said = false;
            for (var n = 0; n < Converted.Count; n++)
            {
                if (!Converted[n].StartsWith("LIMIT ", StringComparison.Ordinal)) continue;
                Converted[n] = "ROWS " + Converted[n];
                said = true;
            }

            if (!said) Change("ROWS LIMIT → LIMIT");
        }

        // ---- To SAP ASE: paging ----

        // SELECT TOP: TOP (10) → TOP 10; TOP (@n) → ROWS LIMIT @n at the end of the SELECT. Returns the index of the
        // last token it read.
        private int TopToSapAse(string sql, List<SqlToken> tokens, int at, Scope scope, List<Edit> edits)
        {
            if (at + 1 >= tokens.Count) return at;

            var bracketed = tokens[at + 1].IsSymbol("(");
            var last = bracketed ? SqlQueryModel.Close(tokens, at + 1) : at + 1;
            var count = bracketed ? SqlText.Between(sql, tokens, at + 2, last - 1) : tokens[last].Value;
            var original = SqlText.Between(sql, tokens, at, last);
            if (IsAny(tokens, last + 1, "PERCENT") || (IsAny(tokens, last + 1, "WITH") && IsAny(tokens, last + 2, "TIES")))
            {
                var kind = IsAny(tokens, last + 1, "PERCENT") ? "PERCENT" : "WITH TIES";
                Keep($"{original} {kind} has no SAP ASE form, so it is kept as written. SAP ASE's TOP takes a number of rows only.");
                return last;
            }

            if (IsWholeNumber(count))
            {
                if (!bracketed) return last;

                edits.Add(new Edit(tokens[at].Start, tokens[last].End, $"TOP {count}"));
                Change($"{original} → TOP {count}");
                return last;
            }

            // A variable: ROWS LIMIT takes one, TOP doesn't.
            if (bracketed && last == at + 3 && tokens[at + 2].Kind == SqlTokenKind.Parameter)
            {
                var limit = PagingParameter(count);
                var following = last + 1 < tokens.Count ? tokens[last + 1].Start : tokens[last].End;
                edits.Add(new Edit(tokens[at].Start, following, string.Empty));
                scope.Limit = $"ROWS LIMIT {limit}";
                Change($"{original} → {scope.Limit}");
                Keep(RowsLimitNote);
                return last;
            }

            Keep($"{original} is kept as written: {SapAseCounts}");
            return last;
        }

        // To SAP ASE: TOP n for a number of rows alone, otherwise ROWS LIMIT n OFFSET m. Returns where to go on.
        private int PagingToSapAse(string sql, List<SqlToken> tokens, int i, PagingTail tail, string original, Scope scope, List<Edit> edits)
        {
            if (tail.WithTies || tail.Percent)
            {
                return KeepPaging(sql, tokens, i, $"SAP ASE has no {(tail.Percent ? "PERCENT" : "WITH TIES")} in its paging: its TOP takes a number of rows only.");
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

            // A number of rows alone is TOP, which every version runs.
            if (offset is null && IsWholeNumber(limit) && scope.AfterSelect is { } select)
            {
                edits.Add(new Edit(before, tokens[last].End, string.Empty));
                edits.Add(new Edit(select, select, $" TOP {limit}"));
                Change($"{original} → TOP {limit}");
                return last + 1;
            }

            var text = $"ROWS LIMIT {limit ?? SapAseAllRows}" + (offset is null ? string.Empty : $" OFFSET {offset}");
            ReplacePaging(tokens, i, last, original, text, edits);
            Keep(RowsLimitNote);
            return last + 1;
        }

        private static bool IsWholeNumber(string? value) =>
            long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out _);

        // ---- To SAP ASE: words ----

        // A word SAP ASE writes another way, or has no form for, kept as written with why. False for any other.
        private bool ToSapAseWord(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            var previous = i > 0 ? tokens[i - 1] : (SqlToken?)null;
            var next = i + 1 < tokens.Count ? tokens[i + 1] : (SqlToken?)null;
            if (IsDotted(tokens, i)) return false;
            if (IsAny(tokens, i, "CURRENT_TIMESTAMP", "LOCALTIMESTAMP", "SYSDATE", "SYSTIMESTAMP") && !(next is { } open && open.IsSymbol("(")))
            {
                return ReplaceWord(t, SapAseNow, edits);
            }

            var word = t.Value.ToUpperInvariant();
            var why = word switch
            {
                "WITH" when StartsStatement(tokens, i) && next is { Kind: SqlTokenKind.Word or SqlTokenKind.QuotedName } =>
                    "WITH … AS (…), a common table expression, has no SAP ASE form, so it is kept as written. SAP ASE would use a derived table or a #temp table.",
                "FULL" when IsAny(tokens, i + 1, "JOIN", "OUTER") =>
                    "FULL JOIN has no SAP ASE form, so it is kept as written. SAP ASE would join a LEFT JOIN and a RIGHT JOIN with UNION.",
                "CROSS" when IsAny(tokens, i + 1, "JOIN") =>
                    "CROSS JOIN has no SAP ASE form, so it is kept as written. SAP ASE would list the tables with commas.",
                "APPLY" when previous is { } kind && (kind.Is("CROSS") || kind.Is("OUTER")) =>
                    $"{kind.Value.ToUpperInvariant()} APPLY has no SAP ASE form, so it is kept as written. SAP ASE would use a join or a derived table.",
                "INTERSECT" or "EXCEPT" or "MINUS" when !(previous is { } star && star.IsSymbol("*")) =>
                    $"{word} has no SAP ASE form, so it is kept as written. SAP ASE would use {(word == "INTERSECT" ? "EXISTS" : "NOT EXISTS")}.",
                "OVER" =>
                    "A window function (OVER) has no SAP ASE form, so it is kept as written. SAP ASE would use a GROUP BY, a subquery or a #temp table.",
                "RETURNING" => "RETURNING has no SAP ASE form, so it is kept as written. SAP ASE would query the rows after the statement.",
                "CONFLICT" when previous is { } on && on.Is("ON") =>
                    "ON CONFLICT has no SAP ASE form, so it is kept as written. SAP ASE would use MERGE (15.7 and later), or IF EXISTS.",
                _ => null,
            };
            if (why is null) return false;

            Keep(why);
            return true;
        }

        // The first word of a statement: at the start, or after a ; or a bracket.
        private static bool StartsStatement(List<SqlToken> tokens, int i) =>
            i == 0 || tokens[i - 1].IsSymbol(";") || tokens[i - 1].IsSymbol("(");

        // ---- To SAP ASE: functions ----

        // To SAP ASE: its current time, ISNULL, CASE for IIF, or what it has no form for. Returns where to go on, or -1
        // for a function SQL Server's rules handle.
        private int ToSapAseFunction(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            if (ToSapAseWord(tokens, i, edits)) return i + 1;

            var close = SqlQueryModel.Close(tokens, i + 1);
            if (!tokens[close].IsSymbol(")")) return -1;

            var arguments = Arguments(tokens, i, close).Count;
            var name = tokens[i].Value.ToUpperInvariant();
            var call = SqlText.Between(sql, tokens, i, close);
            switch (name)
            {
                case "WITH":
                    Keep($"{call} is a SQL Server table hint, which SAP ASE has no form for, so it is kept as written. SAP ASE has HOLDLOCK, NOHOLDLOCK, READPAST and (INDEX …) after the table.");
                    return close + 1;
                case "VALUES" when close + 1 < tokens.Count && tokens[close + 1].IsSymbol(","):
                    Keep("INSERT … VALUES with more than one row has no SAP ASE form, so it is kept as written. SAP ASE would insert each row on its own, or use INSERT … SELECT … UNION ALL SELECT ….");
                    return i + 1;
                case "NOW" or "CURRENT_TIMESTAMP" or "LOCALTIMESTAMP" or "SYSDATETIME" or "SYSDATE" or "SYSTIMESTAMP" when arguments == 0:
                    edits.Add(new Edit(tokens[i].Start, tokens[close].End, SapAseNow));
                    Change($"{name}() → {SapAseNow}");
                    return close + 1;
                case "NOW" or "CURRENT_TIMESTAMP" or "LOCALTIMESTAMP" or "SYSDATETIME" or "SYSTIMESTAMP":
                    return KeepCall(sql, tokens, i);
                case "NVL" or "IFNULL" when arguments == 2:
                    return RenameCall(tokens, i, "ISNULL", edits);
                case "IIF" or "IFF" when arguments == 3:
                case "IF" when arguments == 3 && (FromMySql || FromBigQuery):
                    return CaseWhen(sql, tokens, i, close, edits);
                case "LISTAGG" or "STRING_AGG" or "GROUP_CONCAT" or "ARRAY_AGG":
                    Keep($"{call} has no SAP ASE form, so it is kept as written. SAP ASE has no aggregate that joins a group's values into one string.");
                    return i + 1;
                default:
                    if (!NotInSapAse.TryGetValue(name, out var instead)) return -1;
                    Keep($"{call} has no SAP ASE form, so it is kept as written: it's SQL Server's.{instead}");
                    return i + 1;
            }
        }

        // ---- From SAP ASE ----

        // A word only SAP ASE has, kept as written with why. False for any other.
        private bool FromSapAseWord(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            if (IsDotted(tokens, i) && !t.Value.StartsWith('#')) return false;

            var word = t.Value.ToUpperInvariant();
            var why = word switch
            {
                "COMPUTE" =>
                    $"COMPUTE … is SAP ASE's summary rows, which {Name(to)} has no form for, so it is kept as written. {Name(to)} would get the totals with a GROUP BY query of their own.",
                "AT" when IsAny(tokens, i + 1, "ISOLATION") =>
                    $"AT ISOLATION has no {Name(to)} form, so it is kept as written. {Name(to)} would set the isolation level before the query.",
                "BROWSE" when IsAny(tokens, i - 1, "FOR") && !ToSqlServer => $"FOR BROWSE has no {Name(to)} form, so it is kept as written.",
                "PLAN" when i + 1 < tokens.Count && tokens[i + 1].Kind == SqlTokenKind.String =>
                    $"PLAN '…' is SAP ASE's abstract plan, which {Name(to)} has no form for, so it is kept as written.",
                _ when word.StartsWith('#') && !ToSqlServer =>
                    $"{t.Value} is a SAP ASE temporary table, which {Name(to)} names another way, so it is kept as written. {Name(to)} would make it a temporary table, whose name has no #.",
                _ => null,
            };
            if (why is null) return false;

            Keep(why);
            return true;
        }

        // A function only SAP ASE has. Returns where to go on, or -1 for a function the others handle.
        private int FromSapAseFunction(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            if (FromSapAseWord(tokens, i, edits)) return i + 1;

            var close = SqlQueryModel.Close(tokens, i + 1);
            if (!tokens[close].IsSymbol(")")) return -1;

            return OnlyInSapAse.Contains(tokens[i].Value) ? KeepCall(sql, tokens, i) : -1;
        }

        // SAP ASE's old outer joins, *= and =* in WHERE, which no other dialect has. They're kept as written: as a
        // LEFT or RIGHT JOIN the inner table's other conditions in WHERE would filter the joined rows, not the join.
        private void OldOuterJoin(List<SqlToken> tokens, int i)
        {
            if (i + 1 >= tokens.Count || tokens[i + 1].Start != tokens[i].End) return;

            var (t, next) = (tokens[i], tokens[i + 1]);
            var left = t.IsSymbol("*") && next.IsSymbol("=");
            if (!left && !(t.IsSymbol("=") && next.IsSymbol("*"))) return;

            var join = left ? "LEFT" : "RIGHT";

            var op = t.Value + next.Value;
            var runs = ToSqlServer ? "no longer runs" : "has no form for";
            Keep($"{op} is SAP ASE's old outer join, which {Name(to)} {runs}, so it is kept as written. {Name(to)} would use {join} JOIN … ON … in the FROM clause.");
        }
    }
}
