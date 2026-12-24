# SqlTools.SqlAnywhere

**SAP SQL Anywhere SQL Query Analysis and Breakdown**

---

## Overview

The `SqlTools.SqlAnywhere` package reads SAP SQL Anywhere statements into their clauses and writes them back. It covers SQL Anywhere 12, 16 and 17. SQL Anywhere reads two languages, Watcom SQL, its own, and Transact-SQL, which it shares with SAP ASE and SQL Server, and every entry point takes a `SqlAnywhereSyntax` to say which: `Watcom`, the default, or `TransactSql`. Its queries are close to SQL Server's, so the package is built on `SqlTools.SqlServer`, as `SqlTools.SapAse` is: SQL Anywhere's `QueryBreakdown` derives from SQL Server's, reads with SQL Server's parser and expression reader, and adds what SQL Anywhere has of its own. What SQL Anywhere doesn't have, or this package doesn't read, is refused, with an error that says what to use instead.

### Key Features

- **SELECT** with CTEs, window functions, `UNION`, `INTERSECT` and `EXCEPT`, `TOP n START AT m`, `FIRST` and `LIMIT n OFFSET m` paging, and `FOR UPDATE`, `FOR READ ONLY`, `FOR XML` and `OPTION (...)`
- **Joins** `KEY JOIN` and `NATURAL JOIN`, with the ANSI ones
- **INSERT, UPDATE and DELETE**, with `ON EXISTING`, `WITH AUTO NAME`, `INSERT ... SELECT`, and `TOP n`, `FIRST` and `ORDER BY` on UPDATE and DELETE
- **CALL** in Watcom SQL and **EXEC** in Transact-SQL, **`BEGIN ... END` blocks** and **transaction statements**, savepoints included
- **Scripts** split at `go` lines, and at semicolons in Watcom SQL or at the start of each statement in Transact-SQL
- **Parameters** `?` and `:name` in Watcom SQL, `@name` in Transact-SQL
- What SQL Anywhere doesn't have, such as `OFFSET ... FETCH`, `*=`, `TRY_CONVERT` and `OUTPUT`, is refused with an error that says so

---

## Installation

```bash
dotnet add package SqlTools.QueryBreakdown.SqlAnywhere
```

**Dependencies:**
- `SqlTools.QueryBreakdown.SqlServer`, and through it the core
- .NET 8.0+

---

## Versions

| Version | What this package reads of it |
|---|---|
| 12 | The base: `TOP n START AT m`, `FIRST`, CTEs, window functions, `KEY JOIN`, `NATURAL JOIN`, `ON EXISTING`, `CALL` and Transact-SQL's `EXEC`. `LIMIT` is a keyword only when the database's `reserved_keywords` option has it, which it doesn't by default. The old outer joins `*=` and `=*` no longer run |
| 16 | The same statements, as far as this package reads them. Check the `reserved_keywords` option before you use `LIMIT` |
| 17 | The same statements, as far as this package reads them |

A query read with `LIMIT` has a note that says it needs `reserved_keywords` on SQL Anywhere 12. `TOP n START AT m` runs on every version, so a query made in code is written with it unless its offset isn't a number.

---

## Watcom SQL and Transact-SQL

| | `SqlAnywhereSyntax.Watcom` | `SqlAnywhereSyntax.TransactSql` |
|---|---|---|
| Parameters | `?` and `:name` | `@name`, and `?` |
| Between statements | A semicolon | Nothing, or a semicolon |
| Blocks | `BEGIN [ATOMIC] ... END`, with `IF ... END IF`, `LOOP ... END LOOP`, `FOR ... END FOR` and `CASE ... END CASE` in them | `BEGIN ... END`, with `IF ... ELSE` and `WHILE` |
| Procedure calls | `CALL [v =] p(arguments)` | `EXEC[UTE] [@status =] p arguments` |
| Batches | `go` lines | `go` lines |

The rest of a query, its clauses, joins, functions, names and strings, reads the same in both.

---

## What it reuses from SQL Server

| Part | SQL Anywhere's | Built on |
|---|---|---|
| `Breakdowns.SqlAnywhere.QueryBreakdown` | Reads `TOP n START AT m`, `FIRST` and `LIMIT` into `FetchClause` and `OffsetClause` and writes them back as read; reads the options after `ORDER BY`; refuses what SQL Anywhere doesn't have | `Breakdowns.SqlServer.QueryBreakdown`: its clauses, CTEs and set operations |
| `Breakdowns.SqlAnywhere.InsertBreakdown`, `UpdateBreakdown`, `DeleteBreakdown`, `ProcedureBreakdown` | SQL Anywhere's forms: `ON EXISTING`, `WITH AUTO NAME`, `TOP n`, `FIRST` and `ORDER BY` on UPDATE and DELETE, `CALL` and `EXEC` | SQL Server's breakdowns of the same name |
| `Statements.SqlAnywhere.StatementParser` | Takes `?` and `:name`, or `@name`, as the parameters | `Statements.SqlServer.StatementParser` |
| `Statements.SqlAnywhere.StatementExpressionParser` | Nothing yet | `Statements.SqlServer.StatementExpressionParser` |
| `Visitors.SqlAnywhere.CommandVisitor` | Writes parameters as `:name` in Watcom SQL and `@name` in Transact-SQL | `Visitors.SqlServer.CommandVisitor` |

