using System.Globalization;
using System.Text;
using MySqlStatementParser = SqlTools.Statements.MySql.StatementParser;
using SqlAnywhereSyntax = SqlTools.Breakdowns.SqlAnywhere.SqlAnywhereSyntax;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>The SQL dialects <see cref="SqlDialectConverter"/> converts between.</summary>
public enum SqlDialect
{
    /// <summary>Microsoft SQL Server (T-SQL).</summary>
    SqlServer,

    /// <summary>PostgreSQL.</summary>
    PostgreSql,

    /// <summary>Snowflake.</summary>
    Snowflake,

    /// <summary>Oracle (12c and later) (#170).</summary>
    Oracle,

    /// <summary>MySQL (8.0 and later) (#178).</summary>
    MySql,

    /// <summary>SQLite (3.3.5 and later) (#180).</summary>
    Sqlite,

    /// <summary>MariaDB (10.6 and later) (#179).</summary>
    MariaDb,

    /// <summary>BigQuery's GoogleSQL (#181).</summary>
    BigQuery,

    /// <summary>Amazon Redshift, built on PostgreSQL 8 (#182).</summary>
    Redshift,

    /// <summary>SAP ASE (Adaptive Server Enterprise, formerly Sybase ASE) 15.5 and later, whose Transact-SQL SQL Server's grew from (#183).</summary>
    SapAse,

    /// <summary>
    /// SAP SQL Anywhere (formerly Sybase SQL Anywhere) 12, 16 and 17 (#184), in Watcom SQL unless a
    /// <see cref="SqlAnywhereSyntax"/> says Transact-SQL.
    /// </summary>
    SqlAnywhere,
}

/// <summary>SQL converted to another dialect, with what was changed and what was kept as written.</summary>
/// <param name="Sql">The converted SQL. Comments and layout are kept.</param>
/// <param name="Converted">What changed, such as <c>TOP (10) → LIMIT 10</c>, once each.</param>
/// <param name="KeptAsWritten">What has no direct form in the target dialect, so was left as it was, and why.</param>
public sealed record SqlConversion(string Sql, IReadOnlyList<string> Converted, IReadOnlyList<string> KeptAsWritten);

/// <summary>
/// Converts a query from one SQL dialect to another (#77): paging (TOP and OFFSET … FETCH ↔ LIMIT …
/// OFFSET), quoted names, parameters, the default schema and common functions, with Oracle's DUAL and
/// SYSDATE (#170), MySQL's strings, CONCAT and ? (#178), SQLite's parameters, UTC times and CASE (#180),
/// MariaDB's sequences and OFFSET … FETCH (#179), BigQuery's strings, backtick names, @name and ? (#181),
/// Redshift's strings, TOP and the functions it shares with SQL Server (#182), and SAP ASE's TOP n and ROWS LIMIT
/// paging and what it doesn't have of SQL Server's (#183), and SQL Anywhere's TOP n START AT m, FIRST, :name and ?
/// parameters and special values, in Watcom SQL or Transact-SQL (#184).
/// It rewrites only the tokens that differ, so comments and layout are kept. Anything with no direct form in the
/// target dialect is kept as written and listed in <see cref="SqlConversion.KeptAsWritten"/>.
/// </summary>
public static partial class SqlDialectConverter
{
    /// <summary>Converts <paramref name="sql"/> from one dialect to another.</summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="from">The dialect it is written in.</param>
    /// <param name="to">The dialect to write it in.</param>
    /// <returns>The converted SQL, with what changed and what didn't.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dialect isn't one of <see cref="SqlDialect"/>'s.</exception>
    public static SqlConversion Convert(string sql, SqlDialect from, SqlDialect to) =>
        Convert(sql, from, to, SqlAnywhereSyntax.Watcom);

    /// <summary>
    /// Converts <paramref name="sql"/> from one dialect to another, writing SQL Anywhere's in
    /// <paramref name="sqlAnywhereSyntax"/> (#184): Watcom SQL, with <c>:name</c> and <c>?</c> parameters and
    /// <c>"names"</c>, or Transact-SQL, with SQL Server's <c>@name</c> and <c>[names]</c>. From SQL Anywhere, both are
    /// read whichever is given.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="from">The dialect it is written in.</param>
    /// <param name="to">The dialect to write it in.</param>
    /// <param name="sqlAnywhereSyntax">How SQL Anywhere's is written, when <paramref name="to"/> is SQL Anywhere.</param>
    /// <returns>The converted SQL, with what changed and what didn't.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dialect isn't one of <see cref="SqlDialect"/>'s, or the syntax isn't one of <see cref="SqlAnywhereSyntax"/>'s.</exception>
    public static SqlConversion Convert(string sql, SqlDialect from, SqlDialect to, SqlAnywhereSyntax sqlAnywhereSyntax)
    {
        ArgumentNullException.ThrowIfNull(sql);
        if (!Enum.IsDefined(sqlAnywhereSyntax))
        {
            throw new ArgumentOutOfRangeException(nameof(sqlAnywhereSyntax), sqlAnywhereSyntax, $"{(int)sqlAnywhereSyntax} isn't a SQL Anywhere syntax.");
        }

        // #239: the rules choose by dialect and fall back to one of them, so a value that isn't a dialect would be
        // converted as though it were Snowflake, or PostgreSQL, with no error.
        Known(from, nameof(from));
        Known(to, nameof(to));
        if (from == to)
        {
            return new SqlConversion(sql, [], []);
        }

        var run = new Run(from, to, sqlAnywhereSyntax);
        var text = run.Apply(sql);
        return new SqlConversion(text, run.Converted, run.Kept);
    }

    private static void Known(SqlDialect dialect, string parameter)
    {
        if (!Enum.IsDefined(dialect))
        {
            throw new ArgumentOutOfRangeException(parameter, dialect, $"{(int)dialect} isn't a dialect the converter knows.");
        }
    }

    private static string Name(SqlDialect dialect) => dialect switch
    {
        SqlDialect.SqlServer => "SQL Server",
        SqlDialect.PostgreSql => "PostgreSQL",
        SqlDialect.Snowflake => "Snowflake",
        SqlDialect.Oracle => "Oracle",
        SqlDialect.MySql => "MySQL",
        SqlDialect.Sqlite => "SQLite",
        SqlDialect.MariaDb => "MariaDB",
        SqlDialect.BigQuery => "BigQuery",
        SqlDialect.Redshift => "Redshift",
        SqlDialect.SapAse => "SAP ASE",
        SqlDialect.SqlAnywhere => "SQL Anywhere",
        // #239: Convert has already refused a dialect that isn't one of these.
        _ => throw new ArgumentOutOfRangeException(nameof(dialect), dialect, null),
    };

    /// <summary>One conversion: its dialects and the notes it gathers, shared by nested rewrites.</summary>
    private sealed partial class Run(SqlDialect from, SqlDialect to, SqlAnywhereSyntax sqlAnywhere)
    {
        private static readonly HashSet<string> DateParts = new(StringComparer.OrdinalIgnoreCase)
        {
            "year", "quarter", "month", "week", "day", "hour", "minute", "second",
        };

        // The words that end a SELECT's column list, where an Oracle SELECT without FROM gets FROM DUAL.
        private static readonly HashSet<string> SelectListEnds = new(StringComparer.OrdinalIgnoreCase)
        {
            "WHERE", "GROUP", "HAVING", "ORDER", "UNION", "INTERSECT", "EXCEPT", "MINUS", "OFFSET", "FETCH", "LIMIT",
        };

