using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Interfaces.Core;
using SqlTools.SqlBreakdown.Lexing;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.SqlAnywhere;
using CommandVisitor = SqlTools.Visitors.SqlAnywhere.CommandVisitor;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;
using SqlServerStatementParser = SqlTools.Statements.SqlServer.StatementParser;
using StatementExpressionParser = SqlTools.Statements.SqlAnywhere.StatementExpressionParser;
using StatementParser = SqlTools.Statements.SqlAnywhere.StatementParser;

namespace SqlTools.Breakdowns.SqlAnywhere;

/// <summary>
/// Represents a SAP SQL Anywhere SELECT breakdown with all clauses (#184), for SQL Anywhere 12, 16 and 17. It's SQL
/// Server's, with SQL Anywhere's row limits and the clauses it has after ORDER BY:
/// <list type="bullet">
/// <item><c>SELECT [DISTINCT] TOP n [START AT m]</c> and <c>SELECT FIRST</c>, and <c>LIMIT n [OFFSET m]</c> or
/// <c>LIMIT m, n</c> after ORDER BY: the count is the <see cref="SqlServerQueryBreakdown.FetchClause"/>, and the rows
/// skipped the <see cref="SqlServerQueryBreakdown.OffsetClause"/>, so <c>START AT 21</c> is an offset of 20.</item>
/// <item><c>FOR UPDATE</c>, <c>FOR READ ONLY</c>, <c>FOR XML ...</c>, <c>FOR JSON ...</c> and <c>OPTION (...)</c>, in
/// <see cref="OptionsClause"/>.</item>
/// </list>
/// CTEs (<c>WITH [RECURSIVE]</c>), window functions, <c>KEY JOIN</c>, <c>NATURAL JOIN</c>, <c>APPLY</c>, UNION,
/// INTERSECT and EXCEPT are read as SQL Server's are, and kept as written. The <see cref="Syntax"/> decides the
/// parameters: <c>?</c> and <c>:name</c> in Watcom SQL, <c>@name</c> and <c>?</c> in Transact-SQL.
/// </summary>
public class QueryBreakdown : SqlServerQueryBreakdown
{
    // The most rows LIMIT is written with when only an offset that isn't a number is set.
    private const string AllRows = "2147483647";

    private const string Form = "[WITH ...] SELECT [DISTINCT] [TOP n [START AT m] | FIRST] columns [FROM ...] ... [ORDER BY ...] [LIMIT n [OFFSET m]] [FOR ...] [OPTION (...)]";

    private const string StartAtSuffix = " - 1";

    private static readonly StatementParser WatcomParser = new(SqlAnywhereSyntax.Watcom);
    private static readonly StatementParser TransactSqlParser = new(SqlAnywhereSyntax.TransactSql);

