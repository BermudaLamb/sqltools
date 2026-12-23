# SqlTools.SapAse

The SAP ASE (Adaptive Server Enterprise, formerly Sybase) dialect of the QueryBreakdown SQL parsing and generation framework, published as `SqlTools.QueryBreakdown.SapAse`. It reads ASE statements into their clauses, and writes them back. It covers ASE 16.0 and 15.7, and 15.5, the last Sybase-branded release: the syntax they share, with notes naming the version for what's newer.

ASE's Transact-SQL is the language SQL Server's grew from, so this package is built on `SqlTools.SqlServer`: its `QueryBreakdown` derives from SQL Server's and reads with SQL Server's parser, with what ASE has of its own. What only SQL Server has is refused, with an error that says what to use instead.

## Features

- **SELECT**: every clause, `UNION [ALL]`, `SELECT [DISTINCT] TOP n` paging, `ROWS LIMIT n [OFFSET m]` (ASE 16.0 SP03 and later), `COMPUTE ... BY`, and `FOR UPDATE`, `FOR READ ONLY`, `AT ISOLATION`, `FOR BROWSE` and `PLAN '...'`
- **Old outer joins**: `*=` and `=*` in WHERE, kept as written, with a note
- **INSERT, UPDATE and DELETE**: one row of `VALUES`, `INSERT ... SELECT` and `INSERT ... EXEC`, `UPDATE ... FROM`, `DELETE t FROM t, u`, and `TOP n` on UPDATE and DELETE
- **EXEC**: `EXEC[UTE] [@status =] procedure` with arguments by name and by position, `OUTPUT`, and `WITH RECOMPILE`
- **Blocks**: `BEGIN ... END`, each statement broken down
- **Transactions**: `BEGIN TRAN`, `COMMIT`, `ROLLBACK` and `SAVE TRAN`
- **Scripts**: batches split at `go` lines, and statements split where the next one starts, with or without semicolons
- **Names and strings**: names in square brackets or double quotes, strings in single quotes with `''` for a quote
- **Parameters**: `@name`; the globals, such as `@@rowcount`, aren't parameters
- **Comments**: `--` and `/* */`, kept with their clause

## Queries

```csharp
using SqlTools.Breakdowns.SapAse;

var query = QueryBreakdown.Parse(
    "SELECT TOP 10 c.name, ISNULL(o.total, 0) AS total FROM customers c, orders o "
    + "WHERE c.id *= o.customer_id AND c.region = @region ORDER BY c.name COMPUTE SUM(ISNULL(o.total, 0))");
// query.FetchClause.Clause == "10": it's written back as SELECT TOP 10
// query.WhereClause.Clause == "c.id *= o.customer_id AND c.region = @region", and query.Notes says so
// query.ComputeClause.Clause == "COMPUTE SUM(ISNULL(o.total, 0))"
```

`TOP n` and `ROWS LIMIT n` are both the `FetchClause`, and `ROWS LIMIT`'s `OFFSET` is the `OffsetClause`. A row count without an offset is written as `TOP n`, which every version runs, unless the query was read with `ROWS LIMIT` (`IsRowsLimitPaging`). With an offset it's written as `ROWS LIMIT n OFFSET m`, which needs ASE 16.0 SP03 or later. A query with both `TOP` and `ROWS LIMIT` isn't read.

`COMPUTE` clauses go to `ComputeClause`, as written from the first `COMPUTE` on; `FOR UPDATE`, `FOR READ ONLY`, `AT ISOLATION ...`, `FOR BROWSE` and `PLAN '...'` go to `OptionsClause`. Both are written after `ORDER BY`, in that order.

`@name` variables, `#temp` tables, `SELECT ... INTO #temp`, `ISNULL`, `GETDATE()`, `CONVERT(type, expr, style)`, `DATEADD`, `DATEDIFF`, and `+` and `||` for joining strings stay in their clauses as written.

`SET`, `DECLARE` and `CREATE` statements before a query go to `SetupClauses`, and `DROP` statements after it to `FinishClauses`. Nothing has to separate them: a statement ends where the next one starts.

## What SAP ASE doesn't have

These are SQL Server's. A query or statement with one isn't read: `TryParse` gives false and an error that names it and says what to use instead, and `Parse` throws a `FormatException` with it.

```csharp
QueryBreakdown.TryParse("WITH c AS (SELECT id FROM t) SELECT id FROM c", out _, out var error);
// error: "SAP ASE has no common table expressions (WITH ... AS): use a derived table or a #temp table instead."
```