        public List<string> Converted { get; } = [];

        public List<string> Kept { get; } = [];

        // SQL Server, or SAP ASE, which has its rules, with its own first where it differs (#183).
        private bool ToSqlServer => Target == SqlDialect.SqlServer;

        private bool ToOracle => to == SqlDialect.Oracle;

        // MySQL or MariaDB, which share MySQL's rules (#179).
        private bool ToMySql => to is SqlDialect.MySql or SqlDialect.MariaDb;

        private bool FromMySql => from is SqlDialect.MySql or SqlDialect.MariaDb;

        private bool ToMariaDb => to == SqlDialect.MariaDb;

        private bool FromMariaDb => from == SqlDialect.MariaDb;

        // The dialects whose rules are used: MySQL's for MariaDB, PostgreSQL's for Redshift (#182) and SQL Server's for
        // SAP ASE (#183), whose own rules come first where it differs.
        private SqlDialect Target => to switch
        {
            SqlDialect.MariaDb => SqlDialect.MySql,
            SqlDialect.Redshift => SqlDialect.PostgreSql,
            SqlDialect.SapAse => SqlDialect.SqlServer,
            SqlDialect.SqlAnywhere => SqlDialect.SqlServer,
            _ => to,
        };

        private SqlDialect Source => from switch
        {
            SqlDialect.MariaDb => SqlDialect.MySql,
            SqlDialect.Redshift => SqlDialect.PostgreSql,
            SqlDialect.SapAse => SqlDialect.SqlServer,
            SqlDialect.SqlAnywhere => SqlDialect.SqlServer,
            _ => from,
        };

        private bool ToSqlite => to == SqlDialect.Sqlite;

        private bool FromSqlite => from == SqlDialect.Sqlite;

        private void Change(string note)
        {
            if (!Converted.Contains(note, StringComparer.Ordinal)) Converted.Add(note);
        }

        private void Keep(string note)
        {
            if (!Kept.Contains(note, StringComparer.Ordinal)) Kept.Add(note);
        }

        /// <summary>A SELECT's scope: where TOP goes, whether it has ORDER BY, and the LIMIT a TOP becomes.</summary>
        private sealed class Scope
        {
            public int? AfterSelect { get; set; }
            public bool OrderBy { get; set; }
            public string? Limit { get; set; }
            public int LastEnd { get; set; } = -1;

            // An Oracle SELECT that has had no FROM yet: it gets FROM DUAL where its column list ends (#170).
            public bool NeedsFrom { get; set; }

            // A LIMIT that SQLite reads as it is, so the OFFSET after it is one too (#180).
            public bool HasLimit { get; set; }
        }

        // IsSuffix: the text belongs to the value before it, so it comes before any other added at the same place.
        private readonly record struct Edit(int Start, int End, string Text, bool IsSuffix = false);

        // Snowflake has ?, as MySQL, SQLite and BigQuery do (#181).
        private bool ToSnowflakePlaceholders =>
            to == SqlDialect.Snowflake && from is SqlDialect.MySql or SqlDialect.MariaDb or SqlDialect.Sqlite or SqlDialect.BigQuery;

        /// <summary>
        /// The whole conversion: MySQL's, SQLite's and BigQuery's own text is read first and written last (#178, #180,
        /// #181). Between MySQL and MariaDB only what differs is rewritten (#179).
        /// </summary>
        public string Apply(string sql)
        {
            if (FromMySql && ToMySql) return BetweenMySqlAndMariaDb(sql);

            var text = from switch
            {
                SqlDialect.MySql or SqlDialect.MariaDb => ReadMySql(sql),
                SqlDialect.Sqlite => ReadSqlite(sql),
                SqlDialect.BigQuery => ReadBigQuery(sql),
                SqlDialect.Redshift => ReadRedshift(sql),
                SqlDialect.SapAse => ReadSapAse(sql),
                SqlDialect.SqlAnywhere => ReadSqlAnywhere(sql),
                _ => sql,
            };
            text = Rewrite(ToMySql || ToSqlite ? JoinText(text) : text);
            if (FromSapAse) RowsLimitNotes();
            if (FromSqlAnywhere) SqlAnywhereNotes();
            return ToMySql || ToBigQuery || ToSnowflakePlaceholders || ToWatcom ? Placeholders(text) : text;
        }

        private string Rewrite(string sql)
        {
            var tokens = SqlText.Tokens(sql);
            var edits = new List<Edit>();
            var scopes = new Stack<Scope>();
            scopes.Push(new Scope());
            var multiline = sql.Contains('\n', StringComparison.Ordinal);
            RecursiveCtes(sql, tokens, edits);

            for (var i = 0; i < tokens.Count; i++)
            {
                var t = tokens[i];
                if (t.IsSymbol("("))
                {
                    scopes.Peek().LastEnd = t.End;
                    scopes.Push(new Scope());
                    continue;
                }

                if (t.IsSymbol(")"))
                {
                    if (scopes.Count > 1) CloseScope(scopes.Pop(), edits, " ");
                    scopes.Peek().LastEnd = t.End;
                    continue;
                }

                var scope = scopes.Peek();
                scope.LastEnd = t.End;
                if (t.Kind == SqlTokenKind.Word)
                {
                    i = RewriteWord(sql, tokens, i, scope, edits);

                    // Past all it read, such as a call's closing bracket, so FROM DUAL or a LIMIT goes after it.
                    scope.LastEnd = tokens[i].End;
                }
                else
                {
                    RewriteOther(sql, tokens, i, scope, edits);
                }
            }

            CloseScope(scopes.Peek(), edits, multiline ? "\n" : " ");
            return Apply(sql, edits);
        }

        // A quoted name, parameter or symbol at tokens[i].
        private void RewriteOther(string sql, List<SqlToken> tokens, int i, Scope scope, List<Edit> edits)
        {
            var t = tokens[i];
            var next = i + 1 < tokens.Count ? tokens[i + 1] : (SqlToken?)null;
            var previous = i > 0 ? tokens[i - 1] : (SqlToken?)null;
            switch (t.Kind)
            {
                case SqlTokenKind.QuotedName:
                    Quote(sql, t, edits);
                    break;
                case SqlTokenKind.String:
                    Text(sql, t, previous, next, edits);
                    break;
                case SqlTokenKind.Parameter:
                    // @@ROWCOUNT is a system function, not a parameter.
                    if (previous is not { } at || !at.IsSymbol("@") || at.End != t.Start) Parameter(t, edits);
                    break;
                case SqlTokenKind.Symbol:
                    // A ; ends the statement, and so an Oracle SELECT's column list.
                    DualBefore(t.IsSymbol(";"), scope, previous, edits);
                    if ((ToSqlite || FromMySql) && t.IsSymbol("<=")) NullSafeSymbol(sql, t, next, edits);
                    if (t.IsSymbol("||") && (ToSqlite || FromSqlite) && !ToMySql) CheckJoinOrder(tokens, i);
                    if (FromSapAse) OldOuterJoin(tokens, i);
                    Symbol(tokens, i, edits);
                    break;
            }
        }

