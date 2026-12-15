using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Utilities;
using SqlServerProcedureBreakdown = SqlTools.Breakdowns.SqlServer.ProcedureBreakdown;

namespace SqlTools.Breakdowns.Oracle;

/// <summary>
/// Represents an Oracle procedure call breakdown (#170): <c>CALL p(...)</c>, or SQL*Plus's <c>EXEC p(...)</c> and
/// <c>EXECUTE p(...)</c>. Arguments are given by position, by name with Oracle's <c>name =&gt; value</c>, or both.
/// Named arguments are kept in <see cref="SqlTools.Breakdowns.SqlServer.ProcedureBreakdown.Parameters"/> by their name, without a prefix.
/// </summary>
public class ProcedureBreakdown : SqlServerProcedureBreakdown
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant;


    // CALL name(arguments), the name possibly quoted or qualified; EXEC may leave out the brackets.
    private static readonly Regex CallPattern = new(
        @"^\s*(?<keyword>EXECUTE|EXEC|CALL)\s+(?<name>(?:""[^""]*""|[^\s(""])+)\s*(?:\((?<arguments>.*)\))?\s*$",
        Options, RegexDefaults.MatchTimeout);

    private static readonly Regex NamedArgument = new(
        @"^(?<name>""[^""]+""|[a-zA-Z_][\w$#]*)\s*=>\s*(?<value>.*)$",
        Options, RegexDefaults.MatchTimeout);

    /// <summary>
    /// Initializes a new instance of the <see cref="ProcedureBreakdown"/> class.
    /// </summary>
    public ProcedureBreakdown() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProcedureBreakdown"/> class.
    /// </summary>
    /// <param name="procedureName">The procedure name, such as <c>hr.pkg_payroll.raise_salary</c>.</param>
    public ProcedureBreakdown(string procedureName) : base(procedureName)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProcedureBreakdown"/> class.
    /// </summary>
    /// <param name="procedureName">The procedure name.</param>
    /// <param name="parameters">The named arguments (name -> value expression).</param>
    public ProcedureBreakdown(string procedureName, Dictionary<string, string> parameters) : base(procedureName, parameters)
    {
    }

    /// <summary>
    /// Gets or sets the keyword the call is written with: <c>CALL</c> (the default), <c>EXEC</c> or <c>EXECUTE</c>.
    /// </summary>
    public string Keyword { get; set; } = "CALL";

    /// <summary>
    /// Adds a named argument to the call, written <c>name =&gt; value</c>.
    /// </summary>
    /// <param name="parameterName">The parameter name, with or without a leading @ or :.</param>
    /// <param name="valueExpression">The value expression or literal.</param>
    public new void AddParameter(string parameterName, string valueExpression)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parameterName);
        Parameters[parameterName.TrimStart('@', ':')] = valueExpression;
    }

    /// <summary>
    /// Gets the SQL breakdown as a string for Oracle: the keyword, the name, and the arguments in brackets,
    /// positional ones first, then the named ones with <c>=&gt;</c>.
    /// </summary>
    /// <returns>The CALL, EXEC or EXECUTE statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var arguments = new List<string>(PositionalParameters);
        arguments.AddRange(Parameters.Select(parameter => $"{parameter.Key.TrimStart('@', ':')} => {parameter.Value}"));
        return $"{Keyword} {ProcedureName.Clause}({string.Join(", ", arguments)})";
    }

    #region Parse Methods

    /// <summary>
    /// Parses an Oracle CALL, EXEC or EXECUTE statement into a ProcedureBreakdown object.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>A ProcedureBreakdown object representing the parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new ProcedureBreakdown Parse(string sql)
        => OracleParsing.Parse<ProcedureBreakdown>(sql, "procedure call", TryParse);

    /// <summary>
    /// Attempts to parse an Oracle CALL, EXEC or EXECUTE statement into a ProcedureBreakdown object.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed ProcedureBreakdown if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out ProcedureBreakdown result)
        => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse an Oracle CALL, EXEC or EXECUTE statement into a ProcedureBreakdown object.
    /// A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed ProcedureBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out ProcedureBreakdown result, out string errorMessage)
        => OracleParsing.TryParse<ProcedureBreakdown>(sql, @"^\s*(EXEC|EXECUTE|CALL)\b", "EXEC, EXECUTE or CALL", ReadProcedure, out result, out errorMessage);

    private static bool ReadProcedure(string sql, out ProcedureBreakdown? result, out string errorMessage)
    {
        result = null;
        var call = CallPattern.Match(sql);
        if (!call.Success)
        {
            errorMessage = "Could not parse procedure call. Expected format: CALL procedureName(value, name => value, ...)";
            return false;
        }

        var (named, positional) = ReadArguments(call.Groups["arguments"].Value);
        result = new ProcedureBreakdown(call.Groups["name"].Value, named)
        {
            Keyword = call.Groups["keyword"].Value.ToUpperInvariant(),
            PositionalParameters = positional
        };
        errorMessage = string.Empty;
        return true;
    }

    /// <summary>
    /// Reads a call's arguments, split at top-level commas: named ones (<c>name =&gt; value</c>) by name, and
    /// those given by position in order, so the call is written back as it was.
    /// </summary>
    private static (Dictionary<string, string> Named, List<string> Positional) ReadArguments(string text)
    {
        var named = new Dictionary<string, string>();
        var positional = new List<string>();
        foreach (var argument in TopLevelSql.Split(text, ','))
        {
            var match = NamedArgument.Match(argument);
            if (match.Success)
            {
                named[match.Groups["name"].Value] = match.Groups["value"].Value.Trim();
            }
            else if (argument.Length > 0)
            {
                positional.Add(argument);
            }
        }

        return (named, positional);
    }

    #endregion
}
