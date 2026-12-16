using System.Collections;
using System.Text;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.SqlServer;

namespace SqlTools.Breakdowns.SqlServer;

/// <summary>
/// Represents a SQL Server stored procedure call breakdown with procedure name and parameters.
/// </summary>
public class ProcedureBreakdown : SqlBreakdownBase
{
    protected readonly StatementParser Parser;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProcedureBreakdown"/> class.
    /// </summary>
    public ProcedureBreakdown()
    {
        Parser = new StatementParser();
        ProcedureName = new SqlClause();
        Parameters = [];
        PositionalParameters = [];
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProcedureBreakdown"/> class.
    /// </summary>
    /// <param name="procedureName">The stored procedure name.</param>
    public ProcedureBreakdown(string procedureName) : this()
    {
        var cleanName = Parser.ExtractSqlComments(procedureName, out var nameComments);
        ProcedureName.Clause = cleanName.Trim();
        ProcedureName.Comment = SqlUtils.JoinComments(nameComments);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProcedureBreakdown"/> class.
    /// </summary>
    /// <param name="procedureName">The stored procedure name.</param>
    /// <param name="parameters">The parameters dictionary (parameter name -> value expression).</param>
    public ProcedureBreakdown(string procedureName, Dictionary<string, string> parameters) : this(procedureName)
    {
        Parameters = parameters ?? [];
    }

    /// <summary>
    /// Gets or sets the stored procedure name.
    /// </summary>
    public SqlClause ProcedureName { get; set; }

    /// <summary>
    /// Gets or sets the parameters dictionary (parameter name -> value expression).
    /// </summary>
    public Dictionary<string, string> Parameters { get; set; }

    /// <summary>
    /// Gets or sets the arguments given by position rather than by name, in order, as in
    /// <c>EXEC dbo.P 1, 2</c>. They are written before the named ones (#142).
    /// </summary>
    public List<string> PositionalParameters { get; set; }

    /// <summary>
    /// Gets a value indicating whether parameters are being used.
    /// </summary>
#pragma warning disable S2325 // Methods and properties that don't access instance data should be static
    public bool IsUsingParameters => Parameters.Count > 0 || PositionalParameters.Count > 0;
#pragma warning restore S2325

    /// <summary>
    /// Adds a parameter to the stored procedure call.
    /// </summary>
    /// <param name="parameterName">The parameter name (with or without @).</param>
    /// <param name="valueExpression">The value expression or literal.</param>
#pragma warning disable S2325 // Methods and properties that don't access instance data should be static
    public void AddParameter(string parameterName, string valueExpression)
#pragma warning restore S2325
    {
        if (string.IsNullOrWhiteSpace(parameterName))
        {
            throw new ArgumentNullException(nameof(parameterName));
        }

        // Ensure parameter name starts with @
        if (!parameterName.StartsWith('@'))
        {
            parameterName = "@" + parameterName;
        }

        Parameters[parameterName] = valueExpression;
    }

    /// <summary>
    /// Gets the SQL breakdown as a string.
    /// </summary>
    /// <returns>The EXECUTE/EXEC SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();

        sb.Append("EXEC ");
        sb.Append(ProcedureName.Clause);

        if (IsUsingParameters)
        {
            sb.AppendLine();
            var paramList = PositionalParameters.Select(value => $"    {value}").ToList();
            foreach (var param in Parameters)
            {
                paramList.Add($"    {param.Key} = {param.Value}");
            }
            sb.Append(string.Join($",{Environment.NewLine}", paramList));
        }

        return sb.ToString();
    }

    #region Parse Methods

    /// <summary>
    /// Parses an EXEC/EXECUTE SQL statement into a ProcedureBreakdown object.
    /// </summary>
    /// <param name="sql">The EXEC/EXECUTE SQL statement to parse.</param>
    /// <returns>A ProcedureBreakdown object representing the parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static ProcedureBreakdown Parse(string sql)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            throw new ArgumentNullException(nameof(sql), "SQL statement cannot be null or empty.");
        }

        if (!TryParse(sql, out var result, out var error))
        {
            throw new FormatException($"Failed to parse EXEC statement: {error}");
        }

        return result;
    }

    /// <summary>
    /// Attempts to parse an EXEC/EXECUTE SQL statement into a ProcedureBreakdown object.
    /// </summary>
    /// <param name="sql">The EXEC/EXECUTE SQL statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed ProcedureBreakdown if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out ProcedureBreakdown result)
        => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse an EXEC/EXECUTE SQL statement into a ProcedureBreakdown object.
    /// </summary>
    /// <param name="sql">The EXEC/EXECUTE SQL statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed ProcedureBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out ProcedureBreakdown result, out string errorMessage)
    {
        result = null!;
        errorMessage = null!;

        try
        {
            if (!ParsePreparation.TryRunPrelude(
                    sql, new StatementParser(), @"^\s*(EXEC|EXECUTE)\b", "EXEC or EXECUTE",
                    out sql, out var setupClauses, out var finishClauses, out errorMessage))
            {
                return false;
            }

            // Parse EXEC statement - match procedure name and parameters
            // Pattern: EXEC[UTE] procedureName [@param = value, ...]
            var execMatch = Regex.Match(sql,
                @"(?:EXEC|EXECUTE)\s+([^\s@,]+)(?:\s+(.*))?$",
                RegexOptions.IgnoreCase | RegexOptions.Singleline, SqlTools.SqlBreakdown.Utilities.RegexDefaults.MatchTimeout);

            if (!execMatch.Success)
            {
                errorMessage = "Could not parse EXEC statement. Expected format: EXEC procedureName [@param = value, ...]";
                return false;
            }

            var procedureName = execMatch.Groups[1].Value.Trim();
            var parametersText = execMatch.Groups.Count > 2 ? execMatch.Groups[2].Value.Trim() : string.Empty;

            // #142: split at top-level commas, so a comma in a quoted value or a call stays in it,
            // and keep the arguments given by position as well as those given by name.
            var parameters = new Dictionary<string, string>();
            var positional = new List<string>();
            foreach (var argument in SqlTools.SqlBreakdown.Utilities.TopLevelSql.Split(parametersText, ','))
            {
                var named = Regex.Match(argument, @"^(@\w+)\s*=\s*(.*)$",
                    RegexOptions.Singleline, SqlTools.SqlBreakdown.Utilities.RegexDefaults.MatchTimeout);
                if (named.Success)
                {
                    parameters[named.Groups[1].Value] = named.Groups[2].Value.Trim();
                }
                else if (argument.Length > 0)
                {
                    positional.Add(argument);
                }
            }

            result = new ProcedureBreakdown(procedureName, parameters)
            {
                PositionalParameters = positional,
                SetupClauses = setupClauses,
                FinishClauses = finishClauses
            };

            return true;
        }
        catch (Exception ex)
        {
            errorMessage = $"Unexpected error during parsing: {ex.Message}";
            return false;
        }
    }

    #endregion
}
