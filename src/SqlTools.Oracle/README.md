# SqlTools.Oracle

An Oracle dialect-specific implementation of the QueryBreakdown SQL parsing and generation framework, for Oracle 12c and later. This project extends the core SQL Tools functionality with Oracle-native syntax support, including `:name` and `:1` bind parameters, double-quoted identifiers, 12c's `OFFSET ... FETCH` paging, anonymous PL/SQL blocks, procedure calls, and SQL*Plus scripts.

## Overview

SqlTools.Oracle extends the SQL Tools framework to provide Oracle-specific functionality while keeping the QueryBreakdown patterns used throughout the sql-utilities ecosystem. It's built on top of the SqlServer implementation and follows the same architectural patterns as the PostgreSQL and Snowflake dialect modules.

## Features

- **Bind Parameters**: `:name` and `:1` are found in queries and listed in `ParameterList`; text in strings, such as `'10:30'`, is not a parameter
- **Double-Quoted Identifiers**: Case-sensitive names such as `"Employee Id"` or `"select"` are names, not keywords
- **Paging**: 12c's `OFFSET n ROWS FETCH NEXT|FIRST m ROWS ONLY`, read into its own clauses and written back without needing ORDER BY
- **Strings**: `''` inside a string and `||` concatenation; script and block splitting also skip `q'[...]'` strings
- **DML**: INSERT, UPDATE (with a table alias) and DELETE (with or without FROM)
- **PL/SQL Blocks**: `[DECLARE ...] BEGIN ... [EXCEPTION ...] END;`, with the statements of the body broken down
- **Procedure Calls**: `CALL`, `EXEC` and `EXECUTE`, with positional and `name => value` arguments
- **Scripts**: Splitting on `;` and on SQL*Plus's `/` lines, but not inside strings, comments or blocks

## Installation

Add the package to your project:

```bash
dotnet add package SqlTools.Oracle
```

## Quick Start

### Basic Query Parsing

```csharp
using SqlTools.Breakdowns.Oracle;

var sql = "SELECT id, name FROM employees WHERE dept_id = :dept ORDER BY name OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY";
var query = QueryBreakdown.Parse(sql);

Console.WriteLine($"Select: {query.SelectClause.Clause}");   // id, name
Console.WriteLine($"From: {query.FromClause.Clause}");       // employees
Console.WriteLine($"Where: {query.WhereClause.Clause}");     // dept_id = :dept
Console.WriteLine($"Order by: {query.OrderByClause.Clause}"); // name
Console.WriteLine($"Offset: {query.OffsetClause.Clause}");   // 10
Console.WriteLine($"Fetch: {query.FetchClause.Clause}");     // 5

foreach (var parameter in query.ParameterList)
{
    Console.WriteLine(parameter.Name);                       // :dept
}
```

`QueryBreakdown.TryParse(sql, out var query, out var error)` returns false with the reason instead of throwing.

### Building Queries Programmatically

```csharp
var query = new QueryBreakdown("id, name", "employees", "dept_id = :dept", "name");
query.FetchClause.Clause = "10";
query.AddParameter("dept", 20);   // listed as :dept

Console.WriteLine(query.GetSql());
// SELECT
//      id, name
// FROM
//      employees
// WHERE
//      dept_id = :dept
// ORDER BY
//      name
// FETCH NEXT 10 ROWS ONLY
```

Expressions added with `AddSelectExpression`, `AddWhereExpression`, `AddGroupByExpression`, `AddOrderByExpression` and `AddHavingExpression` are written by the Oracle `CommandVisitor`: names in double quotes and parameters as `:name`.

## Paging

`OffsetClause` and `FetchClause` hold only the row counts. Parsing reads `OFFSET n ROW|ROWS` and `FETCH FIRST|NEXT m ROW|ROWS ONLY`; writing gives `OFFSET n ROWS FETCH NEXT m ROWS ONLY`. Oracle needs no ORDER BY for paging and allows FETCH on its own, so neither `ORDER BY` nor `OFFSET 0 ROWS` is added:

```csharp
var query = QueryBreakdown.Parse("SELECT id FROM employees FETCH FIRST 5 ROWS ONLY");
// query.GetSql() ends with: FETCH NEXT 5 ROWS ONLY
```

A column named `offset` or `fetch`, or `ROWNUM`, is just a column.

## INSERT, UPDATE and DELETE

