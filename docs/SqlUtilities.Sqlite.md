# SqlTools.Sqlite

**SQLite Query Analysis and Breakdown**

---

## Overview

The `SqlTools.Sqlite` package reads SQLite statements into their clauses and writes them back. It's built on `SqlTools.SqlServer`, as most of the dialects are. SQLite has no stored procedures, so this package has no `CALL`, `EXEC` or procedure breakdown.

### Key Features

- **SELECT** with every clause, CTEs, and `LIMIT` paging
- **INSERT, UPDATE and DELETE**: `INSERT OR REPLACE` and the like, several rows of values, `INSERT ... SELECT`, `ON CONFLICT` (upsert) and `RETURNING`
- **Triggers**: `CREATE TRIGGER`, with each statement of its body broken down
- **Transactions**: `BEGIN`, `COMMIT`, `END` and `ROLLBACK`
- **Scripts** split on `;`, but not inside strings, comments or trigger bodies
- **Names** `"name"`, `[name]` and `` `name` `` are read, and written back as `"name"`
- **Parameters** `?`, `?1`, `:name`, `@name` and `$name`, kept as written

---

## Installation

```bash
dotnet add package SqlTools.QueryBreakdown.Sqlite
```

**Dependencies:**
- `SqlTools.QueryBreakdown.SqlServer`, and through it the core
- .NET 8.0+

---

## Versions

Nothing here checks SQLite's version: newer syntax is read and written back as it is. `RETURNING` and the full upsert (several `ON CONFLICT` clauses, or `DO UPDATE` without naming the columns) need SQLite 3.35 or later.

---

## Queries

```csharp
using SqlTools.Breakdowns.Sqlite;

var query = QueryBreakdown.Parse("SELECT id, name FROM users WHERE team = :team LIMIT 10, 5");
// query.WhereClause.Clause == "team = :team"
// query.OffsetClause.Clause == "10", query.FetchClause.Clause == "5"
// query.GetSql() ends with: LIMIT 5 OFFSET 10
```

Paging needs no `ORDER BY`. An offset on its own is written `LIMIT -1 OFFSET m`, as SQLite has no `OFFSET` without `LIMIT`.

A bare `?` has no name, so `ParameterList` lists it by the number SQLite gives it: `?1`, `?2` and so on. The SQL keeps its `?`, except in `LIMIT ?, ?`: its two values change places when it's written back, so they get their numbers there.

## INSERT, UPDATE and DELETE

```csharp
var insert = InsertBreakdown.Parse(
    "INSERT OR IGNORE INTO users (id, name) VALUES (1, 'Ann'), (2, 'Bo') RETURNING id");
// insert.ConflictAction == "IGNORE"
// insert.ValuesClause.Clause == "1, 'Ann'", insert.MoreRows[0] == "2, 'Bo'"
// insert.ReturningClause.Clause == "id"
```

| Property | Holds |
|---|---|
| `ConflictAction` | The action of `INSERT OR` or `UPDATE OR`. `REPLACE INTO` is read, and written back, as `INSERT OR REPLACE INTO` |
| `SourceQuery` | The SELECT of `INSERT ... SELECT`, as text |
| `UpsertClause` | The text after `ON CONFLICT` |
| `ReturningClause` | The text after `RETURNING` |

## Triggers, transactions and scripts

`BEGIN` means two things in SQLite:

- In `CREATE TRIGGER`, `BEGIN ... END` holds the trigger's body. `TriggerBreakdown` gives its name, timing, event, table and condition, and its `Statements` are broken down.
- On its own, `BEGIN` starts a transaction, which `COMMIT`, `END` or `ROLLBACK` ends. It isn't a block. `TransactionBreakdown` keeps each of these as its text, and writes it with a comment that says so.

```csharp
var script = new QueryBreakdownCollection();
script.ParseScript("BEGIN; DELETE FROM log; COMMIT; SELECT count(*) FROM log;");
// script.Breakdowns: a TransactionBreakdown, a DeleteBreakdown, a TransactionBreakdown and a QueryBreakdown
var sql = script.GetSqliteScript();
```

`StatementBreakdown.Parse(statement)` breaks down any one statement. One it doesn't know, such as `CREATE TABLE`, is kept as its text in a `RawSqlBreakdown`.

## Known limitations

- `INSERT`, `UPDATE` and `DELETE` that start with `WITH`, and `INSERT ... DEFAULT VALUES`, are kept as text.
- A `UNION` isn't split: its later SELECTs stay in the text of the first one's clauses.
- A comment between an INSERT's, UPDATE's or DELETE's first words, such as `INSERT /* here */ INTO`, makes it text.

## Related Documentation

- [SqlUtilities.SqlServer.md](SqlUtilities.SqlServer.md) - the SQL Server package this one is built on
- [src/SqlTools.Sqlite/README.md](../src/SqlTools.Sqlite/README.md) - the package's README
