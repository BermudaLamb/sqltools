using System.Text;
using SqlTools.Breakdowns.MySql;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.MariaDb;
using MySqlStatementParser = SqlTools.Statements.MySql.StatementParser;

namespace SqlTools.Breakdowns.MariaDb;

/// <summary>
/// Represents a MariaDB (10.6 and later) SELECT breakdown with all clauses (#179). It's MySQL's, with what MariaDB
/// adds: <c>OFFSET n ROWS FETCH FIRST n ROWS ONLY | WITH TIES</c>, <c>LIMIT ... ROWS EXAMINED n</c>, and UNION,
/// INTERSECT, EXCEPT and the locking clause apart from the others. A table's <c>FOR SYSTEM_TIME</c> stays with it in
/// the FROM clause, and <c>NEXT VALUE FOR s</c> where it is.
/// </summary>
public class QueryBreakdown : MySql.QueryBreakdown
{
    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdown"/> class.
    /// </summary>
    public QueryBreakdown() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdown"/> class with its clauses. Comments in them go to
    /// each clause's comment; an empty clause is left out.
    /// </summary>
    /// <param name="selectClause">The SELECT clause.</param>
    /// <param name="fromClause">The FROM clause; empty for a SELECT without one.</param>
    /// <param name="whereClause">The WHERE clause.</param>
    /// <param name="orderByClause">The ORDER BY clause.</param>
    public QueryBreakdown(string selectClause, string fromClause, string whereClause = "", string orderByClause = "") : base()
    {
        MariaDbParsing.Fill(SelectClause, selectClause);
        MariaDbParsing.Fill(FromClause, fromClause);
        MariaDbParsing.Fill(WhereClause, whereClause);
        MariaDbParsing.Fill(OrderByClause, orderByClause);
    }

    /// <summary>
    /// Gets or sets the queries combined with this one, each after its operator, such as
    /// <c>INTERSECT ALL SELECT id FROM b</c>; empty for none. The ORDER BY, paging and lock are the whole query's.
    /// </summary>
    public SqlClause SetOperationClause { get; set; } = new();

    /// <summary>
    /// Gets or sets the number of rows <c>LIMIT ... ROWS EXAMINED</c> lets the query read; empty for no such limit.
    /// It belongs to LIMIT, so it isn't written with <c>OFFSET ... FETCH</c>.
    /// </summary>
    public SqlClause RowsExaminedClause { get; set; } = new();

    /// <summary>
    /// Gets or sets the locking clause with its keywords, such as <c>FOR UPDATE SKIP LOCKED</c> or
    /// <c>LOCK IN SHARE MODE NOWAIT</c>; empty for none.
    /// </summary>
    public SqlClause LockClause { get; set; } = new();

    /// <summary>
    /// Gets or sets a value indicating whether the paging is written as <c>OFFSET n ROWS FETCH FIRST n ROWS ONLY</c>,
    /// as it is when it was read so, rather than as LIMIT.
    /// </summary>
    public bool IsOffsetFetchPaging { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether FETCH also returns the rows that tie with the last one. LIMIT can't, so
    /// the paging is then written as <c>OFFSET ... FETCH ... WITH TIES</c>. MariaDB wants an ORDER BY with it.
    /// </summary>
    public bool IsWithTies { get; set; }

    /// <summary>
    /// Creates a deep clone of this query breakdown.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (QueryBreakdown)base.Clone();
        clone.SetOperationClause = Copy(SetOperationClause);
        clone.RowsExaminedClause = Copy(RowsExaminedClause);
        clone.LockClause = Copy(LockClause);
        return clone;
    }

    /// <summary>
    /// Parses a MariaDB SELECT statement.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <returns>The query's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new QueryBreakdown Parse(string sql) => MySqlParsing.Parse<QueryBreakdown>(sql, "SQL statement", TryParse);

