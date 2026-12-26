# SqlTools.Oracle

**Oracle SQL Query Analysis and Breakdown**

---

## Overview

The `SqlTools.Oracle` package reads Oracle statements into their clauses and writes them back, for Oracle 12c and later. It's built on `SqlTools.SqlServer`, as most of the dialects are: its breakdowns follow SQL Server's, read with Oracle's rules for names, strings, parameters and paging.

### Key Features

- **SELECT** with 12c's `OFFSET n ROWS FETCH NEXT|FIRST m ROWS ONLY` paging, read into its own clauses and written back without needing `ORDER BY`
- **Bind parameters** `:name` and `:1`, listed in `ParameterList`; text in strings, such as `'10:30'`, isn't a parameter
- **Names** in double quotes, such as `"Employee Id"` or `"select"`, are names, not keywords
- **Strings** with `''` inside them and `||` concatenation; script and block splitting also skip `q'[...]'` strings
- **INSERT, UPDATE and DELETE**: UPDATE with a table alias, DELETE with or without `FROM`
- **Procedure calls** with `CALL`, `EXEC` or `EXECUTE`, and positional or `name => value` arguments
- **Anonymous PL/SQL blocks**, `[DECLARE ...] BEGIN ... [EXCEPTION ...] END;`, with the statements of the body broken down
- **Scripts** split on `;` and on SQL*Plus's `/` lines, but not inside strings, comments or blocks

---

## Installation

```bash
dotnet add package SqlTools.QueryBreakdown.Oracle
```

**Dependencies:**
- `SqlTools.QueryBreakdown.SqlServer`, and through it the core
- .NET 8.0+

---

## Queries

```csharp
using SqlTools.Breakdowns.Oracle;

var query = QueryBreakdown.Parse(
    "SELECT id, name FROM employees WHERE dept_id = :dept ORDER BY name OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY");
// query.WhereClause.Clause == "dept_id = :dept"
// query.OffsetClause.Clause == "10", query.FetchClause.Clause == "5"
// query.ParameterList holds :dept
```

`QueryBreakdown.TryParse(sql, out var query, out var error)` returns false with the reason instead of throwing.

A query built in code is written as Oracle's:

```csharp
var query = new QueryBreakdown("id, name", "employees", "dept_id = :dept", "name");
query.FetchClause = 10;
query.AddParameter("dept", 20);   // listed as :dept
// query.GetSql() ends with: FETCH NEXT 10 ROWS ONLY
```

Expressions added with `AddSelectExpression`, `AddWhereExpression`, `AddGroupByExpression`, `AddOrderByExpression` and `AddHavingExpression` are written by Oracle's `CommandVisitor`: names in double quotes and parameters as `:name`.

## Paging

| Clause | Holds |
|---|---|
| `OffsetClause` | The row count of `OFFSET n ROWS` (or `ROW`) |
| `FetchClause` | The row count of `FETCH FIRST m ROWS ONLY` or `FETCH NEXT m ROWS ONLY` (or `ROW`) |

Paging is written as `OFFSET n ROWS FETCH NEXT m ROWS ONLY`. Oracle needs no `ORDER BY` for paging and allows `FETCH` on its own, so neither `ORDER BY` nor `OFFSET 0 ROWS` is added. A column named `offset` or `fetch`, or `ROWNUM`, is just a column.

## DML and procedure calls

```csharp
var update = UpdateBreakdown.Parse("UPDATE employees e SET e.salary = e.salary * 1.1 WHERE e.dept_id = :dept");
// update.TableName.Clause == "employees e"

var delete = DeleteBreakdown.Parse("DELETE employees WHERE id = :id");
// delete.FromClause.Clause == "employees"; GetSql() writes it with DELETE FROM

var call = ProcedureBreakdown.Parse("EXEC hr.pkg_payroll.raise_salary(101, p_percent => 10)");
// call.Keyword == "EXEC", call.ProcedureName.Clause == "hr.pkg_payroll.raise_salary"
// call.PositionalParameters: 101; call.Parameters["p_percent"] == "10"
```

A `ProcedureBreakdown` built in code is written with `CALL`, such as `CALL archive_orders(p_days => 30)`.

## PL/SQL blocks and scripts

`BlockBreakdown` reads an anonymous block: its `DeclareSection` and `ExceptionSection` as text, and its `Statements`, each broken down. A statement it doesn't know, such as `DBMS_OUTPUT.PUT_LINE(...)`, is kept as its text in a `RawSqlBreakdown`. `StatementBreakdown.Parse(statement)` breaks down any one statement by its first word.

`QueryBreakdownCollection.ParseScript` splits a script into statements and breaks down each one; `SplitStatements(script)` gives just their text. A stored PL/SQL unit (`CREATE PROCEDURE`, `FUNCTION`, `PACKAGE`, `TRIGGER`, `TYPE`) ends only at a `/` line, as in SQL*Plus. `GetOracleScript()` writes the statements back, each ending with `;`, and each block with a `/` line.

## Known limitations

- A procedure or function declared in a block's `DECLARE` section isn't supported: its `BEGIN` is taken for the block's.
- A block's declarations and exception handlers are kept as text, and so are `IF`, `LOOP`, `CASE` and assignment statements.
- `INSERT ... SELECT`, `MERGE` and `RETURNING ... INTO` aren't broken down; `FETCH ... WITH TIES` stays in the text of `ORDER BY`.

## Related Documentation

- [SqlUtilities.SqlServer.md](SqlUtilities.SqlServer.md) - the SQL Server package this one is built on
- [src/SqlTools.Oracle/README.md](../src/SqlTools.Oracle/README.md) - the package's README
