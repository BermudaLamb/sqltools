namespace SqlTools.Breakdowns.LinqToSql;

// A recursive CTE (#227). SQL Server and Oracle have no RECURSIVE, and Oracle needs the CTE's column list.
// PostgreSQL, MySQL, MariaDB and SQLite need RECURSIVE. Snowflake reads it with or without, so it is left as it is.
// Redshift needs RECURSIVE and, as Oracle does, the column list (#182). SQL Anywhere needs RECURSIVE (#184).
public static partial class SqlDialectConverter
{
    private sealed partial class Run
    {
        // The words that end a FROM's tables, so a name after one isn't a table.
        private static readonly HashSet<string> EndsCteFrom = new(StringComparer.OrdinalIgnoreCase)
        {
            "SELECT", "WHERE", "ON", "USING", "GROUP", "HAVING", "ORDER", "WINDOW", "QUALIFY", "LIMIT",
            "UNION", "INTERSECT", "EXCEPT", "MINUS",
        };

        // The words that start the query after a WITH list.
        private static readonly HashSet<string> QueryStarts = new(StringComparer.OrdinalIgnoreCase)
        {
            "SELECT", "INSERT", "UPDATE", "DELETE", "MERGE",
        };

        // Words that are values, not column names.
        private static readonly HashSet<string> ValueWords = new(StringComparer.OrdinalIgnoreCase) { "NULL", "TRUE", "FALSE" };

        private bool DropsRecursive => to is SqlDialect.SqlServer or SqlDialect.Oracle;

        private bool NeedsRecursive => to is SqlDialect.PostgreSql or SqlDialect.MySql or SqlDialect.MariaDb or SqlDialect.Sqlite or SqlDialect.Redshift or SqlDialect.SqlAnywhere;

        /// <summary>A CTE in a WITH list: where its name is, whether it has a column list, and where its query's brackets are.</summary>
        private readonly record struct Cte(int At, bool HasColumns, int OpenAt, int CloseAt);

        // Each WITH list: RECURSIVE dropped or added, and Oracle's column list (#227).
        private void RecursiveCtes(string sql, List<SqlToken> tokens, List<Edit> edits)
        {
            if (!DropsRecursive && !NeedsRecursive) return;
            for (var i = 0; i < tokens.Count; i++)
            {
                if (tokens[i].Is("WITH")) WithList(sql, tokens, i, edits);
            }
        }

        private void WithList(string sql, List<SqlToken> tokens, int with, List<Edit> edits)
        {
            var keyword = IsRecursiveWord(tokens, with + 1) ? with + 1 : -1;
            var ctes = ReadCtes(tokens, keyword < 0 ? with + 1 : keyword + 1);
            if (ctes.Count == 0) return;

            var recursive = ctes.Where(cte => ReadsItself(tokens, cte)).ToList();
            if (keyword >= 0 && DropsRecursive)
            {
                DropRecursive(sql, tokens[keyword], edits);
            }
            else if (keyword < 0 && NeedsRecursive && recursive.Count > 0)
            {
                edits.Add(new Edit(tokens[with].End, tokens[with].End, " RECURSIVE"));
                Change("WITH → WITH RECURSIVE");
            }

            if (!ToOracle && !ToRedshift) return;
            foreach (var cte in recursive.Where(cte => !cte.HasColumns))
            {
                RecursiveColumns(sql, tokens, cte, edits);
            }
        }

        // RECURSIVE after WITH, but not a CTE named recursive, as in WITH recursive AS (…).
        private static bool IsRecursiveWord(List<SqlToken> tokens, int i) =>
            i + 1 < tokens.Count && tokens[i].Is("RECURSIVE") && IsName(tokens[i + 1]) && !tokens[i + 1].Is("AS");

        // The CTEs from tokens[i]: name [(columns)] AS [NOT] [MATERIALIZED] (query), and a comma before the next.
        // None when it isn't a WITH list, as in WITH (NOLOCK) or WITH TIES.
        private static List<Cte> ReadCtes(List<SqlToken> tokens, int i)
        {
            var ctes = new List<Cte>();
            while (i < tokens.Count && IsName(tokens[i]))
            {
                var name = i++;
                var hasColumns = i < tokens.Count && tokens[i].IsSymbol("(");
                if (hasColumns) i = SqlQueryModel.Close(tokens, i) + 1;
                if (i >= tokens.Count || !tokens[i].Is("AS")) break;

                i++;
                while (i < tokens.Count && (tokens[i].Is("NOT") || tokens[i].Is("MATERIALIZED"))) i++;
                if (i >= tokens.Count || !tokens[i].IsSymbol("(")) break;

                var close = SqlQueryModel.Close(tokens, i);
                ctes.Add(new Cte(name, hasColumns, i, close));
                i = NextCte(tokens, close + 1);
            }

            return ctes;
        }

