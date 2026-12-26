# SqlTools.BigQuery

**BigQuery (GoogleSQL) Query Analysis and Breakdown**

---

## Overview

The `SqlTools.BigQuery` package reads BigQuery statements, in GoogleSQL, into their clauses and writes them back. It's built on `SqlTools.SqlServer`, as most of the dialects are. Legacy SQL isn't supported.

### Key Features

- **SELECT** with every clause, `QUALIFY`, `WINDOW`, CTEs, set operations and `LIMIT ... OFFSET` paging
- **INSERT, UPDATE and DELETE**: several rows of values, `INSERT ... SELECT` and `UPDATE ... FROM`
- **CALL**, with the procedure and its arguments, in order
- **`BEGIN ... END` blocks**, with each statement broken down and the `EXCEPTION` part as text
- **Transactions**: `BEGIN [TRANSACTION]`, `COMMIT` and `ROLLBACK`
- **Scripts** split on `;`, but not inside strings, comments, blocks, `IF`, `CASE`, loops or procedure bodies
- **Names** such as `` `my-project.dataset.table` `` in one pair of backticks, or `my-project.dataset.table` without any, kept as written
- **Strings** `'...'`, `"..."`, `'''...'''` and `"""..."""`, and the raw and bytes forms `r''`, `b''` and `rb''`
- **Comments** `--`, `#` and `/* */`, kept with their clause
- **Parameters** `@name` and `?`; system variables such as `@@error.message` aren't parameters

---

## Installation

```bash
dotnet add package SqlTools.QueryBreakdown.BigQuery
```

**Dependencies:**
- `SqlTools.QueryBreakdown.SqlServer`, and through it the core
- .NET 8.0+

---

## Queries

```csharp
using SqlTools.Breakdowns.BigQuery;

var query = QueryBreakdown.Parse(
    "SELECT * EXCEPT (cost), FROM my-project.sales.orders WHERE team = @team "
    + "QUALIFY ROW_NUMBER() OVER (ORDER BY day) = 1 LIMIT 10 OFFSET 5");
// query.SelectClause.Clause == "* EXCEPT (cost)": the trailing comma is left out
// query.FromClause.Clause == "my-project.sales.orders"
// query.QualifyClause.Clause == "ROW_NUMBER() OVER (ORDER BY day) = 1"
// query.FetchClause.Clause == "10", query.OffsetClause.Clause == "5"
```

| Property | Holds |
|---|---|
| `QualifyClause` | The text after `QUALIFY` |
| `WindowClause` | The text after `WINDOW` |
| `SetOperationClause` | `UNION ALL`, `EXCEPT DISTINCT` and the like, with the queries after them, as text. `ORDER BY` and `LIMIT` after them are the whole query's |
| `SetupClauses` | `DECLARE`, `SET` and `CREATE TABLE ... AS` before the query |

An offset set in code without a `LIMIT` gets the largest one there is, as BigQuery has no `OFFSET` without `LIMIT`. `ParameterList` has a `?` for each one in the query.

## INSERT, UPDATE, DELETE and CALL

```csharp
var insert = InsertBreakdown.Parse("INSERT d.users (id, name) VALUES (1, 'Ann'), (2, 'Bo')");
// insert.ValuesClause.Clause == "1, 'Ann'", insert.AdditionalRows[0] == "2, 'Bo'"

var call = ProcedureBreakdown.Parse("CALL d.close_month(DATE '2026-01-01', total)");
// call.PositionalParameters: "DATE '2026-01-01'" and "total"
```

`INSERT` and `DELETE` are written with `INTO` and `FROM`, which BigQuery lets you leave out. The query of `INSERT ... SELECT` is in `SourceQuery`, as text.

## Blocks, transactions and scripts

`BEGIN` means two things in BigQuery:

- `BEGIN ... END` is a block. `BlockBreakdown` gives its `Statements`, its `Label` and its `ExceptionSection`.
- `BEGIN` or `BEGIN TRANSACTION`, with nothing else before the semicolon, starts a transaction. `TransactionBreakdown` keeps it, `COMMIT` and `ROLLBACK` as their text, and writes a comment that says what each does.

```csharp
var script = new QueryBreakdownCollection();
script.ParseScript("BEGIN TRANSACTION; DELETE d.log WHERE TRUE; COMMIT; SELECT COUNT(*) FROM d.log;");
// script.Breakdowns: a TransactionBreakdown, a DeleteBreakdown, a TransactionBreakdown and a QueryBreakdown
var sql = script.GetBigQueryScript();
```

`StatementBreakdown.Parse(statement)` breaks down any one statement. One it doesn't know is kept as its text in a `RawSqlBreakdown`.

## Known limitations

- These are kept as text: `MERGE`, `IF`, `CASE` and loop statements, `EXECUTE IMMEDIATE`, `CREATE`, pipe syntax (`|>`), and queries that start with a bracket or with `FROM`.
- `QueryBreakdown.Parse` refuses pipe syntax and queries that start with a bracket or with `FROM`. `StatementBreakdown.Parse` and scripts take them.
- A table name with a dash and no dot isn't seen as one name after a comma, as in `FROM a, my-table`. Its text is still kept.
- Parameters named in backticks, such as `` @`name` ``, aren't listed.
- A string over several lines inside a CTE added with `AddWithClause` gets its lines indented, which changes its value. CTEs read from a query keep theirs.

## Related Documentation

- [SqlUtilities.SqlServer.md](SqlUtilities.SqlServer.md) - the SQL Server package this one is built on
- [src/SqlTools.BigQuery/README.md](../src/SqlTools.BigQuery/README.md) - the package's README
