# SqlTools.SqlAnywhere

The SAP SQL Anywhere (formerly Sybase SQL Anywhere) dialect of the QueryBreakdown SQL parsing and generation framework, published as `SqlTools.QueryBreakdown.SqlAnywhere`. It reads SQL Anywhere statements into their clauses, and writes them back. It covers SQL Anywhere 12, 16 and 17: the syntax they share, with notes naming the version where they differ.

SQL Anywhere reads two languages: Watcom SQL, its own, and Transact-SQL, the language it shares with SAP ASE and SQL Server. Every entry point takes a `SqlAnywhereSyntax`, `Watcom` by default or `TransactSql`. Its queries are close enough to SQL Server's that this package is built on `SqlTools.SqlServer`: its `QueryBreakdown` derives from SQL Server's and reads with SQL Server's parser, with what SQL Anywhere has of its own. What SQL Anywhere doesn't have, or this package doesn't read, is refused, with an error that says what to use instead.

## Features

- **SELECT**: every clause, CTEs (`WITH ... AS`), window functions, `UNION`, `INTERSECT` and `EXCEPT`, and paging with `TOP n [START AT m]`, `FIRST` and `LIMIT n [OFFSET m]`
- **Joins**: `KEY JOIN`, `NATURAL JOIN`, `CROSS JOIN`, `FULL OUTER JOIN` and `APPLY`, kept in the FROM clause as written
- **Options after ORDER BY**: `FOR UPDATE`, `FOR READ ONLY`, `FOR XML ...`, `FOR JSON ...` and `OPTION (...)`
- **INSERT, UPDATE and DELETE**: one row of `VALUES`, `INSERT ... SELECT`, `INSERT ... WITH AUTO NAME SELECT`, `ON EXISTING UPDATE | SKIP | ERROR`, and `TOP n`, `FIRST` and `ORDER BY` on UPDATE and DELETE
- **Procedure calls**: Watcom SQL's `CALL [v =] procedure(arguments)` and Transact-SQL's `EXEC[UTE] [@status =] procedure arguments`
- **Blocks**: `BEGIN [ATOMIC] ... END`, each statement broken down
- **Transactions**: `BEGIN TRAN`, `COMMIT [WORK]`, `ROLLBACK [TO SAVEPOINT]`, `SAVEPOINT`, `RELEASE SAVEPOINT` and `SAVE TRAN`
- **Scripts**: batches split at `go` lines; in Watcom SQL statements split at semicolons, in Transact-SQL where the next one starts
- **Names and strings**: names in double quotes or square brackets, strings in single quotes with `''` for a quote
- **Parameters**: in Watcom SQL `?` and `:name` host variables, in Transact-SQL `@name`; the globals, such as `@@rowcount`, aren't parameters
- **Comments**: `--` and `/* */`, kept with their clause

## Queries

```csharp
using SqlTools.Breakdowns.SqlAnywhere;

var query = QueryBreakdown.Parse(
    "SELECT TOP 10 START AT 21 c.name, IFNULL(o.total, 0) AS total FROM customers c KEY JOIN orders o "
    + "WHERE c.region = :region ORDER BY c.name FOR READ ONLY");
// query.FetchClause.Clause == "10", query.OffsetClause.Clause == "20": it's written back as TOP 10 START AT 21
// query.FromClause.Clause == "customers c KEY JOIN orders o"
// query.Parameters.Keys: ":region"
// query.OptionsClause.Clause == "FOR READ ONLY"
```

`TOP n`, `FIRST` and `LIMIT n` are all the `FetchClause`, and the offset, of `START AT m` or `LIMIT n OFFSET m`, is the `OffsetClause`. `START AT` counts rows from 1 and `OFFSET` from 0, so `START AT 21` is an offset of 20. `RowLimit` says which of `TOP`, `FIRST` and `LIMIT` the query was read with, and it's written back the same way. An offset that is a variable, `START AT :s`, is the offset `:s - 1`; an offset made in code that isn't a number is written with `LIMIT`.

`LIMIT` is a keyword only when the database's `reserved_keywords` option has it, which SQL Anywhere 12 doesn't by default, so a query read with `LIMIT` has a note in `Notes` that says so. `TOP n START AT m` runs on every version.

`SET`, `DECLARE` and `CREATE` statements before a query go to `SetupClauses`, and `DROP` statements after it to `FinishClauses`. In Watcom SQL they end with a semicolon.

`ISNULL` and `IFNULL`, `NOW()`, `CURRENT TIMESTAMP`, `GETDATE()`, `LIST`, `DATEADD`, `DATEDIFF`, and `||` and `+` for joining strings stay in their clauses as written, in both syntaxes.

## Transact-SQL

```csharp
var query = QueryBreakdown.Parse("SELECT TOP 5 name FROM #recent WHERE added > @since ORDER BY added DESC", SqlAnywhereSyntax.TransactSql);
// query.Parameters.Keys: "@since"
```

The syntax decides the parameters, how a script is split, what a block holds and how a procedure is called. The rest of a query reads the same in both.

## What SQL Anywhere doesn't have

A query or statement with one of these isn't read: `TryParse` gives false and an error that names it and says what to use instead, and `Parse` throws a `FormatException` with it.

