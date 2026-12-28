using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Lexing;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.SapAse;
using SqlServerProcedureBreakdown = SqlTools.Breakdowns.SqlServer.ProcedureBreakdown;

namespace SqlTools.Breakdowns.SapAse;

/// <summary>
/// Represents a SAP ASE procedure call (#183):
/// <c>EXEC[UTE] [@status =] procedure [arguments] [WITH RECOMPILE]</c>. Arguments given by name, as in
/// <c>@id = 5</c>, are in <c>Parameters</c>, and those given by position in <c>PositionalParameters</c>, each as
/// written, with its <c>OUTPUT</c> when it has one.
/// </summary>
public class ProcedureBreakdown : SqlServerProcedureBreakdown
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => AseText.Rules;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProcedureBreakdown"/> class.
    /// </summary>
    public ProcedureBreakdown() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProcedureBreakdown"/> class.
    /// </summary>
    /// <param name="procedureName">The procedure's name, such as <c>dbo.close_month</c>.</param>
    public ProcedureBreakdown(string procedureName) : base()
    {
        AseParsing.Fill(ProcedureName, procedureName);
    }

    /// <summary>
    /// Gets or sets the variable the procedure's return status goes to, as in <c>EXEC @status = p</c>; null for none.
    /// </summary>
    public string? ReturnStatusVariable { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the call ends with <c>WITH RECOMPILE</c>.
    /// </summary>
    public bool IsRecompiled { get; set; }

    /// <summary>
    /// Gets the EXEC, below its comments: the arguments by position, then those by name, one per line.
    /// </summary>
    /// <returns>The EXEC statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrEmpty(ProcedureName.Comment)) sb.AppendLine(ProcedureName.Comment);
        sb.Append("EXEC ");
        if (!string.IsNullOrEmpty(ReturnStatusVariable)) sb.Append(ReturnStatusVariable).Append(" = ");
        sb.Append(ProcedureName.Clause);

        var arguments = PositionalParameters.Concat(Parameters.Select(parameter => $"{parameter.Key} = {parameter.Value}")).ToList();
        if (arguments.Count > 0)
        {
            sb.AppendLine();
            sb.Append(string.Join($",{Environment.NewLine}", arguments.Select(argument => AseParsing.Margin + argument)));
        }

        if (IsRecompiled) sb.AppendLine().Append("WITH RECOMPILE");
        return sb.ToString();
    }

    /// <summary>
    /// Creates a deep clone of this call.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (ProcedureBreakdown)base.Clone();
        clone.ProcedureName = AseParsing.Copy(ProcedureName);
        clone.Parameters = new Dictionary<string, string>(Parameters, Parameters.Comparer);
        clone.PositionalParameters = [.. PositionalParameters];
        return clone;
    }

    /// <summary>
    /// Parses a SAP ASE EXEC statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The call's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new ProcedureBreakdown Parse(string sql) => AseParsing.Parse<ProcedureBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a SAP ASE EXEC statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The call's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out ProcedureBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a SAP ASE EXEC statement. An EXEC of a string, as in <c>EXEC ('...')</c>, isn't a call of a
    /// procedure, so it isn't read.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The call's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out ProcedureBreakdown result, out string errorMessage)
        => AseParsing.TryParse<ProcedureBreakdown>(
            sql, "EXEC [@status =] procedure [@name =] value, ... [WITH RECOMPILE]", Read, out result, out errorMessage);

    private static ProcedureBreakdown? Read(string statement)
    {
        var tokens = AseText.Tokenize(statement);
        if (!tokens[0].IsAny("EXEC", "EXECUTE")) return null;

        var call = new ProcedureBreakdown();
        var at = 1;
        if (At(tokens, at).Kind == RegexTokenKind.Variable && At(tokens, at + 1).Text == "=")
        {
            call.ReturnStatusVariable = statement[tokens[at].Start..tokens[at].End];
            at += 2;
        }

        // The name: words, quoted names and dots, as in db.owner.proc or db..proc.
        var nameEnd = at;
        while (nameEnd < tokens.Count && IsNamePart(tokens, nameEnd, at)) nameEnd++;
        if (nameEnd == at) return null;

        var end = tokens.Count;
        if (end - nameEnd >= 2 && tokens[^2].Is("WITH") && tokens[^1].Is("RECOMPILE"))
        {
            call.IsRecompiled = true;
            end -= 2;
        }

        AseParsing.Fill(call.ProcedureName, statement[tokens[at].Start..tokens[nameEnd - 1].End], statement[..tokens[at].Start]);
        return ReadArguments(call, statement, tokens, nameEnd, end) ? call : null;
    }

    // Each argument, split at the commas outside brackets: @name = value is by name, and anything else by position.
    private static bool ReadArguments(ProcedureBreakdown call, string statement, List<RegexToken> tokens, int start, int end)
    {
        if (start == end) return true;

        var from = start;
        for (var k = start; k <= end; k++)
        {
            if (k < end && !(tokens[k].Kind == RegexTokenKind.Comma && tokens[k].Depth == 0)) continue;
            if (k == from) return false;

            var argument = AseText.WithoutComments(statement[tokens[from].Start..tokens[k - 1].End], out _);
            if (tokens[from].Kind == RegexTokenKind.Variable && k - from > 2 && tokens[from + 1].Text == "=")
            {
                call.Parameters[statement[tokens[from].Start..tokens[from].End]] =
                    AseText.WithoutComments(statement[tokens[from + 2].Start..tokens[k - 1].End], out _);
            }
            else
            {
                call.PositionalParameters.Add(argument);
            }

            from = k + 1;
        }

        return true;
    }

    // Part of the procedure's name: a word or quoted name, or a dot between them.
    private static bool IsNamePart(List<RegexToken> tokens, int k, int start)
    {
        var token = tokens[k];
        var previous = k > start ? tokens[k - 1] : default;
        var isAfterName = previous.Kind is RegexTokenKind.Word or RegexTokenKind.Member or RegexTokenKind.QuotedName;
        return token.Kind switch
        {
            RegexTokenKind.Word or RegexTokenKind.Member or RegexTokenKind.QuotedName => k == start || previous.Kind == RegexTokenKind.Dot,
            RegexTokenKind.Dot => isAfterName || previous.Kind == RegexTokenKind.Dot,
            _ => false,
        };
    }

    private static RegexToken At(List<RegexToken> tokens, int k) => k < tokens.Count ? tokens[k] : default;
}
