using System.Text;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Interfaces.Core;
using SqlTools.SqlBreakdown.Lexing;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.SapAse;
using CommandVisitor = SqlTools.Visitors.SapAse.CommandVisitor;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;
using SqlServerStatementParser = SqlTools.Statements.SqlServer.StatementParser;
using StatementExpressionParser = SqlTools.Statements.SapAse.StatementExpressionParser;
using StatementParser = SqlTools.Statements.SapAse.StatementParser;

namespace SqlTools.Breakdowns.SapAse;

/// <summary>
/// Represents a SAP ASE SELECT breakdown with all clauses (#183), for ASE 15.5, 15.7 and 16.0. It's SQL Server's,
/// with ASE's paging and the clauses ASE has after ORDER BY:
/// <list type="bullet">
/// <item><c>SELECT [DISTINCT] TOP n</c>, whose count is the <see cref="SqlServerQueryBreakdown.FetchClause"/>, and
/// <c>ROWS LIMIT n [OFFSET m]</c> (ASE 16.0 SP03 and later), whose counts are the FETCH and OFFSET clauses.</item>
/// <item><c>COMPUTE ... [BY ...]</c> summary rows, in <see cref="ComputeClause"/>.</item>
/// <item><c>FOR UPDATE</c>, <c>FOR READ ONLY</c>, <c>AT ISOLATION ...</c>, <c>FOR BROWSE</c> and <c>PLAN '...'</c>, in
/// <see cref="OptionsClause"/>.</item>
/// </list>
/// The old outer joins, <c>*=</c> and <c>=*</c>, stay in the WHERE clause as written, with a note in
/// <see cref="Notes"/>. What only SQL Server has, such as a CTE, OFFSET ... FETCH, APPLY or TRY_CONVERT, isn't read:
/// the error says what to use instead.
/// </summary>
public class QueryBreakdown : SqlServerQueryBreakdown
{
    // The most rows ROWS LIMIT is written with when only an OFFSET is set.
    private const string AllRows = "2147483647";

    private const string Form = "SELECT [DISTINCT] [TOP n] columns [FROM ...] ... [ORDER BY ...] [ROWS LIMIT n [OFFSET m]] [COMPUTE ...]";

    private static readonly StatementParser AseParserInstance = new();

