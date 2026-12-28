using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Lexing;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.SqlAnywhere;
using SqlServerProcedureBreakdown = SqlTools.Breakdowns.SqlServer.ProcedureBreakdown;

namespace SqlTools.Breakdowns.SqlAnywhere;

/// <summary>
/// Represents a SQL Anywhere procedure call (#184): Watcom SQL's
/// <c>CALL [variable =] procedure [(arguments)]</c>, or Transact-SQL's
/// <c>EXEC[UTE] [@status =] procedure [arguments] [WITH RECOMPILE]</c>. Arguments given by name, as in
/// <c>month = 12</c> or <c>@month = 12</c>, are in <c>Parameters</c>, and those given by position in
/// <c>PositionalParameters</c>, each as written. It's written back the way it was read.
/// </summary>
public class ProcedureBreakdown : SqlServerProcedureBreakdown
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => SaText.Rules;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProcedureBreakdown"/> class: a CALL.
    /// </summary>
    public ProcedureBreakdown() : base()
    {
        IsCall = true;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProcedureBreakdown"/> class: a CALL.
    /// </summary>
    /// <param name="procedureName">The procedure's name, such as <c>dba.close_month</c>.</param>
    public ProcedureBreakdown(string procedureName) : this()
    {
        SaParsing.Fill(ProcedureName, procedureName);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the call is Watcom SQL's <c>CALL</c>, rather than Transact-SQL's
    /// <c>EXEC</c>. It's true for a call made in code.
    /// </summary>
    public bool IsCall { get; set; }

    /// <summary>
    /// Gets or sets the variable the procedure's return value goes to, as in <c>CALL r = p()</c> or
    /// <c>EXEC @status = p</c>; null for none.
    /// </summary>
    public string? ReturnStatusVariable { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether an EXEC ends with <c>WITH RECOMPILE</c>.
    /// </summary>
    public bool IsRecompiled { get; set; }

    /// <summary>
    /// Gets the call, below its comments: a CALL on one line, with its arguments in brackets, or an EXEC with the
    /// arguments by position, then those by name, one per line.
    /// </summary>
    /// <returns>The CALL or EXEC statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrEmpty(ProcedureName.Comment)) sb.AppendLine(ProcedureName.Comment);
        sb.Append(IsCall ? "CALL " : "EXEC ");
        if (!string.IsNullOrEmpty(ReturnStatusVariable)) sb.Append(ReturnStatusVariable).Append(" = ");
        sb.Append(ProcedureName.Clause);

        var arguments = PositionalParameters.Concat(Parameters.Select(parameter => $"{parameter.Key} = {parameter.Value}")).ToList();
        if (IsCall)
        {
            return sb.Append('(').Append(string.Join(", ", arguments)).Append(')').ToString();
        }

        if (arguments.Count > 0)
        {
            sb.AppendLine();
            sb.Append(string.Join($",{Environment.NewLine}", arguments.Select(argument => SaParsing.Margin + argument)));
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
        clone.ProcedureName = SaParsing.Copy(ProcedureName);
        clone.Parameters = new Dictionary<string, string>(Parameters, Parameters.Comparer);
        clone.PositionalParameters = [.. PositionalParameters];
        return clone;
    }

    /// <summary>
    /// Parses a SQL Anywhere CALL or EXEC statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="syntax">The dialect it's written in: Watcom SQL, the default, or Transact-SQL, which EXEC needs.</param>
    /// <returns>The call's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static ProcedureBreakdown Parse(string sql, SqlAnywhereSyntax syntax = SqlAnywhereSyntax.Watcom)
        => SaParsing.Parse<ProcedureBreakdown>(sql, syntax, TryParse);

    /// <summary>
    /// Attempts to parse a SQL Anywhere CALL statement written in Watcom SQL.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The call's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out ProcedureBreakdown result) => TryParse(sql, SqlAnywhereSyntax.Watcom, out result, out _);

    /// <summary>
    /// Attempts to parse a SQL Anywhere CALL statement written in Watcom SQL.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The call's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out ProcedureBreakdown result, out string errorMessage)
        => TryParse(sql, SqlAnywhereSyntax.Watcom, out result, out errorMessage);

    /// <summary>
    /// Attempts to parse a SQL Anywhere CALL statement, or in Transact-SQL an EXEC. An EXEC of a string, as in
    /// <c>EXEC ('...')</c>, and Watcom SQL's <c>EXECUTE IMMEDIATE</c> aren't calls of a procedure, so they aren't read.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="syntax">The dialect it's written in.</param>
    /// <param name="result">The call's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, SqlAnywhereSyntax syntax, out ProcedureBreakdown result, out string errorMessage)
        => SaParsing.TryParse<ProcedureBreakdown>(
            sql, syntax, "CALL [variable =] procedure([name =] value, ...), or EXEC [@status =] procedure [@name =] value, ...", Read, out result, out errorMessage);

    private static ProcedureBreakdown? Read(string statement)
    {
        var tokens = SaText.Tokenize(statement);
        var isCall = tokens[0].Is("CALL");
        if (!isCall && (!tokens[0].IsAny("EXEC", "EXECUTE") || SaText.At(tokens, 1).Is("IMMEDIATE"))) return null;

        var call = new ProcedureBreakdown { IsCall = isCall };
        var at = 1;
        var target = SaText.At(tokens, at);
        if ((target.Kind is RegexTokenKind.Variable or RegexTokenKind.Host || (isCall && target.Kind == RegexTokenKind.Word)) && SaText.At(tokens, at + 1).Text == "=")
        {
            call.ReturnStatusVariable = statement[tokens[at].Start..tokens[at].End];
            at += 2;
        }

        // The name: words, quoted names and dots, as in owner.proc or db..proc.
        var nameEnd = at;
        while (nameEnd < tokens.Count && IsNamePart(tokens, nameEnd, at)) nameEnd++;
        if (nameEnd == at) return null;

        SaParsing.Fill(call.ProcedureName, statement[tokens[at].Start..tokens[nameEnd - 1].End], statement[..tokens[at].Start]);
        if (isCall)
        {
            if (nameEnd == tokens.Count) return call;
            if (tokens[nameEnd].Kind != RegexTokenKind.Open || SaText.ClosingIndex(tokens, nameEnd) != tokens.Count - 1) return null;
            return ReadArguments(call, statement, tokens, nameEnd + 1, tokens.Count - 1) ? call : null;
        }

        var end = tokens.Count;
        if (end - nameEnd >= 2 && tokens[^2].Is("WITH") && tokens[^1].Is("RECOMPILE"))
        {
            call.IsRecompiled = true;
            end -= 2;
        }

        return ReadArguments(call, statement, tokens, nameEnd, end) ? call : null;
    }

    // Each argument, split at the commas of its depth: name = value is by name, and anything else by position.
    private static bool ReadArguments(ProcedureBreakdown call, string statement, List<RegexToken> tokens, int start, int end)
    {
        if (start == end) return true;

        var depth = tokens[start].Depth;
        var from = start;
        for (var k = start; k <= end; k++)
        {
            if (k < end && !(tokens[k].Kind == RegexTokenKind.Comma && tokens[k].Depth == depth)) continue;
            if (k == from) return false;

            var argument = SaText.WithoutComments(statement[tokens[from].Start..tokens[k - 1].End], out _);
            var isNamed = (tokens[from].Kind == RegexTokenKind.Variable || (call.IsCall && tokens[from].Kind == RegexTokenKind.Word))
                && k - from > 2 && tokens[from + 1].Text == "=";
            if (isNamed)
            {
                call.Parameters[statement[tokens[from].Start..tokens[from].End]] =
                    SaText.WithoutComments(statement[tokens[from + 2].Start..tokens[k - 1].End], out _);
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
}
