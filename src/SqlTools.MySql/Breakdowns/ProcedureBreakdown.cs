using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.MySql;
using SqlServerProcedureBreakdown = SqlTools.Breakdowns.SqlServer.ProcedureBreakdown;

namespace SqlTools.Breakdowns.MySql;

/// <summary>
/// Represents a MySQL procedure call (#178): <c>CALL name[(arguments)]</c>. MySQL's arguments are given by position
/// only, so they're kept in order in <see cref="SqlTools.Breakdowns.SqlServer.ProcedureBreakdown.PositionalParameters"/>;
/// an <c>OUT</c> argument is usually a user variable, such as <c>@total</c>.
/// </summary>
public class ProcedureBreakdown : SqlServerProcedureBreakdown
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => SqlTextRules.BackslashEscapes | SqlTextRules.HashComments;

    // CALL name(arguments): the name may be in backticks and qualified; the brackets may be left out.
    private static readonly Regex Call = new(
        @"^\s*CALL\s+(?<name>(?:`(?:[^`]|``)*`|[^\s(`])+)\s*(?:\((?<arguments>.*)\))?\s*$",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant, RegexDefaults.MatchTimeout);

    /// <summary>
    /// Initializes a new instance of the <see cref="ProcedureBreakdown"/> class.
    /// </summary>
    public ProcedureBreakdown() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProcedureBreakdown"/> class.
    /// </summary>
    /// <param name="procedureName">The procedure name, such as <c>sales.close_month</c>.</param>
    public ProcedureBreakdown(string procedureName) : base(procedureName)
    {
    }

    /// <summary>
    /// Adds an argument after the others.
    /// </summary>
    /// <param name="valueExpression">The value expression or literal, such as <c>2024</c>, <c>?</c> or <c>@total</c>.</param>
    public void AddArgument(string valueExpression)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(valueExpression);
        PositionalParameters.Add(valueExpression);
    }

    /// <summary>
    /// Gets the CALL for MySQL: the name and the arguments in brackets, in order. MySQL has no named arguments, so
    /// any in <see cref="SqlTools.Breakdowns.SqlServer.ProcedureBreakdown.Parameters"/> follow by their value.
    /// </summary>
    /// <returns>The CALL statement.</returns>
    protected override string GetSqlBreakdown()
        => $"CALL {ProcedureName.Clause}({string.Join(", ", PositionalParameters.Concat(Parameters.Values))})";

    #region Parse Methods

    /// <summary>
    /// Parses a MySQL CALL statement into a ProcedureBreakdown object.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>A ProcedureBreakdown object representing the parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new ProcedureBreakdown Parse(string sql)
        => MySqlParsing.Parse<ProcedureBreakdown>(sql, "procedure call", TryParse);

    /// <summary>
    /// Attempts to parse a MySQL CALL statement into a ProcedureBreakdown object.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed ProcedureBreakdown if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out ProcedureBreakdown result)
        => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a MySQL CALL statement into a ProcedureBreakdown object. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed ProcedureBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out ProcedureBreakdown result, out string errorMessage)
        => MySqlParsing.TryParse<ProcedureBreakdown>(sql, "CALL", Read, out result, out errorMessage);

    private static bool Read(string sql, out ProcedureBreakdown? result, out string errorMessage)
        => TryReadCall(sql, new StatementParser(), out result, out errorMessage);

    /// <summary>Reads a CALL into a new <typeparamref name="T"/>, leaving out the comments <paramref name="parser"/> reads as comments.</summary>
    internal static bool TryReadCall<T>(string sql, StatementParser parser, out T? result, out string errorMessage)
        where T : ProcedureBreakdown, new()
    {
        result = null;
        var call = Call.Match(sql);
        if (!call.Success)
        {
            errorMessage = "Could not parse procedure call. Expected format: CALL procedureName(value, ...)";
            return false;
        }

        result = new T
        {
            ProcedureName = new ProcedureBreakdown(call.Groups["name"].Value).ProcedureName,
            PositionalParameters = MySqlText.SplitAtCommas(parser.RemoveSqlComments(call.Groups["arguments"].Value).Trim())
        };
        errorMessage = string.Empty;
        return true;
    }

    #endregion
}