    private static readonly Regex RowLimitWords = new(
        @"^(?<lead>(?:ALL|DISTINCT)\s+)?(?:TOP\s+(?<count>ALL|\d+|\?|[:@]?[\p{L}_][\w$#@]*)(?:\s+START\s+AT\s+(?<start>\d+|\?|[:@]?[\p{L}_][\w$#@]*))?|(?<first>FIRST)(?=\s+(?!(?:FROM|AS|INTO)\b)[\p{L}_""\[\d\('@:?*#]))\s+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexDefaults.MatchTimeout);

    private static readonly Regex Lead = new(
        @"^(?:ALL|DISTINCT)\s+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexDefaults.MatchTimeout);

    private List<string> _notes = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdown"/> class, for Watcom SQL.
    /// </summary>
    public QueryBreakdown() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdown"/> class with its clauses, for Watcom SQL.
    /// Comments in them go to each clause's comment.
    /// </summary>
    /// <param name="selectClause">The SELECT clause.</param>
    /// <param name="fromClause">The FROM clause; empty for none.</param>
    /// <param name="whereClause">The WHERE clause; empty for none.</param>
    /// <param name="orderByClause">The ORDER BY clause; empty for none.</param>
    public QueryBreakdown(string selectClause, string fromClause, string whereClause = "", string orderByClause = "") : base()
    {
        SaParsing.Fill(SelectClause, selectClause);
        SaParsing.Fill(FromClause, fromClause);
        SaParsing.Fill(WhereClause, whereClause);
        SaParsing.Fill(OrderByClause, orderByClause);
    }

    /// <summary>
    /// Gets or sets the dialect the query is written in, which decides its parameters: <c>:name</c> in Watcom SQL, the
    /// default, and <c>@name</c> in Transact-SQL. It's the one the query was read in.
    /// </summary>
    public SqlAnywhereSyntax Syntax { get; set; }

    /// <summary>
    /// Gets or sets how the row count and offset are written: <c>TOP n START AT m</c>, the default, <c>FIRST</c>, or
    /// <c>LIMIT n OFFSET m</c>. It's the way the query was read. <c>FIRST</c> is written only for a count of 1 and
    /// no offset, and an offset that isn't a number is written with LIMIT.
    /// </summary>
    public SqlAnywhereRowLimit RowLimit { get; set; }

    /// <summary>
    /// Gets or sets what comes last, as written: <c>FOR UPDATE [OF columns]</c>, <c>FOR READ ONLY</c>,
    /// <c>FOR XML ...</c>, <c>FOR JSON ...</c> and <c>OPTION (...)</c>; empty for none.
    /// </summary>
    public SqlClause OptionsClause { get; set; } = new();

    /// <summary>
    /// Gets a value indicating whether the query has update, read-only, XML, JSON or OPTION clauses.
    /// </summary>
    public bool IsUsingOptionsClause => SaParsing.IsUsed(OptionsClause);

    /// <summary>
    /// Gets what reading the query noticed, such as LIMIT, which needs the LIMIT keyword turned on. Empty for a query
    /// made in code.
    /// </summary>
    public IReadOnlyList<string> Notes => _notes.AsReadOnly();

    /// <inheritdoc/>
    protected override SqlTextRules TextRules => SaText.Rules;

    /// <inheritdoc/>
    protected override SqlServerStatementParser DialectParser => Syntax == SqlAnywhereSyntax.Watcom ? WatcomParser : TransactSqlParser;

    /// <summary>
    /// Adds a parameter, named as the query's dialect writes it: <c>:name</c> in Watcom SQL, <c>@name</c> in
    /// Transact-SQL, or <c>?</c>.
    /// </summary>
    /// <param name="parameterName">The parameter name, with or without a leading : or @.</param>
    /// <param name="value">The parameter value.</param>
    public override void AddParameter(string parameterName, object value) => base.AddParameter(ParameterKey(parameterName), value);

    /// <inheritdoc/>
    protected override string ParameterKey(string parameterName) => CommandVisitor.ParameterName(parameterName, Syntax);

    /// <inheritdoc/>
    protected override IVisitor<string> CreateCommandVisitor() => new CommandVisitor(Syntax);

    /// <inheritdoc/>
    protected override IStatementExpressionParser CreateExpressionParser() => new StatementExpressionParser();

    /// <inheritdoc/>
    protected override SqlServerQueryBreakdown ParseQuery(string sql, bool isMicrosoftSql)
        => isMicrosoftSql ? SqlServerQueryBreakdown.Parse(sql) : Parse(sql, Syntax);

    /// <summary>
    /// Parses a SQL Anywhere SELECT statement.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="syntax">The dialect it's written in: Watcom SQL, the default, or Transact-SQL.</param>
    /// <returns>The query's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed, or uses what SQL Anywhere doesn't have.</exception>
    public static QueryBreakdown Parse(string sql, SqlAnywhereSyntax syntax = SqlAnywhereSyntax.Watcom)
        => SaParsing.Parse<QueryBreakdown>(sql, syntax, TryParse);

    /// <summary>
    /// Attempts to parse a SQL Anywhere SELECT statement written in Watcom SQL.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="result">The query's breakdown, or an empty one when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out QueryBreakdown result) => TryParse(sql, SqlAnywhereSyntax.Watcom, out result, out _);

    /// <summary>
    /// Attempts to parse a SQL Anywhere SELECT statement written in Watcom SQL.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="result">The query's breakdown, or an empty one when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out QueryBreakdown result, out string errorMessage)
        => TryParse(sql, SqlAnywhereSyntax.Watcom, out result, out errorMessage);

    /// <summary>
    /// Attempts to parse a SQL Anywhere SELECT statement. The SET, DECLARE and CREATE statements before it are its
    /// setup clauses, and the DROP statements after it its finish clauses. A query with what SQL Anywhere doesn't
    /// have isn't read, and <paramref name="errorMessage"/> says what to use instead.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="syntax">The dialect it's written in: Watcom SQL or Transact-SQL.</param>
    /// <param name="result">The query's breakdown, or an empty one when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, SqlAnywhereSyntax syntax, out QueryBreakdown result, out string errorMessage)
    {
        result = new QueryBreakdown { Syntax = syntax };
        if (string.IsNullOrWhiteSpace(sql))
        {
            errorMessage = "SQL statement cannot be null or empty.";
            return false;
        }

        string? readError = null;
        if (!SaParsing.TryParse<QueryBreakdown>(sql, syntax, Form, statement => Read(statement, syntax, out readError), out var query, out errorMessage))
        {
            if (!string.IsNullOrEmpty(readError)) errorMessage = readError;
            return false;
        }

        result = query;
        return true;
    }

    /// <summary>
    /// Creates a deep clone of this query.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (QueryBreakdown)base.Clone();
        clone.OptionsClause = SaParsing.Copy(OptionsClause);
        clone._notes = [.. _notes];
        return clone;
    }

    /// <summary>
    /// Gets the query, with <c>TOP n [START AT m]</c> or <c>FIRST</c> at the start of its columns when the row count is
    /// written so.
    /// </summary>
    /// <returns>The SELECT SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sql = base.GetSqlBreakdown();
        return SelectWords() is { } words ? WithRowLimit(sql, words) : sql;
    }

