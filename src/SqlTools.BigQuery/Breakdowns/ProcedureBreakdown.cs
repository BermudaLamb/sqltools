using System.Text;
using SqlTools.Statements.BigQuery;
using SqlServerProcedureBreakdown = SqlTools.Breakdowns.SqlServer.ProcedureBreakdown;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Breakdowns.BigQuery;

/// <summary>
/// Represents a BigQuery procedure call (#181): <c>CALL procedure(arguments)</c>. Arguments go by position, so they're
/// in <c>PositionalParameters</c>; an OUT argument is a variable's name.
/// </summary>
public class ProcedureBreakdown : SqlServerProcedureBreakdown
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => SqlTextRules.BackslashEscapes | SqlTextRules.HashComments;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProcedureBreakdown"/> class.
    /// </summary>
    public ProcedureBreakdown() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProcedureBreakdown"/> class.
    /// </summary>
    /// <param name="procedureName">The procedure's name, such as <c>sales.close_month</c>.</param>
    public ProcedureBreakdown(string procedureName) : base()
    {
        BigQueryParsing.Fill(ProcedureName, procedureName);
    }

    /// <summary>
    /// Gets the CALL, below its comments. Arguments added by name follow the others, as their values.
    /// </summary>
    /// <returns>The CALL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrEmpty(ProcedureName.Comment)) sb.AppendLine(ProcedureName.Comment);
        return sb.Append("CALL ").Append(ProcedureName.Clause)
            .Append('(').AppendJoin(", ", PositionalParameters.Concat(Parameters.Values)).Append(')')
            .ToString();
    }

    /// <summary>
    /// Parses a BigQuery CALL statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The call's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new ProcedureBreakdown Parse(string sql) => BigQueryParsing.Parse<ProcedureBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a BigQuery CALL statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The call's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out ProcedureBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a BigQuery CALL statement. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The call's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out ProcedureBreakdown result, out string errorMessage)
        => BigQueryParsing.TryParse<ProcedureBreakdown>(sql, "CALL procedure(arguments)", Read, out result, out errorMessage);

    private static ProcedureBreakdown? Read(string statement)
    {
        var tokens = BigQueryText.Tokenize(statement);
        var open = tokens.FindIndex(token => token.Kind == BigQueryTokenKind.Open);
        if (!tokens[0].Is("CALL") || open < 2 || BigQueryText.ClosingIndex(tokens, open) != tokens.Count - 1) return null;

        var call = new ProcedureBreakdown();
        BigQueryParsing.Fill(call.ProcedureName, statement[tokens[1].Start..tokens[open].Start], statement);
        if (open == tokens.Count - 2) return call;

        var start = tokens[open].End;
        foreach (var end in tokens.Skip(open + 1).Where(token => IsArgumentEnd(token, tokens[open].Depth)))
        {
            call.PositionalParameters.Add(BigQueryText.WithoutComments(statement[start..end.Start], out _));
            start = end.End;
        }

        return call.PositionalParameters.Contains(string.Empty) ? null : call;
    }

    // A comma directly in the CALL's brackets, which are at the given depth, or the bracket that closes them.
    private static bool IsArgumentEnd(BigQueryToken token, int depth)
        => (token.Kind == BigQueryTokenKind.Comma && token.Depth == depth + 1)
            || (token.Kind == BigQueryTokenKind.Close && token.Depth == depth);
}