```csharp
var insert = InsertBreakdown.Parse("INSERT INTO employees (id, name) VALUES (:id, 'O''Brien')");
// insert.TableName.Clause == "employees", insert.InsertIntoClause.Clause == "id, name"

var update = UpdateBreakdown.Parse("UPDATE employees e SET e.salary = e.salary * 1.1 WHERE e.dept_id = :dept");
// update.TableName.Clause == "employees e", update.SetClause.Clause, update.WhereClause.Clause

var delete = DeleteBreakdown.Parse("DELETE employees WHERE id = :id");
// delete.FromClause.Clause == "employees"; GetSql() writes it with DELETE FROM
```

## Procedure Calls

```csharp
var call = ProcedureBreakdown.Parse("EXEC hr.pkg_payroll.raise_salary(101, p_percent => 10)");
// call.Keyword == "EXEC", call.ProcedureName.Clause == "hr.pkg_payroll.raise_salary"
// call.PositionalParameters: 101; call.Parameters["p_percent"] == "10"

var archive = new ProcedureBreakdown("archive_orders");
archive.AddParameter("p_days", "30");
// archive.GetSql().Trim() == "CALL archive_orders(p_days => 30)"
```

## PL/SQL Blocks

```csharp
var block = BlockBreakdown.Parse(@"
DECLARE
  v_count NUMBER;
BEGIN
  SELECT COUNT(*) INTO v_count FROM employees WHERE dept_id = :dept;
  DBMS_OUTPUT.PUT_LINE(v_count);
EXCEPTION
  WHEN OTHERS THEN NULL;
END;");

// block.DeclareSection == "v_count NUMBER;"
// block.Statements[0] is a QueryBreakdown; block.Statements[1] a RawSqlBreakdown holding its text
// block.ExceptionSection == "WHEN OTHERS THEN NULL;"
```

`StatementBreakdown.Parse(statement)` breaks down any one statement by its first word, keeping anything it doesn't know as a `RawSqlBreakdown`.

## Scripts

```csharp
var collection = new QueryBreakdownCollection();
collection.ParseScript(@"
SELECT 1 FROM dual;
BEGIN
  NULL;
END;
/
CALL refresh_stats();");

// collection.Breakdowns: a QueryBreakdown, a BlockBreakdown and a ProcedureBreakdown
// collection.QueryBreakdowns: the QueryBreakdown
var script = collection.GetOracleScript();   // each statement ends with ;, and the block with a / line
```

`QueryBreakdownCollection.SplitStatements(script)` gives the statements' text. A stored PL/SQL unit (`CREATE PROCEDURE`, `FUNCTION`, `PACKAGE`, `TRIGGER`, `TYPE`) ends only at a `/` line, as in SQL*Plus.

## Architecture

- **QueryBreakdown**: SELECT parsing and generation
- **InsertBreakdown**, **UpdateBreakdown**, **DeleteBreakdown**, **ProcedureBreakdown**: SQL Server's breakdowns, read with Oracle's rules
- **BlockBreakdown**: Anonymous PL/SQL blocks
- **StatementBreakdown**: Breaks down one statement by its kind
- **QueryBreakdownCollection**: Scripts, split into statements
- **CommandVisitor**: Converts SQL expressions to Oracle-specific strings
- **StatementParser**: Oracle-specific SQL parsing logic
- **StatementExpressionParser**: Expression-level parsing
- **StatementReader**: Token-level SQL reading with Oracle syntax rules
- **ExpressionFactory**: Abstract factory for building filter expressions

## Testing

```bash
dotnet test tests/SqlTools.Oracle.Tests
```

## Dependencies

- **.NET 8.0 or later**
- **SqlTools.SqlServer**: Base dialect implementation inheritance

## Known Limitations

- A procedure or function declared inside a block's DECLARE section isn't supported: its BEGIN is taken for the block's.
- A block's declarations and exception handlers are kept as text, and so are IF, LOOP, CASE and assignment statements.
- `INSERT ... SELECT`, `MERGE` and `RETURNING ... INTO` aren't broken down; `FETCH ... WITH TIES` stays in ORDER BY's text.
- The LINQ and C# writers don't know Oracle yet.

## License

See LICENSE in the repository root.

## See Also

- [SqlTools.PostgreSql](../SqlTools.PostgreSql/README.md) - PostgreSQL dialect
