using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.Redshift;

namespace SqlTools.Breakdowns.Redshift;

/// <summary>
/// Represents a Redshift COPY, which loads a table from files (#182):
/// <c>COPY table [(columns)] FROM 's3://bucket/prefix' authorization [options]</c>. The authorization is how Redshift
/// reaches the files: <c>IAM_ROLE 'arn'</c>, <c>IAM_ROLE default</c>, <c>CREDENTIALS '...'</c>, or
/// <c>ACCESS_KEY_ID '...' SECRET_ACCESS_KEY '...' [SESSION_TOKEN '...']</c>. Each option, such as <c>FORMAT AS CSV</c>,
/// <c>DELIMITER ','</c>, <c>IGNOREHEADER 1</c>, <c>REGION 'us-east-1'</c> or <c>GZIP</c>, is a clause of its own.
/// </summary>
public class CopyBreakdown : SqlBreakdownBase
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => RedshiftText.Rules;

    /// <summary>
    /// Initializes a new instance of the <see cref="CopyBreakdown"/> class.
    /// </summary>
    public CopyBreakdown()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CopyBreakdown"/> class.
    /// </summary>
    /// <param name="tableName">The table to load.</param>
    /// <param name="source">Where the files are, as a string, such as <c>'s3://bucket/prefix'</c>.</param>
    /// <param name="authorization">How Redshift reaches them, such as <c>IAM_ROLE default</c>.</param>
    public CopyBreakdown(string tableName, string source, string authorization)
    {
        RedshiftParsing.Fill(TableName, tableName);
        RedshiftParsing.Fill(Source, source);
        RedshiftParsing.Fill(Authorization, authorization);
    }

    /// <summary>
    /// Gets or sets the table that's loaded.
    /// </summary>
    public SqlClause TableName { get; set; } = new();

    /// <summary>
    /// Gets or sets the columns that are loaded, in the files' order, without their brackets; empty for all of them.
    /// </summary>
    public SqlClause ColumnList { get; set; } = new();

    /// <summary>
    /// Gets or sets where the files are, after FROM, as a string: an S3 prefix or manifest, or an EMR, DynamoDB or SSH
    /// location, such as <c>'s3://bucket/sales/2026/'</c>.
    /// </summary>
    public SqlClause Source { get; set; } = new();

    /// <summary>
    /// Gets or sets how Redshift reaches the files, such as <c>IAM_ROLE 'arn:aws:iam::123456789012:role/Loader'</c>;
    /// empty for none.
    /// </summary>
    public SqlClause Authorization { get; set; } = new();

    /// <summary>
    /// Gets or sets the options, in order, each with its argument, such as <c>FORMAT AS CSV</c> or <c>IGNOREHEADER 1</c>.
    /// </summary>
    public List<SqlClause> Options { get; set; } = [];

    /// <summary>
    /// Gets the S3 location's text, without its quotes; null when <see cref="Source"/> isn't one string.
    /// </summary>
    public string? SourceLocation => RedshiftText.StringValue(Source.Clause ?? string.Empty);

    /// <summary>
    /// Adds an option, such as <c>DELIMITER '|'</c>. Comments in it go to the option's comment.
    /// </summary>
    /// <param name="option">The option, with its argument.</param>
    public void AddOption(string option)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(option);
        Options.Add(RedshiftParsing.Option(option));
    }

    /// <summary>
    /// Gets the COPY, its table, source, authorization and each option on a line of its own.
    /// </summary>
    /// <returns>The COPY statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        var columns = RedshiftParsing.IsUsed(ColumnList) ? $" ({ColumnList.Clause})" : string.Empty;
        RedshiftParsing.AppendLine(sb, "COPY ", new SqlClause
        {
            Clause = TableName.Clause + columns,
            Comment = RedshiftParsing.Comments(TableName.Comment, ColumnList.Comment)
        });
        RedshiftParsing.AppendLine(sb, "FROM ", Source);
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
        var clone = (CopyBreakdown)base.Clone();
        clone.TableName = RedshiftParsing.Copy(TableName);
        clone.ColumnList = RedshiftParsing.Copy(ColumnList);
        clone.Source = RedshiftParsing.Copy(Source);
        clone.Authorization = RedshiftParsing.Copy(Authorization);
        clone.Options = Options.ConvertAll(RedshiftParsing.Copy);
        return clone;
    }

    /// <summary>
    /// Parses a Redshift COPY statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The statement's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static CopyBreakdown Parse(string sql) => RedshiftParsing.Parse<CopyBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a Redshift COPY statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out CopyBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a Redshift COPY statement. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out CopyBreakdown result, out string errorMessage)
        => RedshiftParsing.TryParse<CopyBreakdown>(
            sql, "COPY table [(columns)] FROM 's3://...' authorization [options]", Read, out result, out errorMessage);

    private static CopyBreakdown? Read(string statement)
    {
        var tokens = RedshiftText.Tokenize(statement);
        var from = tokens.FindIndex(token => token.Depth == 0 && token.Is("FROM"));
        if (!tokens[0].Is("COPY") || from < 2 || from + 1 >= tokens.Count || tokens[from + 1].Kind != RedshiftTokenKind.Quoted)
        {
            return null;
        }

        var copy = new CopyBreakdown();
        var tableEnd = tokens.FindIndex(1, token => token.Kind == RedshiftTokenKind.Open || token.Is("FROM"));
        if (tableEnd < 2) return null;

        RedshiftParsing.Fill(copy.TableName, statement[tokens[1].Start..tokens[tableEnd].Start], statement[..tokens[tableEnd].Start]);
        if (tableEnd < from)
        {
            var close = RedshiftText.ClosingIndex(tokens, tableEnd);
            if (close + 1 != from) return null;
            var columns = statement[tokens[tableEnd].End..tokens[close].Start];
            RedshiftParsing.Fill(copy.ColumnList, columns, statement[tokens[tableEnd].Start..tokens[from].Start]);
        }

        var source = tokens[from + 1];
        RedshiftParsing.Fill(copy.Source, statement[source.Start..source.End], statement[tokens[from].Start..source.End]);
        if (CommandOptions.Read(statement, tokens, from + 2, CommandOptions.CopyWords) is not { } options) return null;

        copy.Authorization = RedshiftParsing.Join(options.Authorization);
        copy.Options = options.Options.ConvertAll(RedshiftParsing.Option);
        return copy;
    }
}
