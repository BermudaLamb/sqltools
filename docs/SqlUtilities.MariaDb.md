# SqlTools.MariaDb

**MariaDB Query Analysis and Breakdown**

---

## Overview

The `SqlTools.MariaDb` package reads MariaDB statements into their clauses and writes them back, for MariaDB 10.6 and later. It's built on `SqlTools.MySql`, as `SqlTools.Redshift` is built on `SqlTools.PostgreSql`: MariaDB's breakdowns derive from MySQL's, so what that package reads, this one does too. This page lists what MariaDB adds; see [SqlUtilities.MySql.md](SqlUtilities.MySql.md) for the rest.

### Key Features

- **Paging** with `OFFSET n ROWS FETCH FIRST n ROWS ONLY` or `WITH TIES`, as well as `LIMIT`, and `LIMIT ... ROWS EXAMINED n`
- **Set operations** `UNION`, `INTERSECT` and `EXCEPT`, with `ALL` or `DISTINCT`, kept apart from the first query's clauses
- **Locks** `FOR UPDATE` and `LOCK IN SHARE MODE`, with `WAIT n`, `NOWAIT` or `SKIP LOCKED`
- **RETURNING** on `INSERT`, `REPLACE` and `DELETE`, and on `UPDATE`, which needs MariaDB 13.0 or later
- **REPLACE**, read as an `InsertBreakdown` with `IsReplace`
- **Temporal tables**: `FOR PORTION OF` on `UPDATE` and `DELETE`; `FOR SYSTEM_TIME` stays with its table in the FROM clause, and `DELETE HISTORY` is read
- **Sequences**: `NEXT VALUE FOR s`, `NEXTVAL(s)` and the like stay in the clause they're in; `CREATE SEQUENCE` is kept as text
- **Blocks** `BEGIN NOT ATOMIC ... END`, and `FOR ... DO ... END FOR` loops in a block or script
- **SET STATEMENT** `variable = value FOR statement`, with the statement broken down
- **Comments**: a `/*M! ... */` comment is code to MariaDB, so it stays in the text, as `/*! ... */` does

---

## Installation

```bash
dotnet add package SqlTools.QueryBreakdown.MariaDb
```

**Dependencies:**
- `SqlTools.QueryBreakdown.MySql`, and through it `SqlTools.QueryBreakdown.SqlServer` and the core
- .NET 8.0+

---

## Queries

```csharp
using SqlTools.Breakdowns.MariaDb;

var query = QueryBreakdown.Parse(
    "SELECT id FROM a INTERSECT SELECT id FROM b ORDER BY id OFFSET 10 ROWS FETCH FIRST 5 ROWS WITH TIES");
// query.FromClause.Clause == "a"
// query.SetOperationClause.Clause == "INTERSECT SELECT id FROM b"
// query.OffsetClause.Clause == "10", query.FetchClause.Clause == "5", query.IsWithTies == true
```

| Property | Holds |
|---|---|
| `SetOperationClause` | `UNION`, `INTERSECT` or `EXCEPT` and the queries after it, as text |
| `IsOffsetFetchPaging` | Whether paging is written as `OFFSET ... FETCH` rather than `LIMIT` |
| `IsWithTies` | Whether `FETCH` also returns the rows that tie with the last one. `LIMIT` can't, so the paging is then written as `OFFSET ... FETCH ... WITH TIES`; MariaDB wants an `ORDER BY` with it |

Paging is written as it was read. In a query built in code it's `LIMIT`, unless `IsOffsetFetchPaging` or `IsWithTies` is set.

## INSERT, REPLACE, UPDATE and DELETE

```csharp
var insert = InsertBreakdown.Parse(
    "INSERT INTO stock (id, n) VALUES (1, 5) ON DUPLICATE KEY UPDATE n = VALUE(n) RETURNING id, n");
// insert.OnDuplicateKeyUpdateClause.Clause == "n = VALUE(n)"
// insert.ReturningClause.Clause == "id, n"

var delete = DeleteBreakdown.Parse("DELETE FROM rates FOR PORTION OF valid FROM '2024-01-01' TO '2025-01-01' WHERE id = 1");
// delete.ForPortionOfClause.Clause == "valid FROM '2024-01-01' TO '2025-01-01'"
```

## Blocks, calls and scripts

```csharp
var collection = new QueryBreakdownCollection();
collection.ParseScript(@"
CREATE SEQUENCE s;
SET STATEMENT max_statement_time = 1 FOR SELECT NEXTVAL(s);
BEGIN NOT ATOMIC
  FOR i IN 1..3 DO
    INSERT INTO t VALUES (i);
  END FOR;
END;");
// collection.Breakdowns: a RawSqlBreakdown, a SetStatementBreakdown and a BlockBreakdown
var script = collection.GetMariaDbScript();
```

## Known limitations

- What `SqlTools.MySql` doesn't break down isn't broken down here either, except `REPLACE`: `INSERT ... SELECT`, `INSERT ... SET`, and the statements of an `IF` or a loop.
- A query that starts with a bracket, such as `(SELECT ...) UNION SELECT ...`, is kept as text.
- `INTO` after the paging stays with the row count.
- Oracle mode (`sql_mode=ORACLE`) isn't covered.
- MySQL's `LATERAL`, `->` and `->>` operators and row aliases aren't MariaDB's. An INSERT with a row alias isn't read; the others aren't checked for.

## Related Documentation

- [SqlUtilities.MySql.md](SqlUtilities.MySql.md) - the MySQL package this one is built on
- [src/SqlTools.MariaDb/README.md](../src/SqlTools.MariaDb/README.md) - the package's README
