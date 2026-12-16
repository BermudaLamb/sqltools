using System.Text;
using SqlTools.Breakdowns.MySql;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Utilities;
using StatementParser = SqlTools.Statements.MariaDb.StatementParser;

namespace SqlTools.Breakdowns.MariaDb;

/// <summary>
/// What the MariaDB breakdowns share (#179): MySQL's parsing with MariaDB's parser, and the clauses that INSERT,
/// UPDATE and DELETE have in MariaDB only.
/// </summary>
internal static class MariaDbParsing
{
    internal static readonly StatementParser Parser = new();

    /// <summary>Reads a statement that starts with <paramref name="keyword"/>, by MariaDB's rules for comments and strings.</summary>
    internal static bool TryRead<T>(string sql, string keyword, MySqlParsing.Reader<T> read, out T result, out string errorMessage)
        where T : SqlBreakdownBase
        => MySqlParsing.TryParse<T>(sql, keyword, read, out result, out errorMessage, Parser);

    /// <summary>Puts <paramref name="text"/> in <paramref name="clause"/>, and its comments in the clause's comment.</summary>
    internal static void Fill(ISqlClause clause, string text) => MySqlParsing.Fill(clause, text, Parser);

    /// <summary>Whether <paramref name="clause"/> has text.</summary>
    internal static bool IsUsed(SqlClause clause) => !string.IsNullOrWhiteSpace(clause.Clause);

    /// <summary><paramref name="sql"/> followed by its RETURNING, when there is one.</summary>
    internal static string WithReturning(string sql, SqlClause returning)
        => IsUsed(returning)
            ? new StringBuilder(sql).AppendLine("RETURNING ").AppendLine(SqlUtils.IndentBlock(returning.Clause, "     ", SqlTextRules.BackslashEscapes | SqlTextRules.HashComments)).ToString()
            : sql;

    /// <summary>The table followed by its FOR PORTION OF, as one clause to write.</summary>
    internal static SqlClause WithPortion(SqlClause table, SqlClause portion)
        => new() { Clause = $"{table.Clause} FOR PORTION OF {portion.Clause}", Comment = table.Comment };
}