    /// <summary>
    /// Appends what comes after ORDER BY: <c>LIMIT n [OFFSET m]</c> when the row count is written so, then the
    /// options, as they were read.
    /// </summary>
    /// <param name="sb">The builder accumulating the SQL.</param>
    protected override void AppendPaging(StringBuilder sb)
    {
        ArgumentNullException.ThrowIfNull(sb);
        if ((IsUsingFetchClause || IsUsingOffsetClause) && SelectWords() is null)
        {
            var limit = IsUsingFetchClause ? FetchClause.Clause : AllRows;
            var offset = IsUsingOffsetClause ? $" OFFSET {OffsetClause.Clause}" : string.Empty;
            AppendPagingLine(sb, $"LIMIT {limit}{offset}");
        }

        SaParsing.AppendLine(sb, string.Empty, OptionsClause);
    }

    // What goes after SELECT for the row count and offset: TOP n [START AT m] or FIRST; null for none, or for LIMIT.
    private string? SelectWords()
    {
        if (!IsUsingFetchClause && !IsUsingOffsetClause) return null;
        if (RowLimit == SqlAnywhereRowLimit.First && !IsUsingOffsetClause && FetchClause.Clause?.Trim() == "1") return "FIRST";
        if (RowLimit == SqlAnywhereRowLimit.Limit && IsUsingFetchClause) return null;

        var start = string.Empty;
        if (IsUsingOffsetClause)
        {
            if (StartAt(OffsetClause.Clause!.Trim()) is not { } startAt) return null;
            start = $" START AT {startAt}";
        }

        return $"TOP {(IsUsingFetchClause ? FetchClause.Clause : "ALL")}{start}";
    }

    // START AT's row for an offset: one more than a number, or the variable of "v - 1"; null for anything else.
    private static string? StartAt(string offset)
    {
        if (long.TryParse(offset, NumberStyles.None, CultureInfo.InvariantCulture, out var skipped))
        {
            return (skipped + 1).ToString(CultureInfo.InvariantCulture);
        }

        var variable = offset.EndsWith(StartAtSuffix, StringComparison.Ordinal) ? offset[..^StartAtSuffix.Length] : string.Empty;
        return SaText.Tokenize(variable) is [{ IsCount: true }] ? variable : null;
    }

    // The words after SELECT's line, its comment, its indent and its DISTINCT or ALL; after the CTEs when there are any.
    private string WithRowLimit(string sql, string words)
    {
        var ctes = new StringBuilder();
        AppendWithClauseSection(ctes, withClauseIndent: "     ", queryBodyIndent: "          ");
        var select = "SELECT " + Environment.NewLine;
        if (string.CompareOrdinal(sql, ctes.Length, select, 0, select.Length) != 0) return sql;

        var at = ctes.Length + select.Length + SaParsing.Margin.Length;
        if (!string.IsNullOrEmpty(SelectClause.Comment))
        {
            at += SqlUtils.IndentBlock(SelectClause.Comment, SaParsing.Margin, TextRules).Length + Environment.NewLine.Length;
        }

        at += Lead.Match(SelectClause.Clause ?? string.Empty).Length;
        return at > sql.Length ? sql : sql.Insert(at, $"{words} ");
    }

    // The query: the T-SQL reader reads up to what SQL Anywhere has after ORDER BY, which is read here.
    private static QueryBreakdown? Read(string statement, SqlAnywhereSyntax syntax, out string? error)
    {
        error = null;
        var tokens = SaText.Tokenize(statement);
        if (!tokens[0].IsAny("SELECT", "WITH")) return null;

        var tail = Enumerable.Range(1, tokens.Count - 1).FirstOrDefault(k => tokens[k].Depth == 0 && TailKind(tokens, k) is not null, -1);
        var head = tail < 0 ? statement : statement[..tokens[tail].Start];
        var query = new QueryBreakdown { Syntax = syntax };
        if (!query.TryReadStatement(head, out var headError))
        {
            error = headError;
            return null;
        }

        if (!query.TakeRowLimit(out error)) return null;
        if (tail >= 0)
        {
            if (!query.TryReadTail(statement, tokens, tail, out error)) return null;

            // The tail's parameters, as in LIMIT :n.
            query.DialectParser.ExtractParameters(query.Parameters, query.DialectParser.RemoveSqlComments(statement[tokens[tail].Start..]));
            query.ListParsedParameters(query.Parameters.Keys);
        }

        if (query.RowLimit == SqlAnywhereRowLimit.Limit) query._notes.Add(SaFeatures.LimitNote);
        return query;
    }