The query stays SQL Anywhere's when it's used through the base type: `CreateCommandVisitor`, `DialectParser`, `CreateExpressionParser` and `ParseQuery` are SQL Anywhere's.

---

## Queries

```csharp
using SqlTools.Breakdowns.SqlAnywhere;

var query = QueryBreakdown.Parse(
    "SELECT TOP 10 START AT 21 c.name, IFNULL(o.total, 0) AS total FROM customers c KEY JOIN orders o "
    + "WHERE c.region = :region ORDER BY c.name FOR READ ONLY");
// query.FetchClause.Clause == "10", query.OffsetClause.Clause == "20", written back as TOP 10 START AT 21
// query.Parameters.Keys: ":region"
// query.OptionsClause.Clause == "FOR READ ONLY"
```

| Clause | Holds |
|---|---|
| `FetchClause` | The count of `TOP n`, `FIRST` (`1`) or `LIMIT n` |
| `OffsetClause` | The offset, counted from 0: `START AT 21` is `20`, and `LIMIT 10 OFFSET 20` is `20` |
| `RowLimit` | `Top`, `First` or `Limit`: how the row count is written back |
| `OptionsClause` | `FOR UPDATE`, `FOR READ ONLY`, `FOR XML ...`, `FOR JSON ...` and `OPTION (...)`, as written |
| `Notes` | What was kept as written: `LIMIT`, with the option it needs on SQL Anywhere 12 |

## What SQL Anywhere refuses

```csharp
QueryBreakdown.TryParse("SELECT id FROM t ORDER BY id OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY", out _, out var error);
// error == "SQL Anywhere has no OFFSET ... FETCH: use TOP n START AT m, or LIMIT n OFFSET m."
```

| Not SQL Anywhere's | Use instead |
|---|---|
| `OFFSET ... FETCH`, `FETCH FIRST` | `TOP n START AT m`, or `LIMIT n OFFSET m` |
| `*=`, `=*` | `LEFT OUTER JOIN`, `RIGHT OUTER JOIN` |
| `TRY_CONVERT`, `IIF` (SQL Server's) | `CAST` or `CONVERT`; `IF ... THEN ... ELSE ... ENDIF` or `CASE` |
| `STRING_AGG`, `GROUP_CONCAT` | `LIST` |
| `OUTPUT` on `INSERT`, `UPDATE`, `DELETE` | A query before or after the statement |
| `TOP n PERCENT`, `WITH TIES` | `TOP n` |
| `TOP` and `LIMIT` in one query | One of them |
| `EXEC` in Watcom SQL | `CALL`, or `SqlAnywhereSyntax.TransactSql` |

| SQL Anywhere's, not read by this package | Write instead |
|---|---|
| `TOP (expression)` | `TOP n` with a number or a variable |
| `INSERT ... VALUES (...), (...)` | One `INSERT` per row, or `INSERT ... SELECT ... UNION ALL SELECT ...` |
| `//` comments | `--` or `/* */` |

## DML and CALL

```csharp
var update = UpdateBreakdown.Parse("UPDATE FIRST orders SET status = 'late' WHERE due < CURRENT DATE ORDER BY due");
// update.TopRows == "1", written back as UPDATE TOP 1; update.OrderByClause.Clause == "due"

var call = ProcedureBreakdown.Parse("CALL r = next_id('orders')");
// call.ReturnStatusVariable == "r", call.ProcedureName.Clause == "next_id", call.PositionalParameters[0] == "'orders'"
```

## Blocks, transactions and scripts

`BlockBreakdown` reads a `BEGIN [ATOMIC] ... END` block: its `Statements`, each broken down, so a block in it is a block too, and `IsAtomic`. `BEGIN TRAN[SACTION]`, `COMMIT [WORK]`, `ROLLBACK [TO SAVEPOINT name]`, `SAVEPOINT name`, `RELEASE SAVEPOINT name` and `SAVE TRAN` are `TransactionBreakdown`s, whose `Action` says what each does.

`QueryBreakdownCollection.ParseScript` splits a script into batches at its `go` lines, and each batch into statements. In Watcom SQL a statement ends at a semicolon that isn't in a block, an `IF ... END IF`, a loop or a `CASE`. In Transact-SQL, which needs nothing between statements, it ends at a semicolon or where the next starts. Each statement is broken down with `StatementBreakdown.Parse`; one it doesn't know, such as `DECLARE`, `SET`, `IF`, `MESSAGE` or `CREATE`, is kept as its text in a `RawSqlBreakdown`. `GetScript()` writes them back, in Watcom SQL with a semicolon after each.

## Quoted names

SQL Anywhere reads `"..."` as a name while its `quoted_identifier` option is on, its default, and `[...]` as a name always. This package reads both as names, and keeps the quoted text as written.

## Related Documentation

- [SqlUtilities.SqlServer.md](SqlUtilities.SqlServer.md) - the SQL Server package this one is built on
- [SqlUtilities.SapAse.md](SqlUtilities.SapAse.md) - SAP ASE, whose Transact-SQL SQL Anywhere's is close to
- [src/SqlTools.SqlAnywhere/README.md](../src/SqlTools.SqlAnywhere/README.md) - the package's README, with its known limitations
