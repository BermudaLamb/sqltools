using PostgreSqlStatementParser = SqlTools.Statements.PostgreSql.StatementParser;

namespace SqlTools.Statements.Redshift;

/// <summary>
/// Reads the clauses, comments and parameters of Redshift SQL (#182). Redshift is built on PostgreSQL 8, so this is
/// PostgreSQL's parser: double-quoted names, <c>$1</c> parameters, and LIMIT and OFFSET paging. Its strings are
/// PostgreSQL 8's, in which a backslash escapes the character after it. A <c>CREATE PROCEDURE</c> is one statement,
/// its body and the SELECTs in it included.
/// </summary>
public class StatementParser : PostgreSqlStatementParser
{
    /// <summary>
    /// Redshift's strings have backslash escapes, such as <c>'it\'s'</c>.
    /// </summary>
    protected override bool HasBackslashEscapes => true;

    /// <summary>
    /// Whether the SQL is a <c>CREATE [OR REPLACE] PROCEDURE</c>, whose body's SELECTs aren't the query.
    /// </summary>
    /// <param name="sql">The SQL, from its first code on.</param>
    /// <returns>True to leave the SQL whole.</returns>
    protected override bool IsWholeStatement(string sql)
        => RedshiftText.Tokenize(sql) is [var create, .. var rest]
            && create.Is("CREATE")
            && rest.SkipWhile(token => token.IsAny("OR", "REPLACE")).FirstOrDefault().Is("PROCEDURE");
}