        // A string, as the target writes it.
        private void Text(string sql, SqlToken t, SqlToken? previous, SqlToken? next, List<Edit> edits)
        {
            if (ToBigQuery) TextToBigQuery(sql, t, previous, edits);
            else if (ToSqlite) TextToSqlite(sql, t, previous, next, edits);
            // MySQL's, BigQuery's and Redshift's text to Snowflake or Redshift keeps its escapes as it's read (#178, #181,
            // #182); any other's has its backslashes doubled there.
            else if (ToMySql || (ReadsBackslashEscapes && !FromMySql && !FromBigQuery && !FromRedshift)) Backslashes(sql, t, previous, edits);
        }

        // A word at tokens[i]: SELECT and its TOP, ORDER BY, paging, a function call, or a word to rename.
        // Returns the index of the last token it read.
        private int RewriteWord(string sql, List<SqlToken> tokens, int i, Scope scope, List<Edit> edits)
        {
            var t = tokens[i];
            var next = i + 1 < tokens.Count ? tokens[i + 1] : (SqlToken?)null;
            var previous = i > 0 ? tokens[i - 1] : (SqlToken?)null;
            DualBefore(SelectListEnds.Contains(t.Value), scope, previous, edits);
            if (t.Is("SELECT"))
            {
                return SelectStart(sql, tokens, i, scope, edits);
            }

            if (t.Is("FROM"))
            {
                return From(tokens, i, scope, edits);
            }

            if (t.Is("ORDER") && next is { } by && by.Is("BY"))
            {
                scope.OrderBy = true;
                return i;
            }

            if (t.Is("OFFSET") || t.Is("LIMIT") || t.Is("FETCH"))
            {
                return Paging(sql, tokens, i, scope, edits) - 1;
            }

            if (t.Is("IS") && (ToSqlite || FromSqlite))
            {
                return NullSafe(tokens, i, edits);
            }

            if (next is { } open && open.IsSymbol("(") && !(previous is { } dot && dot.IsSymbol(".")))
            {
                var skipTo = Function(sql, tokens, i, edits);
                return skipTo > i ? skipTo - 1 : i;
            }

            Word(tokens, i, edits);
            return i;
        }

        // SELECT [DISTINCT|ALL]: where a TOP goes, and a TOP to rewrite as LIMIT. Returns the index of the last token it read.
        private int SelectStart(string sql, List<SqlToken> tokens, int i, Scope scope, List<Edit> edits)
        {
            var after = i + 1;
            if (after < tokens.Count && (tokens[after].Is("DISTINCT") || tokens[after].Is("ALL"))) after++;
            scope.AfterSelect = tokens[after - 1].End;
            scope.NeedsFrom = ToOracle;
            // #183: SAP ASE's TOP takes a number, without brackets.
            if (after < tokens.Count && tokens[after].Is("TOP") && ToSapAse)
            {
                return TopToSapAse(sql, tokens, after, scope, edits);
            }

            // #184: and SQL Anywhere's.
            if (after < tokens.Count && tokens[after].Is("TOP") && ToSqlAnywhere)
            {
                return TopToSqlAnywhere(sql, tokens, after, edits);
            }

            if (after < tokens.Count && tokens[after].Is("TOP") && !ToSqlServer)
            {
                return Top(sql, tokens, after, scope, edits) - 1;
            }

            return i;
        }

        // The edits, applied from the end of the text so earlier positions stay right.
        private static string Apply(string sql, List<Edit> edits)
        {
            var text = new StringBuilder(sql);
            foreach (var edit in edits.OrderByDescending(e => e.Start).ThenByDescending(e => e.End).ThenBy(e => e.IsSuffix))
            {
                text.Remove(edit.Start, edit.End - edit.Start).Insert(edit.Start, edit.Text);
            }

            return text.ToString();
        }

        // The end of a SELECT's scope: its LIMIT, and before it, an Oracle SELECT's FROM DUAL. Edits at
        // one place are applied last first, so the one added second comes first in the text.
        private void CloseScope(Scope scope, List<Edit> edits, string gap)
        {
            if (scope.LastEnd < 0) return;
            if (scope.Limit is not null)
            {
                edits.Add(new Edit(scope.LastEnd, scope.LastEnd, gap + scope.Limit));
            }

            if (scope.NeedsFrom) AddDual(scope, scope.LastEnd, edits);
        }

        // ---- Oracle's DUAL (#170) ----

        // FROM: the SELECT has its table. FROM DUAL is Oracle's (and Snowflake's) for no table, so it is
        // dropped for SQL Server, PostgreSQL and SQLite, whose SELECT needs no FROM. Returns
        // the index of the last token it read.
        private int From(List<SqlToken> tokens, int i, Scope scope, List<Edit> edits)
        {
            scope.NeedsFrom = false;
            var dropsDual = Target is SqlDialect.SqlServer or SqlDialect.PostgreSql or SqlDialect.Sqlite or SqlDialect.BigQuery;
            if (!dropsDual || i + 1 >= tokens.Count || !tokens[i + 1].Is("DUAL"))
            {
                return i;
            }

            edits.Add(new Edit(i > 0 ? tokens[i - 1].End : tokens[i].Start, tokens[i + 1].End, string.Empty));
            Change("FROM DUAL dropped");
            return i + 1;
        }

        // An Oracle SELECT without FROM gets FROM DUAL after the token before where its column list ends:
        // a word such as WHERE or UNION, or a ;.
        private void DualBefore(bool endsList, Scope scope, SqlToken? previous, List<Edit> edits)
        {
            if (endsList && scope.NeedsFrom && previous is { } last)
            {
                AddDual(scope, last.End, edits);
            }
        }

        private void AddDual(Scope scope, int at, List<Edit> edits)
        {
            scope.NeedsFrom = false;
            edits.Add(new Edit(at, at, " FROM DUAL"));
            Change("FROM DUAL added: an Oracle SELECT needs a FROM");
        }

        // ---- Names, parameters and symbols ----