    private static readonly Regex Top = new(
        @"^(?<lead>(?:ALL|DISTINCT)\s+)?TOP\s+(?<count>\d+)\s+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexDefaults.MatchTimeout);

    private static readonly Regex Lead = new(
        @"^(?:ALL|DISTINCT)\s+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexDefaults.MatchTimeout);

    private List<string> _notes = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdown"/> class.
    /// </summary>
    public QueryBreakdown() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdown"/> class with its clauses. Comments in them go to
    /// each clause's comment.
    /// </summary>
    /// <param name="selectClause">The SELECT clause.</param>
    /// <param name="fromClause">The FROM clause; empty for none.</param>
    /// <param name="whereClause">The WHERE clause; empty for none.</param>
    /// <param name="orderByClause">The ORDER BY clause; empty for none.</param>
    public QueryBreakdown(string selectClause, string fromClause, string whereClause = "", string orderByClause = "") : base()
    {
        AseParsing.Fill(SelectClause, selectClause);
        AseParsing.Fill(FromClause, fromClause);
        AseParsing.Fill(WhereClause, whereClause);
        AseParsing.Fill(OrderByClause, orderByClause);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the row count is written as <c>ROWS LIMIT n</c>, as it is when it was
    /// read so, rather than as <c>SELECT TOP n</c>. ROWS LIMIT needs ASE 16.0 SP03 or later; TOP runs on every version.
    /// With an OFFSET the paging is always ROWS LIMIT, as TOP has none.
    /// </summary>
    public bool IsRowsLimitPaging { get; set; }

    /// <summary>
    /// Gets or sets the COMPUTE clauses after ORDER BY, as written from the first COMPUTE on, such as
    /// <c>COMPUTE SUM(amount) BY region</c>; empty for none. ASE gives their summary rows as results of their own, and
    /// a BY needs an ORDER BY that starts with the same columns.
    /// </summary>
    public SqlClause ComputeClause { get; set; } = new();

    /// <summary>
    /// Gets a value indicating whether the query has COMPUTE clauses.
    /// </summary>
    public bool IsUsingComputeClause => AseParsing.IsUsed(ComputeClause);

    /// <summary>
    /// Gets or sets what comes last, as written: <c>FOR UPDATE [OF columns]</c>, <c>FOR READ ONLY</c>,
    /// <c>AT ISOLATION level</c>, <c>FOR BROWSE</c> and <c>PLAN '...'</c>; empty for none.
    /// </summary>
    public SqlClause OptionsClause { get; set; } = new();

    /// <summary>
    /// Gets a value indicating whether the query has locking, isolation, browse or plan options.
    /// </summary>
    public bool IsUsingOptionsClause => AseParsing.IsUsed(OptionsClause);

    /// <summary>
    /// Gets what reading the query noticed and kept as written, such as the old outer joins, or ROWS LIMIT paging,
    /// which needs ASE 16.0 SP03 or later. Empty for a query made in code.
    /// </summary>
    public IReadOnlyList<string> Notes => _notes.AsReadOnly();

    /// <inheritdoc/>
    protected override SqlTextRules TextRules => AseText.Rules;

    /// <inheritdoc/>
    protected override SqlServerStatementParser DialectParser => AseParserInstance;

    /// <inheritdoc/>
    protected override IVisitor<string> CreateCommandVisitor() => new CommandVisitor();

    /// <inheritdoc/>
    protected override IStatementExpressionParser CreateExpressionParser() => new StatementExpressionParser();

    /// <inheritdoc/>
    protected override SqlServerQueryBreakdown ParseQuery(string sql, bool isMicrosoftSql)
        => isMicrosoftSql ? SqlServerQueryBreakdown.Parse(sql) : Parse(sql);

    /// <summary>
    /// Parses a SAP ASE SELECT statement.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <returns>The query's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed, or uses what ASE doesn't have.</exception>
    public static new QueryBreakdown Parse(string sql) => AseParsing.Parse<QueryBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a SAP ASE SELECT statement.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="result">The query's breakdown, or an empty one when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out QueryBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a SAP ASE SELECT statement. The SET, DECLARE and CREATE statements before it are its setup
    /// clauses, and the DROP statements after it its finish clauses. A query with what ASE doesn't have isn't read, and
    /// <paramref name="errorMessage"/> says what to use instead.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="result">The query's breakdown, or an empty one when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out QueryBreakdown result, out string errorMessage)
    {
        result = new QueryBreakdown();
        if (string.IsNullOrWhiteSpace(sql))
        {
            errorMessage = "SQL statement cannot be null or empty.";
            return false;
        }

        string? readError = null;
        if (!AseParsing.TryParse<QueryBreakdown>(sql, Form, statement => Read(statement, out readError), out var query, out errorMessage))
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
        clone.ComputeClause = AseParsing.Copy(ComputeClause);
        clone.OptionsClause = AseParsing.Copy(OptionsClause);
        clone._notes = [.. _notes];
        return clone;
    }

    /// <summary>
    /// Gets the query, with <c>TOP n</c> at the start of its columns when the row count is written so.
    /// </summary>
    /// <returns>The SELECT SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sql = base.GetSqlBreakdown();
        return IsWritingTop ? WithTop(sql) : sql;
    }

    /// <summary>
    /// SAP ASE has no common table expressions, so a query with one added in code can't be written.
    /// </summary>
    /// <param name="sb">The builder accumulating the SQL.</param>
    /// <param name="withClauseIndent">Not used.</param>
    /// <param name="queryBodyIndent">Not used.</param>
    /// <exception cref="NotSupportedException">Thrown when the query has a CTE.</exception>
    protected override void AppendWithClauseSection(StringBuilder sb, string withClauseIndent, string queryBodyIndent)
    {
        if (IsUsingWithClause) throw new NotSupportedException(AseFeatures.CteNote);
    }

    /// <summary>
    /// Appends what comes after ORDER BY: <c>ROWS LIMIT n [OFFSET m]</c> unless the count is written as TOP, then the
    /// COMPUTE clauses and the options, as they were read.
    /// </summary>
    /// <param name="sb">The builder accumulating the SQL.</param>
    protected override void AppendPaging(StringBuilder sb)
    {
        ArgumentNullException.ThrowIfNull(sb);
        if (IsUsingOffsetClause || (IsUsingFetchClause && IsRowsLimitPaging))
        {
            var limit = IsUsingFetchClause ? FetchClause.Clause : AllRows;
            var offset = IsUsingOffsetClause ? $" OFFSET {OffsetClause.Clause}" : string.Empty;
            AppendPagingLine(sb, $"ROWS LIMIT {limit}{offset}");
        }

        AseParsing.AppendLine(sb, string.Empty, ComputeClause);
        AseParsing.AppendLine(sb, string.Empty, OptionsClause);
    }

    private bool IsWritingTop => IsUsingFetchClause && !IsUsingOffsetClause && !IsRowsLimitPaging;

    // TOP n after SELECT's line, its comment, its indent and its DISTINCT or ALL.
    private string WithTop(string sql)
    {
        var select = "SELECT " + Environment.NewLine;
        if (!sql.StartsWith(select, StringComparison.Ordinal)) return sql;

        var at = select.Length + AseParsing.Margin.Length;
        if (!string.IsNullOrEmpty(SelectClause.Comment))
        {
            at += SqlUtils.IndentBlock(SelectClause.Comment, AseParsing.Margin, TextRules).Length + Environment.NewLine.Length;
        }

        at += Lead.Match(SelectClause.Clause ?? string.Empty).Length;
        return at > sql.Length ? sql : sql.Insert(at, $"TOP {FetchClause.Clause} ");
    }

    // The query: the T-SQL reader reads up to ORDER BY, and what ASE has after it is read here.
    private static QueryBreakdown? Read(string statement, out string? error)
    {
        error = null;
        var tokens = AseText.Tokenize(statement);
        if (!tokens[0].Is("SELECT")) return null;

        var tail = Enumerable.Range(1, tokens.Count - 1).FirstOrDefault(k => tokens[k].Depth == 0 && TailKind(tokens, k) is not null, -1);
        var head = tail < 0 ? statement : statement[..tokens[tail].Start];
        var query = new QueryBreakdown();
        if (!query.TryReadStatement(head, out var headError))
        {
            error = headError;
            return null;
        }

        query.TakeTop();
        if (tail >= 0 && !query.TryReadTail(statement, tokens, tail, out error)) return null;
        if (tokens.Exists(token => token.Text is "*=" or "=*")) query._notes.Add(AseFeatures.OuterJoinNote);
        if (query.IsRowsLimitPaging) query._notes.Add(AseFeatures.RowsLimitNote);
        return query;
    }

    // Moves TOP's count from the SELECT clause to FETCH, keeping DISTINCT or ALL.
    private void TakeTop()
    {
        var match = Top.Match(SelectClause.Clause ?? string.Empty);
        if (!match.Success) return;

        FetchClause = new RowCountClause { Clause = match.Groups["count"].Value };
        SelectClause.Clause = match.Groups["lead"].Value + SelectClause.Clause![match.Length..];
    }

    // ROWS LIMIT, COMPUTE and the options, each running to the next.
    private bool TryReadTail(string statement, List<RegexToken> tokens, int tail, out string? error)
    {
        error = null;
        var compute = new StringBuilder();
        var options = new StringBuilder();
        var starts = Enumerable.Range(tail, tokens.Count - tail)
            .Where(k => tokens[k].Depth == 0 && TailKind(tokens, k) is not null)
            .ToList();
        for (var s = 0; s < starts.Count; s++)
        {
            var end = s + 1 < starts.Count ? tokens[starts[s + 1]].Start : statement.Length;
            var text = statement[tokens[starts[s]].Start..end];
            switch (TailKind(tokens, starts[s]))
            {
                case "ROWS" when !TryReadRowsLimit(statement, tokens, starts[s], s + 1 < starts.Count ? starts[s + 1] : tokens.Count, out error):
                    return false;
                case "COMPUTE":
                    compute.Append(text);
                    break;
                case "OPTIONS":
                    options.Append(text);
                    break;
            }
        }

        AseParsing.Fill(ComputeClause, compute.ToString().Trim());
        AseParsing.Fill(OptionsClause, options.ToString().Trim());
        return true;
    }

    // ROWS LIMIT n [OFFSET m], from start to end.
    private bool TryReadRowsLimit(string statement, List<RegexToken> tokens, int start, int end, out string? error)
    {
        error = null;
        var count = end - start;
        var isCount = (int k) => tokens[k].Kind is RegexTokenKind.Number or RegexTokenKind.Variable;
        if (!((count == 3 && isCount(start + 2)) || (count == 5 && isCount(start + 2) && tokens[start + 3].Is("OFFSET") && isCount(start + 4))))
        {
            error = "Could not read ROWS LIMIT. Expected: ROWS LIMIT n [OFFSET m]";
            return false;
        }

        if (IsUsingFetchClause)
        {
            error = "A SAP ASE query can't have both TOP and ROWS LIMIT: use one or the other.";
            return false;
        }

        IsRowsLimitPaging = true;
        FetchClause = new RowCountClause { Clause = TextOf(tokens[start + 2]) };
        if (count == 5) OffsetClause = new RowCountClause { Clause = TextOf(tokens[start + 4]) };
        return true;

        string TextOf(RegexToken token) => statement[token.Start..token.End];
    }

    // What starts at k after the query's clauses: ROWS (LIMIT), COMPUTE or OPTIONS (FOR, AT ISOLATION and PLAN); null for none.
    private static string? TailKind(List<RegexToken> tokens, int k)
    {
        var next = k + 1 < tokens.Count ? tokens[k + 1] : default;
        return tokens[k] switch
        {
            var token when token.Is("ROWS") && next.Is("LIMIT") => "ROWS",
            var token when token.Is("COMPUTE") => "COMPUTE",
            var token when token.Is("FOR") && next.IsAny("UPDATE", "READ", "BROWSE", "XML") => "OPTIONS",
            var token when token.Is("AT") && next.Is("ISOLATION") => "OPTIONS",
            var token when token.Is("PLAN") && next.Kind == RegexTokenKind.Quoted => "OPTIONS",
            _ => null,
        };
    }
}
