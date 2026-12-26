# SqlTools.MySql

**MySQL Query Analysis and Breakdown**

---

## Overview

The `SqlTools.MySql` package reads MySQL statements into their clauses and writes them back, for MySQL 8.0 and later. It's built on `SqlTools.SqlServer`, as most of the dialects are. MariaDB's own syntax is in `SqlTools.MariaDb`, which is built on this package.

### Key Features

- **Names and strings**: backtick names (a doubled backtick is one), and strings in `'...'` or `"..."` with doubled quotes and backslash escapes
- **Comments**: `#`, `-- ` and `/* */` go to the clause's comment; a `/*! ... */` version comment is code, so it stays in the text
- **Parameters**: `?`, listed as often as it's there and in order, and `@name` user variables, listed once; `@@name` is a system variable, not a parameter
- **Paging**: `LIMIT n`, `LIMIT n OFFSET m` and `LIMIT m, n`, with or without `ORDER BY`
- **INSERT** with several rows, `IGNORE` and `ON DUPLICATE KEY UPDATE`; **UPDATE and DELETE** with joins, `ORDER BY` and `LIMIT`
- **Compound statements** `[label:] BEGIN ... END [label]`, with the statements of the body broken down
- **Procedure calls** `CALL name(arguments)`
- **Scripts** split on `;` and on the delimiter a `DELIMITER` line sets, but not inside strings, comments or `BEGIN ... END`

---

## Installation

```bash
dotnet add package SqlTools.QueryBreakdown.MySql
```

**Dependencies:**
- `SqlTools.QueryBreakdown.SqlServer`, and through it the core
- .NET 8.0+

---

## Queries

```csharp
using SqlTools.Breakdowns.MySql;

var query = QueryBreakdown.Parse("SELECT id, name FROM employees WHERE dept_id = ? ORDER BY name LIMIT 10, 5");
// query.OffsetClause.Clause == "10", query.FetchClause.Clause == "5"
// query.ParameterList holds one parameter, named ?
// query.GetSql() ends its paging with: LIMIT 5 OFFSET 10
```

`QueryBreakdown.TryParse(sql, out var query, out var error)` returns false with the reason instead of throwing.

| Clause | Holds |
|---|---|
| `FetchClause` | The row count of `LIMIT` |
| `OffsetClause` | The offset of `LIMIT`, from either form |

Paging is written as `LIMIT n OFFSET m`. An offset with no count is written as MySQL documents it, `LIMIT 18446744073709551615 OFFSET m`, and that count is read back as no limit. Expressions added with `AddSelectExpression`, `AddWhereExpression` and the like are written with backtick names and `@name` parameters.

## INSERT, UPDATE and DELETE

```csharp
var insert = InsertBreakdown.Parse(
    "INSERT IGNORE INTO stock (id, n) VALUES (1, 5), (2, 7) ON DUPLICATE KEY UPDATE n = VALUES(n)");
// insert.Modifiers == "IGNORE"
// insert.ValuesClause.Clause == "1, 5", insert.AdditionalRows[0] == "2, 7"
// insert.OnDuplicateKeyUpdateClause.Clause == "n = VALUES(n)"

var delete = DeleteBreakdown.Parse("DELETE FROM logs WHERE done = 1 ORDER BY created LIMIT 1000");
// delete.OrderByClause.Clause == "created", delete.LimitClause.Clause == "1000"
```

## Blocks, calls and scripts

`BlockBreakdown.Parse(sql)` reads a `BEGIN ... END` on its own, and `StatementBreakdown.Parse(statement)` breaks down any one statement by its first word. A statement it doesn't know, such as `CREATE PROCEDURE`, is kept as its text in a `RawSqlBreakdown`.

```csharp
var collection = new QueryBreakdownCollection();
collection.ParseScript(@"
SELECT 1;
DELIMITER //
CREATE PROCEDURE p()
BEGIN
  SELECT 1;
END//
DELIMITER ;
CALL p();");
// collection.Breakdowns: a QueryBreakdown, a RawSqlBreakdown with the CREATE PROCEDURE, and a ProcedureBreakdown
var script = collection.GetMySqlScript();   // writes the procedure between DELIMITER lines
```

## Known limitations

- `INSERT ... SELECT`, `INSERT ... SET`, a row alias (`VALUES (...) AS new`) and `REPLACE` aren't broken down.
- `FOR UPDATE` and other text after `LIMIT` stays with the row count or offset.
- A parsed `WITH` is written back from its text, `GetWithClauseValue()`. `WithClauses` lists its CTEs, but changing one there doesn't change the SQL.
- `DECLARE`, `SET`, `IF`, `CASE` and loops in a block are kept as text.

## Related Documentation

- [SqlUtilities.SqlServer.md](SqlUtilities.SqlServer.md) - the SQL Server package this one is built on
- [SqlUtilities.MariaDb.md](SqlUtilities.MariaDb.md) - the MariaDB package, built on this one
- [src/SqlTools.MySql/README.md](../src/SqlTools.MySql/README.md) - the package's README
