# SqlTools.SapAse

**SAP ASE (Sybase) SQL Query Analysis and Breakdown**

---

## Overview

The `SqlTools.SapAse` package reads SAP ASE (Adaptive Server Enterprise, formerly Sybase) statements into their clauses and writes them back. It covers ASE 16.0 and 15.7, and 15.5, the last Sybase-branded release. ASE's Transact-SQL is the language SQL Server's grew from, so the package is built on `SqlTools.SqlServer`, as `SqlTools.Redshift` is built on `SqlTools.PostgreSql`: ASE's `QueryBreakdown` derives from SQL Server's, reads with SQL Server's parser and expression reader, and adds what ASE has of its own. What only SQL Server has is refused, with an error that says what to use instead.

### Key Features

- **SELECT** with `UNION [ALL]`, `SELECT [DISTINCT] TOP n` and `ROWS LIMIT n [OFFSET m]` paging, `COMPUTE ... BY`, and the locking, isolation, browse and plan options
- **Old outer joins** `*=` and `=*`, kept as written with a note
- **INSERT, UPDATE and DELETE**, with `INSERT ... SELECT`, `INSERT ... EXEC`, `UPDATE ... FROM`, `DELETE t FROM t, u` and `TOP n`
- **EXEC**, **`BEGIN ... END` blocks** and **transaction statements**
- **Scripts** split at `go` lines, and at the start of each statement, with or without semicolons
- **Parameters** `@name`, as in SQL Server; `@@rowcount` and the other globals aren't parameters
- What SQL Server has and ASE doesn't, such as CTEs, `OFFSET ... FETCH`, `APPLY`, window functions, `TRY_CONVERT` and `OUTPUT`, is refused with an error that says so

---

## Installation

```bash
dotnet add package SqlTools.QueryBreakdown.SapAse
```

**Dependencies:**
- `SqlTools.QueryBreakdown.SqlServer`, and through it the core
- .NET 8.0+

---

## Versions

| Version | What it has that the one before doesn't, as far as this package reads |
|---|---|
| 15.5 | The base: `TOP n`, `COMPUTE`, `*=` and `=*`, ANSI joins, brackets and double quotes for names, `UPDATE ... FROM`, `DELETE ... FROM` |
| 15.7 | `MERGE` (kept as text), and `SELECT ... FOR UPDATE` with row locking |
| 16.0 SP03 | `ROWS LIMIT n [OFFSET m]` paging. A query read with it has a note that says so |

A row count without an offset is written as `TOP n`, so it runs on every version. Only an offset needs `ROWS LIMIT`, and with it 16.0 SP03.

---

## What it reuses from SQL Server

| Part | ASE's | Built on |
|---|---|---|
| `Breakdowns.SapAse.QueryBreakdown` | Reads `TOP n` and `ROWS LIMIT` into `FetchClause` and `OffsetClause` and writes them back; reads `COMPUTE` and the options after `ORDER BY`; notes the old outer joins; refuses what ASE doesn't have | `Breakdowns.SqlServer.QueryBreakdown`: its clauses, `@name` parameters and set operations |
| `Breakdowns.SapAse.InsertBreakdown`, `UpdateBreakdown`, `DeleteBreakdown`, `ProcedureBreakdown` | ASE's forms: one row of `VALUES`, `INSERT ... EXEC`, `TOP n`, the second `FROM` of a `DELETE`, `EXEC @status = ...` and `WITH RECOMPILE` | SQL Server's breakdowns of the same name |
| `Statements.SapAse.StatementParser` | Combines queries with `UNION` alone | `Statements.SqlServer.StatementParser` |
| `Statements.SapAse.StatementExpressionParser` | Nothing yet | `Statements.SqlServer.StatementExpressionParser` |
| `Visitors.SapAse.CommandVisitor` | Writes expressions as SQL Server does: `[name]`, `@name`, `1` and `0` | `Visitors.SqlServer.CommandVisitor` |

The query stays ASE's when it's used through the base type: `CreateCommandVisitor`, `DialectParser`, `CreateExpressionParser` and `ParseQuery` are ASE's.

---

## Queries

```csharp
using SqlTools.Breakdowns.SapAse;

var query = QueryBreakdown.Parse(
    "SELECT TOP 10 c.name, ISNULL(o.total, 0) AS total FROM customers c, orders o "
    + "WHERE c.id *= o.customer_id AND c.region = @region ORDER BY c.name COMPUTE SUM(ISNULL(o.total, 0))");
// query.FetchClause.Clause == "10", written back as SELECT TOP 10
// query.WhereClause.Clause keeps c.id *= o.customer_id, and query.Notes says so
// query.ComputeClause.Clause == "COMPUTE SUM(ISNULL(o.total, 0))"
```