        private void Quote(string sql, SqlToken t, List<Edit> edits)
        {
            var bracket = sql[t.Start] == '[';

            // #182: Redshift's [ ] is a SUPER path's subscript, as in c.orders[0], not a name.
            if (bracket && FromRedshift)
            {
                KeepSubscript(sql, t);
                return;
            }

            // #178: MySQL's backticks are no other dialect's, but SQLite's (#180), which reads every quote, and BigQuery's (#181).
            var backtick = sql[t.Start] == '`' && from is SqlDialect.MySql or SqlDialect.MariaDb or SqlDialect.Sqlite or SqlDialect.BigQuery;

            // #184: Watcom SQL reads "names" and [names] both.
            if (QuoteToSqlAnywhere(t, backtick, edits)) return;

            if (ToMySql || ToBigQuery)
            {
                if (!backtick) MySqlQuote(t, bracket, edits);
                return;
            }

            if (ToSqlServer == bracket && !backtick) return;

            edits.Add(new Edit(t.Start, t.End, ToSqlServer
                ? $"[{t.Value.Replace("]", "]]", StringComparison.Ordinal)}]"
                : $"\"{t.Value.Replace("\"", "\"\"", StringComparison.Ordinal)}\""));
            if (backtick)
            {
                Change(ToSqlServer ? "`names` → [names]" : "`names` → \"names\"");
            }
            else if (ToSqlServer)
            {
                Change("\"names\" → [names]");
            }
            else
            {
                Change("[names] → \"names\"");
            }
        }

        private void Parameter(SqlToken t, List<Edit> edits)
        {
            if (Renamed(t.Value) is not { } written) return;
            edits.Add(new Edit(t.Start, t.End, written));
            Change($"{t.Value} → {written}");
        }

        // A parameter as the target writes it, or null for one to leave as it is.
        private string? Renamed(string parameter)
        {
            var sigil = parameter[0];
            var name = parameter[1..];
            if (ToSqlite) return ToSqliteParameter(parameter);
            if (ToBigQuery) return BigQueryParameter(parameter);
            if (ToWatcom) return WatcomParameter(parameter);
            if (FromSqlite && sigil == '$' && !IsPositional(parameter)) return ToSqlServer || ToMySql ? $"@{name}" : $":{name}";
            if (ToMySql) return UserVariable(parameter);
            if (ToSqlServer)
            {
                return sigil switch
                {
                    '@' => null,
                    '$' => $"@p{name}",
                    _ => $"@{name}",
                };
            }

            if (sigil == '@') return $":{name}";
            return to switch
            {
                // A $1 that was a ? is left for Placeholders to put back (#181).
                SqlDialect.Snowflake when sigil == '$' && !ToSnowflakePlaceholders => $":p{name}",

                // Oracle binds by position as :1, :2 (#170).
                SqlDialect.Oracle when sigil == '$' => $":{name}",
                _ => null,
            };
        }

        private void Symbol(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            var next = i + 1 < tokens.Count ? tokens[i + 1] : (SqlToken?)null;
            var previous = i > 0 ? tokens[i - 1] : (SqlToken?)null;
            if ((ToMySql && t.Value == "||") || ((ToMySql || ToSqlite) && IsTextPlus(t, previous, next)))
            {
                KeepJoin(t);
            }
            // #183: SAP ASE joins text with || as well as +, and its || can't be taken for adding numbers.
            else if (t.Value == "||" && ToSqlServer && !ToSapAse && !ToSqlAnywhere)
            {
                edits.Add(new Edit(t.Start, t.End, "+"));
                Change("|| → + to join text");
            }
            else if (!ToSqlServer && (IsTextPlus(t, previous, next) || JoinsTextInChain(tokens, i)))
            {
                edits.Add(new Edit(t.Start, t.End, "||"));
                Change("+ → || to join text");
            }
            else if (t.Value == "::" && to is not (SqlDialect.PostgreSql or SqlDialect.Snowflake or SqlDialect.Redshift))
            {
                Keep($"A :: cast has no {Name(to)} form, so it is kept as written. {Name(to)} would use CAST(value AS type).");
            }
        }

        // SQL Server's + beside a string joins text.
        private bool IsTextPlus(SqlToken t, SqlToken? previous, SqlToken? next) =>
            t.IsSymbol("+") && Source == SqlDialect.SqlServer
            && (previous is { Kind: SqlTokenKind.String } || next is { Kind: SqlTokenKind.String });

        // SQL Server's + not beside a string but in a chain that joins text, as the first in a + b + 'x' (#223). MySQL's
        // and SQLite's chains are joined before the rules token by token.
        private bool JoinsTextInChain(List<SqlToken> tokens, int i) =>
            tokens[i].IsSymbol("+") && Source == SqlDialect.SqlServer && !ToMySql && !ToSqlite && InTextChain(tokens, i);

        private void Word(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            if (IsSchema(tokens, i) && Schema(tokens, i, edits))
            {
                return;
            }

            if (WordRules().Any(rule => rule(tokens, i, edits)))
            {
                return;
            }

            if ((t.Is("TRUE") || t.Is("FALSE")) && (ToSqlServer || ToOracle) && !IsDotted(tokens, i))
            {
                TrueFalse(tokens, i, edits);
            }
            else if ((t.Is("SYSDATE") || t.Is("SYSTIMESTAMP")) && !ToOracle)
            {
                SysDate(t, edits);
            }
            else
            {
                KeepWord(t);
            }
        }

        // The rules for a dialect's own words that this conversion has, in the order they're tried. One that takes the
        // word gives true.
        private IEnumerable<Func<List<SqlToken>, int, List<Edit>, bool>> WordRules()
        {
            if (ToSqlite) yield return ToSqliteWord;
            if (FromSqlite) yield return FromSqliteWord;
            if (ToMariaDb) yield return ToMariaDbWord;
            if (FromMariaDb) yield return FromMariaDbWord;
            if (ToBigQuery) yield return ToBigQueryWord;
            if (ToRedshift) yield return ToRedshiftWord;
            if (FromRedshift) yield return FromRedshiftWord;
            if (ToSapAse) yield return ToSapAseWord;
            if (ToSqlAnywhere) yield return ToSqlAnywhereWord;
            if (FromSqlAnywhere) yield return FromSqlAnywhereWord;
            if (FromSapAse) yield return FromSapAseWord;
            if (FromBigQuery) yield return FromBigQueryWord;
        }

        // A name before a dot and one more name, as dbo in dbo.Orders, but not a in a.b.c.
        private static bool IsSchema(List<SqlToken> tokens, int i) =>
            i + 2 < tokens.Count && tokens[i + 1].IsSymbol(".")
            && tokens[i + 2].Kind is SqlTokenKind.Word or SqlTokenKind.QuotedName
            && !(i + 3 < tokens.Count && tokens[i + 3].IsSymbol("."));

        // The default schema: dbo for SQL Server, public for the others, and none for Oracle, whose
        // default is the user's own (#170), MySQL, whose schemas are its databases (#178), or SQLite, which has
        // none (#180). True when it was rewritten.
        private bool Schema(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            var dbo = t.Value.Equals("dbo", StringComparison.OrdinalIgnoreCase);
            var isPublic = t.Value.Equals("public", StringComparison.OrdinalIgnoreCase);
            var first = i == 0 || !tokens[i - 1].IsSymbol(".");
            var none = ToOracle || ToMySql || ToSqlite;
            if (none && first && (dbo || isPublic))
            {
                edits.Add(new Edit(t.Start, tokens[i + 1].End, string.Empty));
                Change(Target switch
                {
                    SqlDialect.MySql => $"{t.Value}. dropped: a {Name(to)} table is in the database you're connected to",
                    SqlDialect.Sqlite => $"{t.Value}. dropped: a SQLite database has no schemas",
                    _ => $"{t.Value}. dropped: Oracle's default schema is the user's own",
                });
                return true;
            }

            // #184: SQL Anywhere's tables belong to users, and a name without one finds the user's own.
            if (ToSqlAnywhere && first && isPublic)
            {
                edits.Add(new Edit(t.Start, tokens[i + 1].End, string.Empty));
                Change($"{t.Value}. dropped: a SQL Anywhere table belongs to a user, and a name without one is the user's own");
                return true;
            }

            if (ToSqlServer && isPublic)
            {
                edits.Add(new Edit(t.Start, t.End, "dbo"));
                Change($"{t.Value} → dbo");
                return true;
            }

            // #181: BigQuery's is a dataset, which ToBigQueryWord keeps.
            if (to is SqlDialect.PostgreSql or SqlDialect.Snowflake or SqlDialect.Redshift && Source == SqlDialect.SqlServer && dbo)
            {
                var schema = to == SqlDialect.Snowflake ? "PUBLIC" : "public";
                edits.Add(new Edit(t.Start, t.End, schema));
                Change($"dbo → {schema}");
                return true;
            }

            return false;
        }

        // TRUE and FALSE, which SQL Server and Oracle don't have, as the 1 and 0 of a bit or number column (#223). x IS
        // TRUE isn't x IS 1, though, so it's kept as written.
        private void TrueFalse(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            if (AfterIs(tokens, i))
            {
                var not = tokens[i - 1].Is("NOT") ? "NOT " : string.Empty;
                Keep($"IS {not}{t.Value.ToUpperInvariant()} has no direct {Name(to)} form, so it is kept as written.");
                return;
            }

            ReplaceBoolean(t, edits);
        }

        // Oracle's SYSDATE and SYSTIMESTAMP, written without brackets, as the target's current time (#170).
        private void SysDate(SqlToken t, List<Edit> edits)
        {
            // #182: Redshift has SYSDATE, and GETDATE() for SYSTIMESTAMP.
            if (ToRedshift && t.Is("SYSDATE")) return;

            var now = ToRedshift ? RedshiftNow : Target switch
            {
                SqlDialect.SqlServer => "GETDATE()",
                SqlDialect.PostgreSql or SqlDialect.MySql => "NOW()",
                _ => "CURRENT_TIMESTAMP()",
            };
            edits.Add(new Edit(t.Start, t.End, now));
            Change($"{t.Value.ToUpperInvariant()} → {now}");
        }

        // A word with no form in the target dialect, kept as written with why.
        private void KeepWord(SqlToken t)
        {
            if ((ToMySql || FromMySql) && KeepMySqlWord(t)) return;

            if (ToSqlServer && (t.Is("ILIKE") || t.Is("INTERVAL") || t.Is("QUALIFY")))
            {
                Keep($"{t.Value.ToUpperInvariant()} has no {Name(to)} form, so it is kept as written.");
            }
            else if (to == SqlDialect.PostgreSql && t.Is("QUALIFY"))
            {
                Keep("QUALIFY has no PostgreSQL form, so it is kept as written. PostgreSQL would filter a subquery instead.");
            }
            else if (ToOracle && (t.Is("ILIKE") || t.Is("QUALIFY")))
            {
                Keep($"{t.Value.ToUpperInvariant()} has no Oracle form, so it is kept as written.");
            }
            else if (!ToOracle && t.Is("ROWNUM"))
            {
                Keep($"ROWNUM has no {Name(to)} form, so it is kept as written.");
            }
        }

        // ---- Functions ----

        private int Function(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            foreach (var rule in FunctionRules())
            {
                var done = rule(sql, tokens, i, edits);
                if (done >= 0) return done;
            }

            return CommonFunction(sql, tokens, i, edits);
        }

        // The rules for functions that this conversion has, in the order they're tried. Each gives where to go on, or
        // -1 for a function it leaves to the next.
        private IEnumerable<Func<string, List<SqlToken>, int, List<Edit>, int>> FunctionRules()
        {
            // #182: Redshift's own current time and the functions it shares with SQL Server come before the others' rules.
            if (ToRedshift) yield return ToRedshiftFunction;
            if (FromRedshift) yield return FromRedshiftFunction;

            // #183: and SAP ASE's, which has SQL Server's rules but for what it doesn't have.
            if (ToSapAse) yield return ToSapAseFunction;
            if (FromSapAse) yield return FromSapAseFunction;

            // #184: and SQL Anywhere's, which reads SQL Server's Transact-SQL but for what it writes its own way.
            if (ToSqlAnywhere) yield return ToSqlAnywhereFunction;
            if (FromSqlAnywhere) yield return FromSqlAnywhereFunction;
            if (ToSqlite) yield return ToSqliteFunction;
            if (FromMariaDb) yield return FromMariaDbFunction;
            if (FromMySql) yield return FromMySqlFunction;
            if (FromSqlite) yield return FromSqliteFunction;
            if (FromBigQuery) yield return FromBigQueryFunction;
            if (ToOracle) yield return OracleFunction;
            if (ToMariaDb) yield return ToMariaDbFunction;
            if (ToMySql) yield return ToMySqlFunction;
            if (ToBigQuery) yield return ToBigQueryFunction;
        }

        // To Oracle (#170): NVL for ISNULL and IFNULL, SYSDATE and SYSTIMESTAMP for the current time, and what
        // has no direct form kept as written. Returns where to go on, or -1 for a function the others handle.
        private int OracleFunction(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            var close = SqlQueryModel.Close(tokens, i + 1);
            var name = t.Value.ToUpperInvariant();
            switch (name)
            {
                case "ISNULL" or "IFNULL":
                    edits.Add(new Edit(t.Start, t.End, "NVL"));
                    Change($"{name}() → NVL()");
                    return i + 1;
                case "GETDATE" or "GETUTCDATE" or "SYSDATETIME":
                    return NoBrackets(tokens, i, close, "SYSDATE", edits);
                case "NOW" or "CURRENT_TIMESTAMP":
                    return NoBrackets(tokens, i, close, "SYSTIMESTAMP", edits);
                case "IIF" or "DATEADD" or "DATEDIFF" or "DATEPART" or "DATENAME" or "EOMONTH" or "CONVERT" or "TRY_CONVERT" or "CHARINDEX":
                    Keep($"{SqlText.Between(sql, tokens, i, close)} has no direct Oracle form, so it is kept as written.");
                    return i + 1;
                default:
                    return -1;
            }
        }

        // A call with no arguments, as GETDATE(), written as a word without brackets, as SYSDATE. One with
        // arguments, as CURRENT_TIMESTAMP(3), is left to the others: -1.
        private int NoBrackets(List<SqlToken> tokens, int i, int close, string word, List<Edit> edits)
        {
            if (close != i + 2 || !tokens[close].IsSymbol(")"))
            {
                return -1;
            }

            edits.Add(new Edit(tokens[i].Start, tokens[close].End, word));
            Change($"{tokens[i].Value.ToUpperInvariant()}() → {word}");
            return close + 1;
        }

        private int CommonFunction(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var t = tokens[i];
            var close = SqlQueryModel.Close(tokens, i + 1);
            var call = SqlText.Between(sql, tokens, i, Math.Min(close, tokens.Count - 1));
            var name = t.Value.ToUpperInvariant();

            void Rename(string to)
            {
                edits.Add(new Edit(t.Start, t.End, to));
                Change($"{name}() → {to}()");
            }

            switch (name)
            {
                case "GETDATE" or "GETUTCDATE" or "SYSDATETIME" when !ToSqlServer:
                    Rename(to == SqlDialect.PostgreSql ? "NOW" : "CURRENT_TIMESTAMP");
                    return i + 1;
                case "NOW" when Target is not (SqlDialect.PostgreSql or SqlDialect.MySql):
                    Rename(ToSqlServer ? "GETDATE" : "CURRENT_TIMESTAMP");
                    return i + 1;
                case "ISNULL" when !ToSqlServer:
                case "NVL" or "IFNULL" when to == SqlDialect.PostgreSql:
                    Rename("COALESCE");
                    return i + 1;
                case "NVL" or "IFNULL" when ToSqlServer:
                    Rename("ISNULL");
                    return i + 1;
                case "LEN" when !ToSqlServer:
                    Rename("LENGTH");
                    return i + 1;
                case "LENGTH" or "CHAR_LENGTH" when ToSqlServer:
                    Rename("LEN");
                    return i + 1;
                case "IIF" when to == SqlDialect.Snowflake:
                    Rename("IFF");
                    return i + 1;
                case "IFF" when ToSqlServer:
                    Rename("IIF");
                    return i + 1;
                case "DATEADD" when to == SqlDialect.PostgreSql:
                    return DateAdd(sql, tokens, i, close, call, edits);
                case "FORMAT" when !ToSqlServer:
                    Keep($"{call} has no direct {Name(to)} form, so it is kept as written. {Name(to)} would use TO_CHAR(value, format), with its own format codes.");
                    break;
                case "CHARINDEX" when to == SqlDialect.PostgreSql:
                    Keep($"{call} has no direct PostgreSQL form, so it is kept as written. PostgreSQL would use STRPOS(text, part), with the arguments the other way round.");
                    break;
                case "DATEDIFF" or "DATEPART" or "DATENAME" or "EOMONTH" or "IIF" or "CONVERT" or "TRY_CONVERT" when to == SqlDialect.PostgreSql:
                case "EOMONTH" or "CONVERT" or "TRY_CONVERT" or "DATENAME" when to == SqlDialect.Snowflake:
                    Keep($"{call} has no direct {Name(to)} form, so it is kept as written.");
                    break;
                case "DATE_TRUNC" or "TO_CHAR" or "TO_DATE" or "STRPOS" or "ARRAY_AGG" or "LISTAGG" or "GENERATE_SERIES" or "SPLIT_PART" or "DECODE" or "NVL2" when ToSqlServer:
                    Keep($"{call} has no direct {Name(to)} form, so it is kept as written.");
                    break;
            }

            return i + 1;
        }

        /// <summary>
        /// DATEADD(day, -30, x) → (x + INTERVAL '-30 day') for PostgreSQL, DATE_ADD(x, INTERVAL -30 DAY) for
        /// MySQL (#178) or DATETIME(x, '-30 day') for SQLite (#180), when the amount is a number.
        /// </summary>
        private int DateAdd(string sql, List<SqlToken> tokens, int i, int close, string call, List<Edit> edits)
        {
            var args = SqlText.Split(tokens, i + 2, close - 1, t => t.IsSymbol(","));
            var amount = args.Count == 3 ? SqlText.Between(sql, tokens, args[1].First, args[1].Last).Replace(" ", string.Empty, StringComparison.Ordinal) : null;
            if (args.Count != 3 || args[0].First != args[0].Last || !DateParts.Contains(tokens[args[0].First].Value)
                || !decimal.TryParse(amount, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _))
            {
                Keep($"{call} has no direct {Name(to)} form, so it is kept as written. {Name(to)} would {(ToSqlite ? "use DATETIME(value, '1 day')" : "add an INTERVAL")}.");
                return i + 1;
            }

            var part = tokens[args[0].First].Value.ToLowerInvariant();
            var value = sql[tokens[args[2].First].Start..tokens[args[2].Last].End];
            var converted = Rewrite(value);
            if (ToSqlite)
            {
                return DateAddToSqlite(new Edit(tokens[i].Start, tokens[close].End, converted), part, amount, edits) ? close + 1 : KeepCall(sql, tokens, i);
            }

            var unit = part.ToUpperInvariant();
            var (text, form) = Target switch
            {
                SqlDialect.MySql => ($"DATE_ADD({converted}, INTERVAL {amount} {unit})", $"DATE_ADD(x, INTERVAL n {unit})"),
                SqlDialect.BigQuery => DateAddInBigQuery(converted, amount, unit),
                _ => ($"({converted} + INTERVAL '{amount} {part}')", $"x + INTERVAL 'n {part}'"),
            };
            edits.Add(new Edit(tokens[i].Start, tokens[close].End, text));
            Change($"DATEADD({part}, n, x) → {form}");
            return close + 1;
        }

        // ---- Paging ----

        /// <summary>SELECT TOP (n): removed here, and LIMIT n added at the end of its SELECT.</summary>
        private int Top(string sql, List<SqlToken> tokens, int at, Scope scope, List<Edit> edits)
        {
            int last;
            string count;
            if (at + 1 < tokens.Count && tokens[at + 1].IsSymbol("("))
            {
                last = SqlQueryModel.Close(tokens, at + 1);
                count = SqlText.Between(sql, tokens, at + 2, last - 1);
            }
            else if (at + 1 < tokens.Count)
            {
                last = at + 1;
                count = tokens[last].Value;
            }
            else
            {
                return at + 1;
            }

            // MariaDB has WITH TIES on FETCH (#179).
            var ties = ToMariaDb && IsAny(tokens, last + 1, "WITH") && IsAny(tokens, last + 2, "TIES");
            if (ties) last += 2;

            var following = last + 1 < tokens.Count ? tokens[last + 1] : (SqlToken?)null;
            if (following is { } percent && (percent.Is("PERCENT") || percent.Is("WITH")))
            {
                Keep($"TOP {count} {percent.Value.ToUpperInvariant()}… has no direct {Name(to)} form, so it is kept as written.");
                return last + 1;
            }

            var end = following?.Start ?? tokens[last].End;
            edits.Add(new Edit(tokens[at].Start, end, string.Empty));
            var original = SqlText.Between(sql, tokens, at, last);
            // #170: Oracle 12c pages with FETCH FIRST, after ORDER BY as LIMIT is.
            scope.Limit = (ToOracle, ties) switch
            {
                (_, true) => $"FETCH FIRST {count} ROWS WITH TIES",
                (true, _) => $"FETCH FIRST {count} ROWS ONLY",
                _ => $"LIMIT {count}",
            };
            Change($"{original} → {scope.Limit}");
            if (ToMySql) CheckLimit(count, ties ? "FETCH" : "LIMIT");
            return last + 1;
        }

        /// <summary>OFFSET … FETCH ↔ LIMIT … OFFSET, at the end of a SELECT.</summary>
        private int Paging(string sql, List<SqlToken> tokens, int i, Scope scope, List<Edit> edits)
        {
            if (FromMariaDb && HasRowsExamined(tokens, i))
            {
                return KeepPaging(sql, tokens, i, "only MariaDB's LIMIT has ROWS EXAMINED, which stops the query after reading that many rows.");
            }

            var tail = ReadPaging(tokens, i);

            // A word with nothing after it isn't paging yet.
            if (tail is { Limit: null, Offset: null, LimitAll: false }) return i + 1;

            if (ToSqlite)
            {
                return PagingToSqlite(sql, tokens, i, tail, scope, edits);
            }

            if (FromSqlite)
            {
                tail.Offset = PagingParameter(tail.Offset);
                tail.Limit = PagingParameter(tail.Limit);
                if (!ToMySql && IsExpression(tokens, tail)) return KeepPaging(sql, tokens, i, "a count or offset that's worked out isn't converted.");
            }
            else if (!ToMySql)
            {
                if (IsExpression(tokens, tail)) return PagingExpression(sql, tokens, i, scope, edits);

                // The rules token by token don't see the count and offset, so a parameter there is renamed here (#223).
                var (offset, limit) = (tail.Offset, tail.Limit);
                tail.Offset = PagingParameter(offset);
                tail.Limit = PagingParameter(limit);
                tail.Renamed = tail.Offset != offset || tail.Limit != limit;
            }

            var original = SqlText.Between(sql, tokens, i, tail.Last);
            if (ToSapAse)
            {
                return PagingToSapAse(sql, tokens, i, tail, original, scope, edits);
            }

            if (ToSqlAnywhere)
            {
                return PagingToSqlAnywhere(sql, tokens, i, tail, original, scope, edits);
            }

            if (tail.WithTies || tail.Percent)
            {
                return PagingWithTies(sql, tokens, i, tail, scope, edits);
            }

            if (ToMySql)
            {
                return PagingToMySql(sql, tokens, i, tail, edits);
            }

            if (ToBigQuery)
            {
                return PagingToBigQuery(sql, tokens, i, tail, edits);
            }

            if (ToSqlServer)
            {
                PagingToSqlServer(tokens, i, tail, original, scope, edits);
            }
            else if (ToOracle)
            {
                PagingToOracle(tokens, i, tail, original, edits);
            }
            else
            {
                PagingToLimit(tokens, i, tail, original, edits);
            }

            return tail.Last + 1;
        }

        /// <summary>A paging tail: OFFSET n [ROW|ROWS], FETCH FIRST|NEXT m ROW|ROWS ONLY, LIMIT m|ALL, or MySQL's and SQLite's LIMIT n, m.</summary>
        private sealed class PagingTail
        {
            public string? Offset { get; set; }
            public string? Limit { get; set; }
            public bool LimitAll { get; set; }

            // LIMIT n, m, with the offset first, which only MySQL (#178) and SQLite (#180) read.
            public bool OffsetFirst { get; set; }

            // A row count that means no limit: MySQL's highest, or SQLite's negative one.
            public bool NoLimitCount { get; set; }

            // FETCH … WITH TIES, and Oracle's FETCH FIRST n PERCENT (#179).
            public bool WithTies { get; set; }

            public bool Percent { get; set; }

            // A parameter in it was renamed, so it's written again even if it's the target's form already (#223).
            public bool Renamed { get; set; }

            public int Last { get; set; }
        }

        // Reads the whole paging tail from tokens[i]; Last is its last token.
        private static PagingTail ReadPaging(List<SqlToken> tokens, int i)
        {
            var tail = new PagingTail { Last = i };
            var at = i;
            while (at < tokens.Count)
            {
                var next = ReadPagingClause(tokens, at, tail);
                if (next < 0) break;
                at = next;
                tail.Last = at - 1;
            }

            return tail;
        }

        // One OFFSET, FETCH or LIMIT clause at tokens[at] into tail; returns where the next starts, or -1 if there's none.
        private static int ReadPagingClause(List<SqlToken> tokens, int at, PagingTail tail)
        {
            if (tokens[at].Is("OFFSET") && at + 1 < tokens.Count)
            {
                tail.Offset = tokens[at + 1].Value;
                at += 2;
                if (IsAny(tokens, at, "ROWS", "ROW")) at++;
                return at;
            }

            if (tokens[at].Is("FETCH") && at + 2 < tokens.Count)
            {
                // FETCH FIRST ROW ONLY is one row.
                var counted = !IsAny(tokens, at + 2, "ROWS", "ROW");
                tail.Limit = counted ? tokens[at + 2].Value : "1";
                at += counted ? 3 : 2;
                tail.Percent = IsAny(tokens, at, "PERCENT");
                if (tail.Percent) at++;
                while (IsAny(tokens, at, "ROWS", "ROW", "ONLY")) at++;
                tail.WithTies = IsAny(tokens, at, "WITH") && IsAny(tokens, at + 1, "TIES");
                return tail.WithTies ? at + 2 : at;
            }

            if (tokens[at].Is("LIMIT") && at + 1 < tokens.Count)
            {
                return ReadLimit(tokens, at + 1, tail);
            }

            return -1;
        }

        // LIMIT's count at tokens[at], or MySQL's and SQLite's offset, count (#178, #180); returns where the
        // next clause starts.
        private static int ReadLimit(List<SqlToken> tokens, int at, PagingTail tail)
        {
            if (at + 2 < tokens.Count && tokens[at + 1].IsSymbol(","))
            {
                tail.Offset = tokens[at].Value;
                tail.OffsetFirst = true;
                at += 2;
            }

            var negative = at + 1 < tokens.Count && tokens[at].IsSymbol("-") && tokens[at + 1].Kind == SqlTokenKind.Number;
            if (negative) at++;
            tail.NoLimitCount = negative || tokens[at].Value is MySqlStatementParser.AllRows or BigQueryAllRows;
            tail.LimitAll = tail.NoLimitCount || tokens[at].Is("ALL");
            tail.Limit = tail.LimitAll ? null : tokens[at].Value;
            return at + 1;
        }

        private static bool IsAny(List<SqlToken> tokens, int at, params string[] words) =>
            at >= 0 && at < tokens.Count && words.Any(w => tokens[at].Is(w));

        // WITH TIES, or a share of the rows (#179). SQL Server has them in TOP, with no offset; MariaDB, Oracle and
        // PostgreSQL have WITH TIES in FETCH, where it's left as it is. Returns where to go on.
        private int PagingWithTies(string sql, List<SqlToken> tokens, int i, PagingTail tail, Scope scope, List<Edit> edits)
        {
            if (ToSqlServer && tail.Offset is null && scope.AfterSelect is { } select)
            {
                var count = tail.Limit![0] is ':' or '$' ? Renamed(tail.Limit) : tail.Limit;
                var top = $"TOP ({count}){(tail.Percent ? " PERCENT" : string.Empty)}{(tail.WithTies ? " WITH TIES" : string.Empty)}";
                edits.Add(new Edit(i > 0 ? tokens[i - 1].End : tokens[i].Start, tokens[tail.Last].End, string.Empty));
                edits.Add(new Edit(select, select, $" {top}"));
                Change($"{SqlText.Between(sql, tokens, i, tail.Last)} → {top}");
                return tail.Last + 1;
            }

            if (!tail.Percent && (ToMariaDb || ToOracle || to == SqlDialect.PostgreSql))
            {
                if (ToMariaDb) CheckFetch(tail);
                return i + 1;
            }

            var missing = tail.Percent ? "PERCENT" : "WITH TIES";
            var why = to == SqlDialect.SqlServer
                ? "SQL Server has WITH TIES and PERCENT only in TOP, which has no offset."
                : $"{Name(to)} has no {missing} in its paging.";
            return KeepPaging(sql, tokens, i, why);
        }

        // To PostgreSQL or Snowflake: LIMIT m OFFSET n, unless it was already a plain LIMIT.
        private void PagingToLimit(List<SqlToken> tokens, int i, PagingTail tail, string original, List<Edit> edits)
        {
            var last = tail.Last;
            var text = LimitText(tail.Limit, tail.Offset);
            var same = FromSqlite
                ? text.Equals(original, StringComparison.OrdinalIgnoreCase)
                : !tail.Renamed && tokens[i].Is("LIMIT") && !tail.OffsetFirst && !tail.NoLimitCount && !tokens.Skip(i).Take(last - i + 1).Any(t => t.Is("FETCH"));
            if (!same) ReplacePaging(tokens, i, last, original, text, edits);
        }

        // A count or offset that's worked out, as OFFSET (@page - 1) * 10 ROWS (#223): each is read whole and converted
        // as any other SQL. Snowflake's paging takes only a number, so there it's kept as written. Returns where to go on.
        private int PagingExpression(string sql, List<SqlToken> tokens, int i, Scope scope, List<Edit> edits)
        {
            // #181: BigQuery's, like Snowflake's, takes no count or offset that's worked out.
            if (ToBigQuery)
            {
                return KeepPaging(sql, tokens, i, "BigQuery's LIMIT and OFFSET take a number or a parameter, not an expression.");
            }

            // #182: and neither does Redshift's.
            if (ToRedshift)
            {
                return KeepPaging(sql, tokens, i, "Redshift's LIMIT and OFFSET take a number or a parameter, not an expression.");
            }

            // #183: nor do SAP ASE's TOP and ROWS LIMIT.
            if (ToSapAse)
            {
                return KeepPaging(sql, tokens, i, SapAseCounts);
            }

            // #184: and SQL Anywhere's TOP and START AT take a number or a variable.
            if (ToSqlAnywhere)
            {
                return KeepPaging(sql, tokens, i, SqlAnywhereCounts);
            }

            var tail = to == SqlDialect.Snowflake ? null : ReadPagingExpressions(sql, tokens, i);
            if (tail is null)
            {
                return KeepPaging(sql, tokens, i, to == SqlDialect.Snowflake
                    ? "Snowflake's LIMIT and OFFSET take only a number, not one that's worked out."
                    : "a count or offset that's worked out isn't converted here.");
            }

            var original = SqlText.Between(sql, tokens, i, tail.Last);
            if (ToSqlServer)
            {
                PagingToSqlServer(tokens, i, tail, original, scope, edits);
            }
            else if (ToOracle)
            {
                PagingToOracle(tokens, i, tail, original, edits);
            }
            else
            {
                // PostgreSQL's OFFSET … ROWS takes only a value or one in brackets, but its LIMIT and OFFSET take any.
                ReplacePaging(tokens, i, tail.Last, original, LimitText(tail.Limit, tail.Offset), edits);
            }

            return tail.Last + 1;
        }

        // The paging tail from tokens[i] with each count and offset read whole, as the target writes it. Null for
        // anything but OFFSET n [ROWS], FETCH FIRST|NEXT n ROWS ONLY and LIMIT n, or when what follows isn't clear.
        private PagingTail? ReadPagingExpressions(string sql, List<SqlToken> tokens, int i)
        {
            var tail = new PagingTail { Last = i };
            var at = i;
            while (at < tokens.Count && (tokens[at].Is("OFFSET") || tokens[at].Is("FETCH") || tokens[at].Is("LIMIT")))
            {
                var fetch = tokens[at].Is("FETCH");
                if (fetch && !IsAny(tokens, at + 1, "FIRST", "NEXT")) return null;

                var first = fetch ? at + 2 : at + 1;
                var end = PagingValueEnd(tokens, first);

                // FETCH FIRST ROW ONLY is one row.
                if (end < first && !fetch) return null;
                var value = end < first ? "1" : Rewrite(sql[tokens[first].Start..tokens[end].End]);

                at = end + 1;
                var rows = IsAny(tokens, at, "ROWS", "ROW");
                if (rows) at++;
                if (fetch && !(rows && IsAny(tokens, at, "ONLY"))) return null;
                if (fetch) at++;

                if (tokens[first - 1].Is("OFFSET")) tail.Offset = value;
                else tail.Limit = value;
                tail.Last = at - 1;
            }

            var next = tail.Last + 1;
            var ends = next >= tokens.Count || tokens[next].IsSymbol(")") || tokens[next].IsSymbol(";") || tokens[next].Kind == SqlTokenKind.Word;
            return tail.Last > i && ends ? tail : null;
        }

        // The last token of a count or offset that starts at tokens[first], which ends before a word such as ROWS, or
        // a , ; or ) that isn't its own. A call's name, a CASE and the type of a :: cast are part of it. first - 1 when
        // it's empty.
        private static int PagingValueEnd(List<SqlToken> tokens, int first)
        {
            var depth = 0;
            var at = first;
            for (; at < tokens.Count; at++)
            {
                var t = tokens[at];
                // A paging word ends the value even before a bracket, as OFFSET does in LIMIT 10 OFFSET (:page - 1) * 10.
                var paging = IsAny(tokens, at, "OFFSET", "FETCH", "LIMIT", "ROWS", "ROW", "ONLY");
                var inValue = !paging && ((at + 1 < tokens.Count && tokens[at + 1].IsSymbol("(")) || (at > first && tokens[at - 1].IsSymbol("::")));
                if (t.Is("CASE")) depth++;
                else if (t.Is("END") && depth > 0) depth--;
                else if (depth == 0 && ((t.Kind == SqlTokenKind.Word && !inValue) || t.IsSymbol(")") || t.IsSymbol(",") || t.IsSymbol(";"))) break;
                else depth += Depth(t);
            }

            return at - 1;
        }

        private static string LimitText(string? limit, string? offset) =>
            string.Join(' ', new[] { limit is null ? null : $"LIMIT {limit}", offset is null ? null : $"OFFSET {offset}" }.OfType<string>());

        // To Oracle (#170): OFFSET n ROWS FETCH NEXT m ROWS ONLY, or FETCH FIRST m ROWS ONLY alone, as
        // 12c writes them; SQL Server's own OFFSET … FETCH is already one. LIMIT ALL is no limit at all.
        private void PagingToOracle(List<SqlToken> tokens, int i, PagingTail tail, string original, List<Edit> edits)
        {
            var first = tail.Offset is null ? "FIRST" : "NEXT";
            var offset = tail.Offset is null ? null : $"OFFSET {tail.Offset} ROWS";
            var fetch = tail.Limit is null ? null : $"FETCH {first} {tail.Limit} ROWS ONLY";
            var text = string.Join(' ', new[] { offset, fetch }.OfType<string>());
            ReplacePaging(tokens, i, tail.Last, original, text, edits);
        }

        // Puts text in place of the paging tail from tokens[i] to tokens[last], unless it is the same; empty
        // text takes the space before the tail with it.
        private void ReplacePaging(List<SqlToken> tokens, int i, int last, string original, string text, List<Edit> edits)
        {
            if (text == original)
            {
                return;
            }

            var start = text.Length == 0 && i > 0 ? tokens[i - 1].End : tokens[i].Start;
            edits.Add(new Edit(start, tokens[last].End, text));
            Change(text.Length == 0 ? $"{original} dropped" : $"{original} → {text}");
        }

        // To SQL Server: TOP for a LIMIT alone, otherwise OFFSET … FETCH, which needs an ORDER BY.
        private void PagingToSqlServer(List<SqlToken> tokens, int i, PagingTail tail, string original, Scope scope, List<Edit> edits)
        {
            var (offset, limit, last) = (tail.Offset, tail.Limit, tail.Last);
            if (limit is null && offset is null)
            {
                // LIMIT ALL: no limit at all.
                if (tail.LimitAll) edits.Add(new Edit(i > 0 ? tokens[i - 1].End : tokens[i].Start, tokens[last].End, string.Empty));
                return;
            }

            // LIMIT alone is TOP, which needs no ORDER BY.
            if (offset is null && scope.AfterSelect is { } select)
            {
                edits.Add(new Edit(i > 0 ? tokens[i - 1].End : tokens[i].Start, tokens[last].End, string.Empty));
                edits.Add(new Edit(select, select, $" TOP ({limit})"));
                Change($"{original} → TOP ({limit})");
                return;
            }

            var fetch = $"OFFSET {offset ?? "0"} ROWS" + (limit is null ? string.Empty : $" FETCH NEXT {limit} ROWS ONLY");
            if (!scope.OrderBy)
            {
                fetch = "ORDER BY (SELECT NULL) " + fetch;
                Change("OFFSET needs an ORDER BY in SQL Server, so ORDER BY (SELECT NULL) was added");
            }

            edits.Add(new Edit(tokens[i].Start, tokens[last].End, fetch));
            Change($"{original} → {fetch}");
        }
    }
}