- Common table expressions (`WITH ... AS`)
- `OFFSET ... FETCH`, `FETCH FIRST` and `LIMIT`: use `TOP n`, or `ROWS LIMIT n OFFSET m` from ASE 16.0 SP03
- `CROSS APPLY` and `OUTER APPLY`, `FULL OUTER JOIN` and `CROSS JOIN`
- `INTERSECT` and `EXCEPT`
- Window functions (`OVER (...)`)
- `TRY_CONVERT`, `TRY_CAST`, `TRY_PARSE`, `PARSE`, `IIF`, `CHOOSE`, `CONCAT_WS`, `STRING_AGG`, `STRING_SPLIT`, `FORMAT`, `EOMONTH`, `DATEFROMPARTS`, `SYSDATETIME`, `JSON_VALUE` and `OPENJSON`
- The `OUTPUT` clause of `INSERT`, `UPDATE` and `DELETE`
- `WITH (NOLOCK)` and the other table hints, and `OPTION (...)` query hints
- `TOP (expression)`, `TOP n PERCENT` and `WITH TIES`
- More than one row of `VALUES` in an `INSERT`
- Old outer joins (`*=`, `=*`) with ANSI joins in the same query: ASE refuses that with error 11041

## INSERT, UPDATE, DELETE and EXEC

```csharp
var insert = InsertBreakdown.Parse("INSERT INTO #totals (region, total) EXEC sales_by_region @year = 2026");
// insert.SourceQuery.Clause == "EXEC sales_by_region @year = 2026"

var delete = DeleteBreakdown.Parse("DELETE TOP 100 orders FROM orders, customers WHERE customers.id = orders.cid AND customers.closed = 1");
// delete.TopRows == "100", delete.FromClause.Clause == "orders", delete.FromTablesClause.Clause == "orders, customers"

var call = ProcedureBreakdown.Parse("EXEC @status = sales..close_month 2026, @month = 12, @total = @t OUTPUT");
// call.ReturnStatusVariable == "@status", call.PositionalParameters[0] == "2026"
// call.Parameters["@month"] == "12", call.Parameters["@total"] == "@t OUTPUT"
```

## Scripts

```csharp
var script = new QueryBreakdownCollection();
script.ParseScript("""
    SET ROWCOUNT 100
    BEGIN TRAN
    UPDATE orders SET flag = 1 WHERE placed < @cutoff
    IF @@error <> 0 ROLLBACK TRAN ELSE COMMIT TRAN
    go
    SELECT COUNT(*) FROM orders WHERE flag = 1
    go
    """);
// script.Breakdowns: a RawSqlBreakdown (SET ROWCOUNT), a TransactionBreakdown, an UpdateBreakdown,
// a RawSqlBreakdown (the IF) and a QueryBreakdown
var sql = script.GetAseScript(); // the statements, with go after each batch
```

A `go` on a line of its own, in any case and with or without a count, ends a batch, as it does in isql. In a batch, a statement ends at a semicolon, or where the next one starts, at a word such as `SELECT`, `INSERT`, `UPDATE`, `DELETE`, `EXEC`, `DECLARE`, `SET`, `IF`, `WHILE` or `BEGIN` that isn't part of it. A `BEGIN ... END` block is one statement, and an `IF` or `WHILE` is one with what it runs, an `ELSE` included. A `CREATE PROCEDURE`, `TRIGGER`, `VIEW` or `FUNCTION` runs to the end of its batch, as ASE has it.

`GetAseScript()` writes the statements of a batch one after another and a `go` after each batch, so a variable declared in a batch is still there for its other statements. `GetCombinedSql()`, which every collection has, writes a `go` between every two statements.

`StatementBreakdown.Parse(statement)` breaks down any one statement. One it doesn't know, such as `DECLARE`, `SET ROWCOUNT n`, `IF`, `WHILE`, `PRINT`, `CREATE` or `MERGE` (ASE 15.7 and later), or one that isn't read, such as a query with a CTE, is kept as its text in a `RawSqlBreakdown`.

## Quoted names

ASE reads `"..."` as a name only with `set quoted_identifier on`; with it off, the default, it's a string. This package reads `"..."` as a name, as SQL Server does, and `[...]` as a name too, which ASE does whatever the setting. Either way the text in the quotes is kept as written, so nothing in it is read as code. Names written from expressions are in square brackets.

## Known Limitations

- These are kept as text: `IF`, `WHILE`, `DECLARE`, `SET`, `PRINT`, `RAISERROR`, `CREATE`, `ALTER`, `DROP`, `MERGE`, cursors and the other statements a script can have.
- `TOP` is read only as a number, `TOP 10`, as ASE's grammar has it.
- A query with a CTE added in code can't be written: `GetSql` throws a `NotSupportedException`.
- The shared T-SQL base writes a `;` after a query that has finish clauses, and after each finish clause.
- The splitter takes a `go` at the start of a line as the end of a batch, as isql does, even where it's a name.

## Testing

```bash
dotnet test tests/SqlTools.SapAse.Tests
```

## License

See LICENSE in the repository root.