        // Where the next CTE's name is, past a comma and any SEARCH or CYCLE; past the end when the list ends.
        private static int NextCte(List<SqlToken> tokens, int i)
        {
            if (i < tokens.Count && tokens[i].IsSymbol(",")) return i + 1;
            if (i >= tokens.Count || !(tokens[i].Is("SEARCH") || tokens[i].Is("CYCLE"))) return tokens.Count;

            var depth = 0;
            for (; i < tokens.Count; i++)
            {
                var t = tokens[i];
                if (t.IsSymbol("(")) depth++;
                else if (t.IsSymbol(")") && --depth < 0) break;
                else if (depth == 0 && t.IsSymbol(",")) return i + 1;
                else if (depth == 0 && t.Kind == SqlTokenKind.Word && QueryStarts.Contains(t.Value)) break;
            }

            return tokens.Count;
        }

        // A CTE whose query reads its own name as a table.
        private static bool ReadsItself(List<SqlToken> tokens, Cte cte)
        {
            var name = tokens[cte.At].Value;
            var inFrom = false;
            var afterTableMark = false;
            for (var i = cte.OpenAt + 1; i < cte.CloseAt; i++)
            {
                var t = tokens[i];
                if (t.Is("FROM") || t.Is("JOIN"))
                {
                    inFrom = afterTableMark = true;
                }
                else if (t.Kind == SqlTokenKind.Word && EndsCteFrom.Contains(t.Value))
                {
                    inFrom = afterTableMark = false;
                }
                else if (t.IsSymbol(",") || t.IsSymbol("("))
                {
                    afterTableMark = inFrom;
                }
                else if (afterTableMark && IsName(t) && string.Equals(t.Value, name, StringComparison.OrdinalIgnoreCase)
                    && !tokens[i + 1].IsSymbol("."))
                {
                    return true;
                }
                else
                {
                    afterTableMark = false;
                }
            }

            return false;
        }

        // RECURSIVE and the space on one side of it, so a comment before it stays.
        private void DropRecursive(string sql, SqlToken word, List<Edit> edits)
        {
            var start = word.Start;
            var end = word.End;
            while (start > 0 && sql[start - 1] is ' ' or '\t') start--;
            if (start == word.Start)
            {
                while (end < sql.Length && sql[end] is ' ' or '\t') end++;
            }

            edits.Add(new Edit(start, end, string.Empty));
            Change("WITH RECURSIVE → WITH");
        }

        // Oracle's and Redshift's column list on a recursive CTE, from the names of its first SELECT's columns.
        private void RecursiveColumns(string sql, List<SqlToken> tokens, Cte cte, List<Edit> edits)
        {
            var name = tokens[cte.At];
            var written = sql[name.Start..name.End];
            if (AnchorColumns(tokens, cte) is not { } columns)
            {
                Keep($"{written} AS (…) is kept as written, but {Name(to)} needs the column list on a recursive CTE, as in {written} (col1, col2) AS (…). Not every column of its first SELECT has a plain name.");
                return;
            }

            var list = string.Join(", ", columns);
            edits.Add(new Edit(name.End, name.End, $" ({list})"));
            Change($"{written} AS (…) → {written} ({list}) AS (…): {Name(to)} needs the column list on a recursive CTE");
        }

        // The names of the columns of a CTE's first SELECT, or null when one has no plain name or alias.
        private static List<string>? AnchorColumns(List<SqlToken> tokens, Cte cte)
        {
            var select = cte.OpenAt + 1;
            if (select >= cte.CloseAt || !tokens[select].Is("SELECT")) return null;

            var first = select + 1;
            if (first < cte.CloseAt && (tokens[first].Is("DISTINCT") || tokens[first].Is("ALL"))) first++;
            var last = ListEnd(tokens, first, cte.CloseAt) - 1;
            if (last < first) return null;

            var names = new List<string>();
            foreach (var (start, end) in SqlText.Split(tokens, first, last, t => t.IsSymbol(",")))
            {
                if (ColumnName(tokens, start, end) is not { } column) return null;
                names.Add(column);
            }

            return names;
        }

        // Where a SELECT's column list ends: FROM, INTO, a word such as UNION, or the CTE's closing bracket.
        private static int ListEnd(List<SqlToken> tokens, int first, int close)
        {
            var depth = 0;
            for (var i = first; i < close; i++)
            {
                var t = tokens[i];
                if (t.IsSymbol("(")) depth++;
                else if (t.IsSymbol(")")) depth--;
                else if (depth == 0 && (t.Is("FROM") || t.Is("INTO") || (t.Kind == SqlTokenKind.Word && SelectListEnds.Contains(t.Value)))) return i;
            }

            return close;
        }

        // A column's plain name or alias: x AS n, n, or t.n. Null for any other.
        private static string? ColumnName(List<SqlToken> tokens, int first, int last)
        {
            if (first > last || !IsName(tokens[last]) || ValueWords.Contains(tokens[last].Value)) return null;
            if (last > first && tokens[last - 1].Is("AS")) return Written(tokens[last]);

            for (var i = first; i < last; i += 2)
            {
                if (!IsName(tokens[i]) || !tokens[i + 1].IsSymbol(".")) return null;
            }

            return (last - first) % 2 == 0 ? Written(tokens[last]) : null;
        }

        // A name as Oracle writes it: a quoted one in double quotes.
        private static string Written(SqlToken name) =>
            name.Kind == SqlTokenKind.QuotedName ? $"\"{name.Value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : name.Value;
    }
}