```csharp
QueryBreakdown.TryParse("SELECT TRY_CONVERT(int, code) FROM t", out _, out var error);
// error: "SQL Anywhere has no TRY_CONVERT function, which is SQL Server's: use CAST or CONVERT instead."
```

- `OFFSET ... FETCH` and `FETCH FIRST`: use `TOP n START AT m`, or `LIMIT n OFFSET m`
- The old outer joins `*=` and `=*`, which SQL Anywhere 12 and later don't run: use `LEFT OUTER JOIN` or `RIGHT OUTER JOIN`
- `TRY_CONVERT`, `IIF`, `STRING_AGG` and `GROUP_CONCAT`: use `CAST`, `IF ... THEN ... ELSE ... ENDIF` or `CASE`, and `LIST`
- The `OUTPUT` clause of `INSERT`, `UPDATE` and `DELETE`
- `TOP n PERCENT` and `WITH TIES`
- `TOP` with `LIMIT` in the same query
- `EXEC` in Watcom SQL: use `CALL`, or read the statement as `SqlAnywhereSyntax.TransactSql`

And these SQL Anywhere has, but this package doesn't read:

- `TOP (expression)`: write `TOP n` with a number or a variable
- More than one row of `VALUES` in an `INSERT`: insert each row on its own, or use `INSERT ... SELECT ... UNION ALL SELECT ...`
- Comments that start with `//`: write them with `--` or `/* */`

## INSERT, UPDATE, DELETE and CALL

```csharp
var insert = InsertBreakdown.Parse("INSERT INTO prices (id, price) ON EXISTING UPDATE VALUES (1, 9.5)");
// insert.OnExisting == "UPDATE", insert.ValuesClause.Clause == "1, 9.5"

var delete = DeleteBreakdown.Parse("DELETE TOP 100 FROM work WHERE done = 1 ORDER BY added");
// delete.TopRows == "100", delete.OrderByClause.Clause == "added"

var call = ProcedureBreakdown.Parse("CALL sales.close_month(2026, month = 12)");
// call.ProcedureName.Clause == "sales.close_month", call.PositionalParameters[0] == "2026", call.Parameters["month"] == "12"
```

`FIRST` on an `UPDATE` or a `DELETE` is a `TopRows` of `1`, written back as `TOP 1`. A `CALL` is written on one line with its arguments in brackets.

## Scripts

```csharp
var script = new QueryBreakdownCollection();
script.ParseScript("""
    DECLARE cutoff DATE;
    SET cutoff = CURRENT DATE - 30;
    BEGIN TRANSACTION;
    UPDATE orders SET flag = 1 WHERE placed < cutoff;
    COMMIT;
    SELECT COUNT(*) FROM orders WHERE flag = 1;
    """);
// script.Breakdowns: two RawSqlBreakdowns (DECLARE and SET), a TransactionBreakdown, an UpdateBreakdown,
// a TransactionBreakdown and a QueryBreakdown
var sql = script.GetScript(); // each statement ending with a semicolon
```

In Watcom SQL, a statement ends at a semicolon, outside a string, a comment, brackets and a `BEGIN ... END`, `IF ... END IF`, `CASE ... END`, `LOOP ... END LOOP` or `FOR ... END FOR`. A `go` on a line of its own, in any case, ends a batch, in both syntaxes.

In Transact-SQL, as with SAP ASE, a statement ends at a semicolon, or where the next one starts, at a word such as `SELECT`, `INSERT`, `UPDATE`, `DELETE`, `EXEC`, `DECLARE`, `SET`, `IF`, `WHILE` or `BEGIN` that isn't part of it. An `IF` or `WHILE` is one statement with what it runs, an `ELSE` included, and a `CREATE PROCEDURE` runs to the end of its batch. Pass the syntax to the collection: `new QueryBreakdownCollection(SqlAnywhereSyntax.TransactSql)`.

`GetScript()` writes the statements back: in Watcom SQL each with a semicolon and a `go` between batches, in Transact-SQL one after another with a `go` after each batch.

`StatementBreakdown.Parse(statement, syntax)` breaks down any one statement. One it doesn't know, such as `DECLARE`, `SET`, `IF`, `MESSAGE`, `CREATE` or `MERGE`, or one that isn't read, is kept as its text in a `RawSqlBreakdown`.

## Quoted names

SQL Anywhere reads `"..."` as a name when its `quoted_identifier` option is on, which is its default, and `[...]` as a name always. This package reads both as names. The text in the quotes is kept as written, so nothing in it is read as code.

## Known Limitations

- These are kept as text: `IF`, `WHILE`, `LOOP`, `FOR`, `CASE` statements, `DECLARE`, `SET`, `MESSAGE`, `PRINT`, `CREATE`, `ALTER`, `DROP`, `MERGE`, `EXECUTE IMMEDIATE`, cursors and the other statements a script can have.
- `TOP` and `START AT` are read only as a number or a variable.
- Only one row of `VALUES` is read in an `INSERT`.
- `//` comments are refused, since `//` can't be told apart from a URL in every place.
- A Watcom SQL script needs a semicolon between its statements: without one, they're one statement.
- The splitter takes a `go` at the start of a line as the end of a batch, as dbisql does, even where it's a name.

## Testing

```bash
dotnet test tests/SqlTools.SqlAnywhere.Tests
```

## License

See LICENSE in the repository root.
