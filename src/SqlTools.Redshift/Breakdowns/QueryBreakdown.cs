using System.Text;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Interfaces.Core;
using SqlTools.SqlBreakdown.Utilities;
using CommandVisitor = SqlTools.Visitors.Redshift.CommandVisitor;
using PostgreSqlQueryBreakdown = SqlTools.Breakdowns.PostgreSql.QueryBreakdown;
using RedshiftText = SqlTools.Statements.Redshift.RedshiftText;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;
using SqlServerStatementParser = SqlTools.Statements.SqlServer.StatementParser;
using StatementExpressionParser = SqlTools.Statements.Redshift.StatementExpressionParser;
using StatementParser = SqlTools.Statements.Redshift.StatementParser;

namespace SqlTools.Breakdowns.Redshift;

/// <summary>
/// Represents an Amazon Redshift SELECT breakdown with all clauses (#182). It's PostgreSQL's, with what Redshift adds:
/// <c>SELECT TOP n</c>, whose count is the <see cref="SqlServerQueryBreakdown.FetchClause"/> as LIMIT's is, written
/// back as it was read. <c>APPROXIMATE COUNT(DISTINCT ...)</c>, <c>LISTAGG ... WITHIN GROUP</c>, <c>GETDATE()</c>,
/// <c>NVL</c>, <c>DATEADD</c> and <c>DATEDIFF</c> stay in their clauses, as do SUPER values and PartiQL paths such as
/// <c>c.orders[0].id</c>. The DISTKEY, SORTKEY, DISTSTYLE and ENCODE of a <c>CREATE TABLE ... AS</c> before the query
/// stay in its setup clause.
/// </summary>
public class QueryBreakdown : PostgreSqlQueryBreakdown
{
    private static readonly StatementParser RedshiftParserInstance = new();

    private static readonly Regex Top = new(
        @"^TOP\s+(?<count>\d+)\s+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexDefaults.MatchTimeout);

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
        RedshiftParsing.Fill(SelectClause, selectClause);
        RedshiftParsing.Fill(FromClause, fromClause);
        RedshiftParsing.Fill(WhereClause, whereClause);
        RedshiftParsing.Fill(OrderByClause, orderByClause);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the row count is written as <c>SELECT TOP n</c>, as it is when it was
    /// read so, rather than as LIMIT. TOP has no OFFSET, so with one the paging is written as LIMIT and OFFSET.
    /// </summary>
    public bool IsTopPaging { get; set; }

    /// <inheritdoc/>
    protected override SqlTextRules TextRules => RedshiftText.Rules;

    /// <inheritdoc/>
    protected override SqlServerStatementParser DialectParser => RedshiftParserInstance;

    /// <inheritdoc/>
    protected override IVisitor<string> CreateCommandVisitor() => new CommandVisitor(NumberOf);

    /// <inheritdoc/>
    protected override IStatementExpressionParser CreateExpressionParser() => new StatementExpressionParser();

    /// <inheritdoc/>
    protected override SqlServerQueryBreakdown ParseQuery(string sql, bool isMicrosoftSql)
        => isMicrosoftSql ? SqlServerQueryBreakdown.Parse(sql) : Parse(sql);

    /// <summary>
    /// Parses a Redshift SELECT statement.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <returns>The query's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new QueryBreakdown Parse(string sql) => RedshiftParsing.Parse<QueryBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a Redshift SELECT statement.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="result">The query's breakdown, or an empty one when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out QueryBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a Redshift SELECT statement. <c>TOP n</c> and LIMIT can't both be used.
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

        var query = new QueryBreakdown();
        if (!query.TryReadStatement(sql, out errorMessage) || !query.TryTakeTop(out errorMessage)) return false;

        result = query;
        return true;
    }

    /// <summary>
    /// Gets the query, with <c>TOP n</c> after SELECT when <see cref="IsTopPaging"/> says so.
    /// </summary>
    /// <returns>The SELECT SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sql = base.GetSqlBreakdown();
        if (!IsWritingTop) return sql;

        // The main query's SELECT is the first line that's SELECT alone: a CTE's is indented.
        const string Select = "SELECT ";
        var line = Select + Environment.NewLine;
        var at = sql.StartsWith(line, StringComparison.Ordinal) ? 0 : sql.IndexOf(Environment.NewLine + line, StringComparison.Ordinal);
        if (at < 0) return sql;

        var lineStart = sql.StartsWith(line, StringComparison.Ordinal) ? 0 : at + Environment.NewLine.Length;
        return sql.Insert(lineStart + Select.Length, $"TOP {FetchClause.Clause} ");
    }

    /// <summary>
    /// Appends <c>LIMIT m OFFSET n</c>, unless the count is written as TOP.
    /// </summary>
    /// <param name="sb">The builder accumulating the SQL.</param>
    protected override void AppendPaging(StringBuilder sb)
    {
        if (!IsWritingTop) base.AppendPaging(sb);
    }

    private bool IsWritingTop => IsTopPaging && IsUsingFetchClause && !IsUsingOffsetClause;

    // Moves TOP's count from the SELECT clause to FETCH. False when there's a LIMIT too.
    private bool TryTakeTop(out string errorMessage)
    {
        errorMessage = string.Empty;
        var match = Top.Match(SelectClause.Clause ?? string.Empty);
        if (!match.Success) return true;

        if (IsUsingFetchClause)
        {
            errorMessage = "Redshift can't use TOP and LIMIT in the same query.";
            return false;
        }

        FetchClause = new RowCountClause { Clause = match.Groups["count"].Value };
        SelectClause.Clause = SelectClause.Clause![match.Length..];
        IsTopPaging = true;
        return true;
    }
}
