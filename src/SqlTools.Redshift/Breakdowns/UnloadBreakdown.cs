using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.Redshift;

namespace SqlTools.Breakdowns.Redshift;

/// <summary>
/// Represents a Redshift UNLOAD, which writes a query's rows to files (#182):
/// <c>UNLOAD ('query') TO 's3://bucket/prefix' authorization [options]</c>. The query is a string in the statement;
/// <see cref="Query"/> holds it as SQL, its quotes read, and <see cref="GetQueryBreakdown"/> breaks it down. The
/// authorization is how Redshift reaches S3, as in a <see cref="CopyBreakdown"/>. Each option, such as
/// <c>FORMAT AS PARQUET</c>, <c>PARTITION BY (year) INCLUDE</c>, <c>HEADER</c> or <c>MAXFILESIZE 100 MB</c>, is a
/// clause of its own.
/// </summary>
public class UnloadBreakdown : SqlBreakdownBase
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => RedshiftText.Rules;

    /// <summary>
    /// Initializes a new instance of the <see cref="UnloadBreakdown"/> class.
    /// </summary>
    public UnloadBreakdown()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="UnloadBreakdown"/> class.
    /// </summary>
    /// <param name="query">The query whose rows are written, as SQL rather than as a string.</param>
    /// <param name="destination">Where the files go, as a string, such as <c>'s3://bucket/prefix_'</c>.</param>
    /// <param name="authorization">How Redshift reaches S3, such as <c>IAM_ROLE default</c>.</param>
    public UnloadBreakdown(string query, string destination, string authorization)
    {
        ArgumentNullException.ThrowIfNull(query);
        Query.Clause = query.Trim();
        RedshiftParsing.Fill(Destination, destination);
        RedshiftParsing.Fill(Authorization, authorization);
    }

    /// <summary>
    /// Gets or sets the query whose rows are written, as SQL: the string's text, each <c>''</c> in it one quote. The
    /// comments before the UNLOAD are its comment.
    /// </summary>
    public SqlClause Query { get; set; } = new();

    /// <summary>
    /// Gets or sets where the files go, after TO, as a string, such as <c>'s3://bucket/sales/part_'</c>.
    /// </summary>
    public SqlClause Destination { get; set; } = new();

    /// <summary>
    /// Gets or sets how Redshift reaches S3, such as <c>IAM_ROLE 'arn:aws:iam::123456789012:role/Unloader'</c>;
    /// empty for none.
    /// </summary>
    public SqlClause Authorization { get; set; } = new();

    /// <summary>
    /// Gets or sets the options, in order, each with its argument, such as <c>FORMAT AS PARQUET</c> or <c>HEADER</c>.
    /// </summary>
    public List<SqlClause> Options { get; set; } = [];

    /// <summary>
    /// Gets the S3 location's text, without its quotes; null when <see cref="Destination"/> isn't one string.
    /// </summary>
    public string? DestinationLocation => RedshiftText.StringValue(Destination.Clause ?? string.Empty);

    /// <summary>
    /// Adds an option, such as <c>PARALLEL OFF</c>. Comments in it go to the option's comment.
    /// </summary>
    /// <param name="option">The option, with its argument.</param>
    public void AddOption(string option)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(option);
        Options.Add(RedshiftParsing.Option(option));
    }

    /// <summary>
    /// Breaks down the query whose rows are written.
    /// </summary>
    /// <returns>The query's breakdown.</returns>
    /// <exception cref="FormatException">Thrown when the query cannot be parsed.</exception>
    public QueryBreakdown GetQueryBreakdown() => QueryBreakdown.Parse(Query.Clause ?? string.Empty);

    /// <summary>
    /// Gets the UNLOAD, its query as a string, and its destination, authorization and each option on a line of its own.
    /// </summary>
    /// <returns>The UNLOAD statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        var query = new SqlClause { Clause = $"({RedshiftText.Quoted(Query.Clause ?? string.Empty)})", Comment = Query.Comment };
        RedshiftParsing.AppendLine(sb, "UNLOAD ", query);
        RedshiftParsing.AppendLine(sb, "TO ", Destination);
        RedshiftParsing.AppendLine(sb, string.Empty, Authorization);
        Options.ForEach(option => RedshiftParsing.AppendLine(sb, string.Empty, option));
        return sb.ToString();
    }

    /// <summary>
    /// Creates a deep clone of this statement.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (UnloadBreakdown)base.Clone();
        clone.Query = RedshiftParsing.Copy(Query);
        clone.Destination = RedshiftParsing.Copy(Destination);
        clone.Authorization = RedshiftParsing.Copy(Authorization);
        clone.Options = Options.ConvertAll(RedshiftParsing.Copy);
        return clone;
    }

    /// <summary>
    /// Parses a Redshift UNLOAD statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The statement's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static UnloadBreakdown Parse(string sql) => RedshiftParsing.Parse<UnloadBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a Redshift UNLOAD statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out UnloadBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a Redshift UNLOAD statement. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out UnloadBreakdown result, out string errorMessage)
        => RedshiftParsing.TryParse<UnloadBreakdown>(
            sql, "UNLOAD ('query') TO 's3://...' authorization [options]", Read, out result, out errorMessage);

    private static UnloadBreakdown? Read(string statement)
    {
        var tokens = RedshiftText.Tokenize(statement);
        if (tokens.Count < 6
            || !tokens[0].Is("UNLOAD")
            || tokens[1].Kind != RedshiftTokenKind.Open
            || tokens[3].Kind != RedshiftTokenKind.Close
            || !tokens[4].Is("TO")
            || tokens[5].Kind != RedshiftTokenKind.Quoted
            || RedshiftText.StringValue(statement[tokens[2].Start..tokens[2].End]) is not { } query)
        {
            return null;
        }

        var unload = new UnloadBreakdown();
        RedshiftText.WithoutComments(statement[..tokens[4].Start], out var comment);
        unload.Query = new SqlClause { Clause = query.Trim(), Comment = comment };
        RedshiftParsing.Fill(unload.Destination, statement[tokens[5].Start..tokens[5].End], statement[tokens[4].Start..tokens[5].End]);
        if (CommandOptions.Read(statement, tokens, 6, CommandOptions.UnloadWords) is not { } options) return null;

        unload.Authorization = RedshiftParsing.Join(options.Authorization);
        unload.Options = options.Options.ConvertAll(RedshiftParsing.Option);
        return unload;
    }
}
