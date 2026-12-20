using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Interfaces.Core;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.BigQuery;
using CommandVisitor = SqlTools.Visitors.BigQuery.CommandVisitor;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.Breakdowns.BigQuery;

/// <summary>
/// Represents a BigQuery (GoogleSQL) SELECT breakdown with all clauses (#181). QUALIFY, WINDOW and the other queries of
/// a UNION, INTERSECT or EXCEPT have clauses of their own. <c>* EXCEPT (...)</c>, <c>AS STRUCT</c> and DISTINCT stay
/// in the SELECT clause; UNNEST, PIVOT, TABLESAMPLE and <c>FOR SYSTEM_TIME AS OF</c> in the FROM clause.
/// </summary>
public class QueryBreakdown : SqlServerQueryBreakdown
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => BigQueryText.Rules;

    // An OFFSET needs a LIMIT: the most rows an INT64 can count.
    private const string AllRows = "9223372036854775807";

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
        BigQueryParsing.Fill(SelectClause, selectClause);
        BigQueryParsing.Fill(FromClause, fromClause);
        BigQueryParsing.Fill(WhereClause, whereClause);
        BigQueryParsing.Fill(OrderByClause, orderByClause);
    }

    /// <summary>
    /// Gets or sets the QUALIFY clause, which filters on window functions; empty for none.
    /// </summary>
    public SqlClause QualifyClause { get; set; } = new();

    /// <summary>
    /// Gets or sets the WINDOW clause's named windows, such as <c>w AS (PARTITION BY team)</c>; empty for none.
    /// </summary>
    public SqlClause WindowClause { get; set; } = new();

    /// <summary>
    /// Gets or sets the queries combined with this one, as written, each after its operator, such as
    /// <c>UNION ALL SELECT id FROM b</c>; empty for none. ORDER BY, LIMIT and OFFSET are the whole query's.
    /// </summary>
    public SqlClause SetOperationClause { get; set; } = new();

    /// <inheritdoc/>
    protected override IVisitor<string> CreateCommandVisitor() => new CommandVisitor();

    /// <inheritdoc/>
    protected override SqlServerQueryBreakdown ParseQuery(string sql, bool isMicrosoftSql)
        => isMicrosoftSql ? SqlServerQueryBreakdown.Parse(sql) : Parse(sql);

    /// <summary>
    /// Adds a condition to the WHERE clause. Its comments go to the clause's comment, and its <c>@name</c>
    /// parameters to <see cref="SqlServerQueryBreakdown.Parameters"/>.
    /// </summary>
    /// <param name="sql">The condition to add.</param>
    /// <param name="operation">The logical operation ("and" or "or").</param>
    public override void AddWhereClause(string sql, string operation)
    {
        if (string.IsNullOrWhiteSpace(sql)) return;

        AppendToClause(WhereClause, BigQueryText.WithoutComments(sql, out var comment), operation, comment);
        foreach (var name in ParameterNames(sql).Where(name => name != "?"))
        {
            AddOrUpdateParameter(name, null);
        }
    }

    /// <summary>
    /// Creates a deep clone of this query breakdown.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (QueryBreakdown)base.Clone();
        clone.QualifyClause = BigQueryParsing.Copy(QualifyClause);
        clone.WindowClause = BigQueryParsing.Copy(WindowClause);
        clone.SetOperationClause = BigQueryParsing.Copy(SetOperationClause);
        return clone;
    }

    /// <summary>
    /// Parses a BigQuery SELECT statement.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <returns>The query's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new QueryBreakdown Parse(string sql) => BigQueryParsing.Parse<QueryBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a BigQuery SELECT statement.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="result">The query's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out QueryBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a BigQuery SELECT statement. A closing semicolon and a comma at the end of the SELECT list are
    /// left out. A query in pipe syntax, or one that starts with a bracket, isn't read.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="result">The query's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out QueryBreakdown result, out string errorMessage)
        => BigQueryParsing.TryParse<QueryBreakdown>(sql, "[WITH ...] SELECT ...", Read, out result, out errorMessage);

    /// <summary>
    /// Creates the GoogleSQL expression parser.
    /// </summary>
    /// <returns>A BigQuery StatementExpressionParser.</returns>
    protected override IStatementExpressionParser CreateExpressionParser() => new StatementExpressionParser();

    /// <summary>
    /// Gets the query, each clause below its keyword. Lines inside a string keep their place, as they're part of its value.
    /// </summary>
    /// <returns>The SELECT SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        if (AddedWithClauses.Count > 0)
        {
            AppendWithClauseSection(sb, BigQueryParsing.Margin, BigQueryParsing.Margin + BigQueryParsing.Margin);
        }
        else
        {
            BigQueryParsing.Append(sb, "WITH", new SqlClause { Clause = WithClause });
        }

        BigQueryParsing.Append(sb, "SELECT", SelectClause);
        BigQueryParsing.Append(sb, "FROM", FromClause);
        BigQueryParsing.Append(sb, "WHERE", WhereClause);
        BigQueryParsing.Append(sb, "GROUP BY", GroupByClause);
        BigQueryParsing.Append(sb, "HAVING", HavingClause);
        BigQueryParsing.Append(sb, "QUALIFY", QualifyClause);
        BigQueryParsing.Append(sb, "WINDOW", WindowClause);
        BigQueryParsing.Append(sb, string.Empty, SetOperationClause);
        BigQueryParsing.Append(sb, "ORDER BY", OrderByClause);
        AppendPaging(sb);
        return sb.ToString();
    }

    /// <summary>
    /// Appends <c>LIMIT count [OFFSET skip]</c>, which needs no ORDER BY. GoogleSQL has no OFFSET without LIMIT, so an
    /// offset on its own gets the largest LIMIT there is. The comments come after it: above it they'd read as the clause before's.
    /// </summary>
    /// <param name="sb">The builder accumulating the SQL.</param>
    protected override void AppendPaging(StringBuilder sb)
    {
        if (!IsUsingFetchClause && !IsUsingOffsetClause) return;

        var offset = IsUsingOffsetClause ? $" OFFSET {OffsetClause.Clause}" : string.Empty;
        var comments = BigQueryParsing.Comments(FetchClause.Comment, OffsetClause.Comment) is { } comment ? $" {comment}" : string.Empty;
        sb.AppendLine($"LIMIT {(IsUsingFetchClause ? FetchClause.Clause : AllRows)}{offset}{comments}");
    }

    private static QueryBreakdown? Read(string statement)
    {
        var query = new QueryBreakdown();
        var start = query.TakeCreate(statement);
        if (start < 0) return null;

        var text = query.TakeComment(statement[start..]);
        var main = query.TakeWith(text);
        if (main < 0 || ClauseText.OfSelect(text[main..]) is not { } clauses) return null;

        clauses.Fill(query.SelectClause, "SELECT");
        var columns = query.SelectClause.Clause!;
        if (columns.EndsWith(',')) query.SelectClause.Clause = columns[..^1].TrimEnd();
        clauses.Fill(query.FromClause, "FROM");
        clauses.Fill(query.WhereClause, "WHERE");
        clauses.Fill(query.GroupByClause, "GROUP");
        clauses.Fill(query.HavingClause, "HAVING");
        clauses.Fill(query.QualifyClause, "QUALIFY");
        clauses.Fill(query.WindowClause, "WINDOW");
        clauses.Fill(query.OrderByClause, "ORDER");
        clauses.Fill(query.FetchClause, "LIMIT");
        clauses.Fill(query.OffsetClause, "OFFSET");
        query.SetOperationClause.Clause = clauses.Raw(ClauseText.SetOperation);
        query.ListParameters(text);
        return string.IsNullOrEmpty(query.SelectClause.Clause) ? null : query;
    }

    // Puts CREATE TABLE ... AS or CREATE VIEW ... AS in the setup. Where the query starts, or -1 for a CREATE without one.
    private int TakeCreate(string statement)
    {
        var tokens = BigQueryText.Tokenize(statement);
        if (!tokens[0].Is("CREATE")) return 0;

        var query = tokens.FindIndex(1, token => token.Depth == 0 && token.IsAny("SELECT", "WITH"));
        if (query < 0 || !tokens[query - 1].Is("AS")) return -1;

        SetupClauses.Add(statement[..tokens[query - 1].End]);
        return tokens[query - 1].End;
    }

    // Keeps the comments above the query, and gives the rest (#257).
    private string TakeComment(string text)
    {
        var start = BigQueryText.Tokenize(text)[0].Start;
        Comment = text[..start].Trim() is { Length: > 0 } comment ? comment : null;
        return text[start..];
    }

    // Keeps the CTEs as text. Where the main SELECT starts, its comments before it included, or -1 when it isn't a SELECT.
    private int TakeWith(string text)
    {
        var tokens = BigQueryText.Tokenize(text);
        if (!tokens[0].Is("WITH")) return 0;

        var select = tokens.FindIndex(token => token.Depth == 0 && token.Is("SELECT"));
        if (select < 0 || tokens.GetRange(0, select).Exists(EndsWith)) return -1;

        WithClause = text[tokens[0].End..tokens[select].Start].Trim();
        return tokens[select].Start;
    }

    // Whether the token, outside brackets, means that the main query came before the first SELECT there.
    private static bool EndsWith(BigQueryToken token)
        => token.Depth == 0 && (token.Kind == BigQueryTokenKind.Pipe || token.IsAny("FROM", "UNION", "INTERSECT", "EXCEPT"));

    // Lists the parameters in order: each ? as often as it's there, and each @name once.
    private void ListParameters(string sql)
    {
        foreach (var name in ParameterNames(sql))
        {
            Parameters.TryAdd(name, null!);
            if (name != "?")
            {
                ListParsedParameters([name]);
                continue;
            }

            AddParameter(name, null!);
        }
    }

    private static IEnumerable<string> ParameterNames(string sql)
        => BigQueryText.Tokenize(sql)
            .Where(token => token.Kind == BigQueryTokenKind.Parameter)
            .Select(token => sql[token.Start..token.End]);

}
