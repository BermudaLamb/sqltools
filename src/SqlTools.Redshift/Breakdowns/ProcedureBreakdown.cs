using System.Text;
using SqlTools.Statements.Redshift;
using SqlServerProcedureBreakdown = SqlTools.Breakdowns.SqlServer.ProcedureBreakdown;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Breakdowns.Redshift;

/// <summary>
/// Represents a Redshift procedure call (#182): <c>CALL procedure(arguments)</c>. Arguments go by position, so they're
/// in <c>PositionalParameters</c>. Only IN and INOUT arguments are passed: OUT ones are left out.
/// </summary>
public class ProcedureBreakdown : SqlServerProcedureBreakdown
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => RedshiftText.Rules;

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
        RedshiftParsing.Fill(ProcedureName, procedureName);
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
    /// Creates a deep clone of this call.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (ProcedureBreakdown)base.Clone();
        clone.ProcedureName = RedshiftParsing.Copy(ProcedureName);
        clone.Parameters = new Dictionary<string, string>(Parameters, Parameters.Comparer);
        clone.PositionalParameters = [.. PositionalParameters];
        return clone;
    }

    /// <summary>
    /// Parses a Redshift CALL statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The call's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new ProcedureBreakdown Parse(string sql) => RedshiftParsing.Parse<ProcedureBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a Redshift CALL statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The call's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out ProcedureBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a Redshift CALL statement. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The call's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out ProcedureBreakdown result, out string errorMessage)
        => RedshiftParsing.TryParse<ProcedureBreakdown>(sql, "CALL procedure(arguments)", Read, out result, out errorMessage);

    private static ProcedureBreakdown? Read(string statement)
    {
        var tokens = RedshiftText.Tokenize(statement);
        var open = tokens.FindIndex(token => token.Kind == RedshiftTokenKind.Open);
        if (!tokens[0].Is("CALL") || open < 2 || RedshiftText.ClosingIndex(tokens, open) != tokens.Count - 1) return null;

        var call = new ProcedureBreakdown();
        RedshiftParsing.Fill(call.ProcedureName, statement[tokens[1].Start..tokens[open].Start], statement);
        if (open == tokens.Count - 2) return call;

        var start = tokens[open].End;
        foreach (var end in tokens.Skip(open + 1).Where(token => IsArgumentEnd(token, tokens[open].Depth)))
        {
            call.PositionalParameters.Add(RedshiftText.WithoutComments(statement[start..end.Start], out _));
            start = end.End;
        }

        return call.PositionalParameters.Contains(string.Empty) ? null : call;
    }

    // A comma directly in the CALL's brackets, which are at the given depth, or the bracket that closes them.
    private static bool IsArgumentEnd(RedshiftToken token, int depth)
        => (token.Kind == RedshiftTokenKind.Comma && token.Depth == depth + 1)
            || (token.Kind == RedshiftTokenKind.Close && token.Depth == depth);
}
