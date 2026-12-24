namespace SqlTools.Breakdowns.SqlAnywhere;

/// <summary>
/// Which of SQL Anywhere's two dialects a statement or script is written in (#184). SQL Anywhere reads one SELECT
/// grammar in both, so a query's row limits, joins and functions are read the same way whichever is given; the
/// dialect decides the parameters, how a script is split, and how a block and a call are written.
/// </summary>
public enum SqlAnywhereSyntax
{
    /// <summary>
    /// Watcom SQL, SQL Anywhere's own: <c>?</c> and <c>:name</c> host variables, statements that end with a
    /// semicolon, <c>BEGIN ... END</c> blocks whose statements end with one too, <c>IF ... END IF</c> and
    /// <c>CALL</c>. The default.
    /// </summary>
    Watcom,

    /// <summary>
    /// Transact-SQL, as SAP ASE and SQL Server write it: <c>@name</c> variables and <c>?</c>, batches split at
    /// <c>go</c> lines with nothing needed between statements, and <c>EXEC</c>.
    /// </summary>
    TransactSql,
}

/// <summary>How a query's row count and offset are written (#184).</summary>
public enum SqlAnywhereRowLimit
{
    /// <summary><c>SELECT TOP n [START AT m]</c>, which every version runs. The default.</summary>
    Top,

    /// <summary><c>SELECT FIRST</c>: one row. Written so only when the count is 1 and there's no offset.</summary>
    First,

    /// <summary>
    /// <c>LIMIT n [OFFSET m]</c> after ORDER BY. SQL Anywhere reads LIMIT as a keyword only when the database's
    /// <c>reserved_keywords</c> option has it.
    /// </summary>
    Limit,
}