| Clause | Holds |
|---|---|
| `FetchClause` | The count of `TOP n` or of `ROWS LIMIT n` |
| `OffsetClause` | The `OFFSET` of `ROWS LIMIT n OFFSET m` |
| `IsRowsLimitPaging` | Whether the count is written as `ROWS LIMIT` rather than `TOP`; it is with an offset |
| `ComputeClause` | The `COMPUTE` clauses, as written from the first `COMPUTE` |
| `OptionsClause` | `FOR UPDATE [OF ...]`, `FOR READ ONLY`, `AT ISOLATION ...`, `FOR BROWSE` and `PLAN '...'`, as written |
| `Notes` | What was kept as written: the old outer joins, and `ROWS LIMIT` with the version it needs |

## What SAP ASE refuses

```csharp
QueryBreakdown.TryParse("SELECT TRY_CONVERT(int, code) FROM t", out _, out var error);
// error == "SAP ASE has no TRY_CONVERT function, which is SQL Server's: use CONVERT instead."
```

| SQL Server's | Use instead |
|---|---|
| `WITH ... AS` (CTEs) | A derived table or a `#temp` table |
| `OFFSET ... FETCH`, `FETCH FIRST`, `LIMIT` | `TOP n`, or `ROWS LIMIT n OFFSET m` from 16.0 SP03 |
| `CROSS APPLY`, `OUTER APPLY` | A join or a derived table |
| `FULL OUTER JOIN` | A `LEFT JOIN` and a `RIGHT JOIN` joined by `UNION` |
| `CROSS JOIN` | The tables listed with commas |
| `INTERSECT`, `EXCEPT` | `EXISTS`, `NOT EXISTS` |
| `OVER (...)` | `GROUP BY`, a subquery or a `#temp` table |
| `TRY_CONVERT`, `TRY_CAST`, `TRY_PARSE`, `PARSE`, `IIF`, `CHOOSE`, `CONCAT_WS`, `STRING_AGG`, `STRING_SPLIT`, `FORMAT`, `EOMONTH`, `DATEFROMPARTS`, `SYSDATETIME`, `JSON_VALUE`, `OPENJSON` | `CONVERT`, `CASE`, `+`, `DATEADD`, `GETDATE` and the like, as the error says |
| `OUTPUT` on `INSERT`, `UPDATE`, `DELETE` | A query before or after the statement |
| `WITH (NOLOCK)` and other table hints, `OPTION (...)` | `HOLDLOCK`, `NOHOLDLOCK`, `READPAST`, `(INDEX ...)`, `PLAN '...'` |
| `TOP (expression)`, `TOP n PERCENT`, `WITH TIES` | `TOP n` |
| `INSERT ... VALUES (...), (...)` | One `INSERT` per row, or `INSERT ... SELECT ... UNION ALL SELECT ...` |

A query with both the old outer joins and ANSI joins is refused too, as ASE refuses it (error 11041).

## DML and EXEC

```csharp
var update = UpdateBreakdown.Parse("UPDATE TOP 100 o SET o.status = 'late' FROM orders o, customers c WHERE c.id = o.customer_id");
// update.TopRows == "100", update.TableName.Clause == "o", update.FromClause.Clause == "orders o, customers c"

var call = ProcedureBreakdown.Parse("EXEC @status = sales..close_month 2026, @month = 12 WITH RECOMPILE");
// call.ReturnStatusVariable == "@status", call.PositionalParameters[0] == "2026", call.IsRecompiled == true
```

## Blocks, transactions and scripts

`BlockBreakdown` reads a `BEGIN ... END` block: its `Statements`, each broken down, so a block in it is a block too. `BEGIN TRAN[SACTION]`, `COMMIT`, `ROLLBACK` and `SAVE TRAN` are `TransactionBreakdown`s, whose `Action` says what each does.

`QueryBreakdownCollection.ParseScript` splits a script into batches at its `go` lines, and each batch into statements, which T-SQL needs nothing between: a statement ends at a semicolon, or where the next starts. An `IF` or `WHILE` is one statement with what it runs, and a `CREATE PROCEDURE` runs to the end of its batch. Each statement is broken down with `StatementBreakdown.Parse`; one it doesn't know, such as `DECLARE`, `SET ROWCOUNT n`, `IF`, `CREATE` or `MERGE`, is kept as its text in a `RawSqlBreakdown`. `GetAseScript()` writes them back with a `go` after each batch.

## Quoted names

ASE reads `"..."` as a name only after `set quoted_identifier on`, and as a string otherwise, which is its default. This package reads it as a name, as SQL Server does, and `[...]` as a name too, which ASE reads whatever the setting is. Either way the quoted text is kept as written. Expressions are written with names in brackets.

## Related Documentation

- [SqlUtilities.SqlServer.md](SqlUtilities.SqlServer.md) - the SQL Server package this one is built on
- [src/SqlTools.SapAse/README.md](../src/SqlTools.SapAse/README.md) - the package's README, with its known limitations
