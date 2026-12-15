using SqlTools.SqlBreakdown.Classes;
using SqlTools.Statements.SqlServer;
using StatementParser = SqlTools.Statements.Oracle.StatementParser;

namespace SqlTools.Breakdowns.Oracle;

/// <summary>
/// The Parse and TryParse steps the Oracle INSERT, UPDATE, DELETE and procedure breakdowns share (#170):
/// the null check, the prelude that takes off setup and finish clauses, and turning a throw into a failed parse.
/// Each breakdown gives only the part that reads its own statement.
/// </summary>
internal static class OracleParsing
{
    private static readonly StatementParser Parser = new StatementParser();

    /// <summary>Reads a statement once the prelude has run.</summary>
    internal delegate bool BodyReader<T>(string sql, out T? result, out string errorMessage);

    /// <summary>A breakdown's own TryParse.</summary>
    internal delegate bool TryParser<T>(string sql, out T result, out string errorMessage);

    /// <summary>
    /// Runs a TryParse and throws when it fails.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    internal static T Parse<T>(string sql, string statement, TryParser<T> tryParse)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            throw new ArgumentNullException(nameof(sql), "SQL statement cannot be null or empty.");
        }

        if (!tryParse(sql, out var result, out var error))
        {
            throw new FormatException($"Failed to parse {statement}: {error}");
        }

        return result;
    }

    /// <summary>
    /// Runs the prelude, reads the statement with <paramref name="read"/>, and gives the result the setup and
    /// finish clauses. A closing semicolon is left out.
    /// </summary>
    internal static bool TryParse<T>(
        string sql,
        string prefixRegex,
        string prefixDescription,
        BodyReader<T> read,
        out T result,
        out string errorMessage)
        where T : SqlBreakdownBase
    {
        result = null!;

        try
        {
            if (!ParsePreparation.TryRunPrelude(
                    sql, Parser, prefixRegex, prefixDescription,
                    out var body, out var setupClauses, out var finishClauses, out errorMessage))
            {
                return false;
            }

            if (!read(body, out var parsed, out errorMessage) || parsed is null)
            {
                return false;
            }

            parsed.SetupClauses = setupClauses;
            parsed.FinishClauses = finishClauses;
            result = parsed;
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = $"Unexpected error during parsing: {ex.Message}";
            return false;
        }
    }
}