    /// <summary>
    /// Attempts to parse a MariaDB SELECT statement.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="result">The query's breakdown, when it's parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out QueryBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a MariaDB SELECT statement. A closing semicolon is left out, and parameters are listed as in MySQL.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="result">The query's breakdown, when it's parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out QueryBreakdown result, out string errorMessage)
    {
        result = new QueryBreakdown();
        return result.TryReadStatement(sql, out errorMessage);
    }

    /// <inheritdoc/>
    protected override SqlServer.QueryBreakdown ParseQuery(string sql, bool isMicrosoftSql)
        => isMicrosoftSql ? base.ParseQuery(sql, isMicrosoftSql) : Parse(sql);

    internal override MySqlStatementParser Dialect => MariaDbParsing.Parser;

    internal override string TakeOwnClauses(string main)
    {
        var parts = MariaDbText.SplitQuery(main);
        MariaDbParsing.Fill(SetOperationClause, parts.SetOperation);
        MariaDbParsing.Fill(RowsExaminedClause, parts.RowsExamined);
        MariaDbParsing.Fill(LockClause, parts.Lock);

        // The line breaks end any -- comment.
        var rest = $"{parts.Select}\n{parts.OrderBy}";
        return TakeOffsetFetch(parts.Paging) ? rest : $"{rest}\n{parts.Paging}";
    }

    /// <summary>
    /// Appends the set operations, as they were read, before ORDER BY.
    /// </summary>
    /// <param name="sb">The builder accumulating the SQL.</param>
    protected override void AppendBeforeOrderBy(StringBuilder sb) => AppendClause(sb, SetOperationClause);

    /// <summary>
    /// Appends the paging, as LIMIT or as <c>OFFSET ... FETCH</c>, then the locking clause.
    /// </summary>
    /// <param name="sb">The builder accumulating the SQL.</param>
    protected override void AppendPaging(StringBuilder sb)
    {
        ArgumentNullException.ThrowIfNull(sb);
        if (IsOffsetFetchPaging || IsWithTies)
        {
            AppendOffsetFetch(sb);
        }
        else
        {
            base.AppendPaging(sb);
            AppendRowsExamined(sb);
        }

        AppendClause(sb, LockClause);
    }

    private void AppendOffsetFetch(StringBuilder sb)
    {
        var parts = new List<string>();
        if (IsUsingOffsetClause) parts.Add($"OFFSET {OffsetClause.Clause} ROWS");
        if (IsUsingFetchClause) parts.Add($"FETCH FIRST {FetchClause.Clause} ROWS {(IsWithTies ? "WITH TIES" : "ONLY")}");
        if (parts.Count > 0) AppendPagingLine(sb, string.Join(' ', parts));
    }

    // After the LIMIT's counts, or after a LIMIT of its own.
    private void AppendRowsExamined(StringBuilder sb)
    {
        if (!MariaDbParsing.IsUsed(RowsExaminedClause)) return;

        var limit = IsUsingFetchClause || IsUsingOffsetClause ? string.Empty : "LIMIT ";
        sb.AppendLine($"{limit}ROWS EXAMINED {RowsExaminedClause.Clause}");
    }

    // Sets the paging when it's OFFSET ... FETCH; false for LIMIT, which MySQL's parser reads.
    private bool TakeOffsetFetch(string paging)
    {
        var text = MariaDbParsing.Parser.ExtractSqlComments(paging, out var comments).Trim();
        if (!MariaDbText.TryReadOffsetFetch(text, out var offset, out var count, out var withTies))
        {
            return false;
        }

        OffsetClause = new RowCountClause { Clause = offset, Comment = SqlUtils.JoinComments(comments) };
        FetchClause = new RowCountClause { Clause = count };
        IsOffsetFetchPaging = true;
        IsWithTies = withTies;
        return true;
    }

    private static void AppendClause(StringBuilder sb, SqlClause clause)
    {
        if (!MariaDbParsing.IsUsed(clause)) return;

        if (!string.IsNullOrEmpty(clause.Comment)) sb.AppendLine(clause.Comment);
        sb.AppendLine(clause.Clause);
    }

    private static SqlClause Copy(SqlClause clause) => new() { Clause = clause.Clause, Comment = clause.Comment };
}