    // Moves TOP's count and START AT's offset, or FIRST's one row, from the SELECT clause to FETCH and OFFSET,
    // keeping DISTINCT or ALL.
    private bool TakeRowLimit(out string? error)
    {
        error = null;
        var match = RowLimitWords.Match(SelectClause.Clause ?? string.Empty);
        if (!match.Success) return true;

        if (match.Groups["first"].Success)
        {
            RowLimit = SqlAnywhereRowLimit.First;
            FetchClause = new RowCountClause { Clause = "1" };
        }
        else
        {
            var count = match.Groups["count"].Value;
            if (!count.Equals("ALL", StringComparison.OrdinalIgnoreCase)) FetchClause = new RowCountClause { Clause = count };
            if (match.Groups["start"].Success && !TakeStartAt(match.Groups["start"].Value, out error)) return false;
        }

        SelectClause.Clause = match.Groups["lead"].Value + SelectClause.Clause![match.Length..];
        return true;
    }

    // START AT m starts at row m, so m - 1 rows are skipped.
    private bool TakeStartAt(string start, out string? error)
    {
        error = null;
        if (!long.TryParse(start, NumberStyles.None, CultureInfo.InvariantCulture, out var row))
        {
            OffsetClause = new RowCountClause { Clause = start + StartAtSuffix };
            return true;
        }

        if (row < 1)
        {
            error = "START AT counts rows from 1: START AT 1 is the first row.";
            return false;
        }

        OffsetClause = new RowCountClause { Clause = (row - 1).ToString(CultureInfo.InvariantCulture) };
        return true;
    }

    // LIMIT and the options, each running to the next.
    private bool TryReadTail(string statement, List<RegexToken> tokens, int tail, out string? error)
    {
        error = null;
        var options = new StringBuilder();
        var starts = Enumerable.Range(tail, tokens.Count - tail)
            .Where(k => tokens[k].Depth == 0 && TailKind(tokens, k) is not null)
            .ToList();
        for (var s = 0; s < starts.Count; s++)
        {
            var end = s + 1 < starts.Count ? starts[s + 1] : tokens.Count;
            if (TailKind(tokens, starts[s]) == "LIMIT")
            {
                if (!TryReadLimit(statement, tokens, starts[s], end, out error)) return false;
                continue;
            }

            var textEnd = s + 1 < starts.Count ? tokens[starts[s + 1]].Start : statement.Length;
            options.Append(statement[tokens[starts[s]].Start..textEnd]);
        }

        SaParsing.Fill(OptionsClause, options.ToString().Trim());
        return true;
    }

    // LIMIT n, LIMIT n OFFSET m or LIMIT m, n, from start to end.
    private bool TryReadLimit(string statement, List<RegexToken> tokens, int start, int end, out string? error)
    {
        error = null;
        var count = end - start;
        bool IsCount(int k) => tokens[k].IsCount;
        var isOffset = count == 4 && IsCount(start + 1) && tokens[start + 2].Is("OFFSET") && IsCount(start + 3);
        var isPair = count == 4 && IsCount(start + 1) && tokens[start + 2].Kind == RegexTokenKind.Comma && IsCount(start + 3);
        if (!(count == 2 && IsCount(start + 1)) && !isOffset && !isPair)
        {
            error = "Could not read LIMIT. Expected: LIMIT n [OFFSET m], or LIMIT m, n";
            return false;
        }

        if (IsUsingFetchClause || IsUsingOffsetClause)
        {
            error = "A SQL Anywhere query can't have both TOP or FIRST and LIMIT: use one or the other.";
            return false;
        }

        RowLimit = SqlAnywhereRowLimit.Limit;
        FetchClause = new RowCountClause { Clause = TextOf(tokens[isPair ? start + 3 : start + 1]) };
        if (isOffset || isPair) OffsetClause = new RowCountClause { Clause = TextOf(tokens[isPair ? start + 1 : start + 3]) };
        return true;

        string TextOf(RegexToken token) => statement[token.Start..token.End];
    }

    // What starts at k after the query's clauses: LIMIT, or the options, which are FOR UPDATE, FOR READ ONLY, FOR XML,
    // FOR JSON and OPTION. Null for none.
    private static string? TailKind(List<RegexToken> tokens, int k)
    {
        var next = SaText.At(tokens, k + 1);
        return tokens[k] switch
        {
            var token when token.Is("LIMIT") && next.IsCount => "LIMIT",
            var token when token.Is("FOR") && next.IsAny("UPDATE", "READ", "XML", "JSON") => "OPTIONS",
            var token when token.Is("OPTION") && next.Kind == RegexTokenKind.Open => "OPTIONS",
            _ => null,
        };
    }
}
