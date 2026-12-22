# SqlTools.Redshift

**Amazon Redshift SQL Query Analysis and Breakdown**

---

## Overview

The `SqlTools.Redshift` package reads Amazon Redshift statements into their clauses and writes them back. Redshift is built on PostgreSQL 8, so the package is built on `SqlTools.PostgreSql`, as `SqlTools.MariaDb` is built on `SqlTools.MySql`: Redshift's `QueryBreakdown` derives from PostgreSQL's, reads with PostgreSQL's parser and expression reader, and adds what Redshift has of its own.

### Key Features

- **SELECT** with CTEs, set operations, and `LIMIT ... OFFSET` or `SELECT TOP n` paging
- **INSERT, UPDATE and DELETE**, with `DEFAULT VALUES`, `INSERT ... SELECT`, `UPDATE ... FROM` and `DELETE ... USING`
- **COPY and UNLOAD**, broken down into their table or query, S3 location, authorization and options
- **CALL**, **PL/pgSQL blocks** and **transaction statements**
- **Scripts** split on `;` outside strings, quoted names, comments, `$$` bodies and blocks
- **Parameters** `$1`, `$2`, ... as in PostgreSQL
- What Redshift doesn't have, `RETURNING` and `ON CONFLICT`, is refused with an error that says so

---

## Installation

```bash
dotnet add package SqlTools.QueryBreakdown.Redshift
```

**Dependencies:**
- `SqlTools.QueryBreakdown.PostgreSql`, and through it `SqlTools.QueryBreakdown.SqlServer` and the core
- .NET 8.0+

---

## What it reuses from PostgreSQL

| Part | Redshift's | Built on |
|---|---|---|
| `Breakdowns.Redshift.QueryBreakdown` | Reads `TOP n` into `FetchClause` and writes it back; refuses `TOP` with `LIMIT` | `Breakdowns.PostgreSql.QueryBreakdown`: its clauses, `$n` parameter numbering and `LIMIT ... OFFSET` |
| `Statements.Redshift.StatementParser` | Keeps a `CREATE PROCEDURE` whole | `Statements.PostgreSql.StatementParser` |
| `Statements.Redshift.StatementReader` | Reads PartiQL paths such as `c.orders[0].id` as one name, and passes over `::type` | `Statements.PostgreSql.StatementReader` |
| `Statements.Redshift.StatementExpressionParser` | Reads `APPROXIMATE COUNT(...)`, passes over `WITHIN GROUP (...)` | `Statements.PostgreSql.StatementExpressionParser` |
| `Visitors.Redshift.CommandVisitor` | Writes expressions as PostgreSQL does | `Visitors.PostgreSql.CommandVisitor` |

The query stays Redshift's when it's used through the base type: `CreateCommandVisitor`, `DialectParser`, `CreateExpressionParser` and `ParseQuery` are Redshift's, so expressions, added text and CTEs are written and read as Redshift's.

---

## Queries

```csharp
using SqlTools.Breakdowns.Redshift;

var query = QueryBreakdown.Parse("SELECT TOP 10 region, NVL(SUM(amount), 0) AS total FROM sales WHERE sold > DATEADD(day, -7, GETDATE()) GROUP BY region");
// query.FetchClause.Clause == "10", query.IsTopPaging == true
// query.GetSql() starts with "SELECT TOP 10"
```

`GETDATE()`, `NVL`, `DATEADD`, `DATEDIFF`, `LISTAGG ... WITHIN GROUP`, `APPROXIMATE COUNT(DISTINCT ...)`, `SUPER` values and PartiQL paths stay in their clauses as written. The `DISTSTYLE`, `DISTKEY`, `SORTKEY` and `ENCODE` of a `CREATE TABLE` before the query, or of its `CREATE TABLE ... AS`, stay in `SetupClauses`.

## DML and CALL

```csharp
var delete = DeleteBreakdown.Parse("DELETE FROM events USING old_users u WHERE events.user_id = u.id");
// delete.FromClause.Clause == "events", delete.UsingClause.Clause == "old_users u"

InsertBreakdown.TryParse("INSERT INTO t (a) VALUES (1) RETURNING a", out _, out var error);
// error == "Redshift has no RETURNING clause: query the rows after the statement instead."
```

## COPY and UNLOAD

| `CopyBreakdown` | Holds |
|---|---|
| `TableName`, `ColumnList` | The table, and the columns without their brackets |
| `Source`, `SourceLocation` | The string after `FROM`, and its text |
| `Authorization` | `IAM_ROLE ...`, `[WITH] CREDENTIALS ...`, or `ACCESS_KEY_ID ... SECRET_ACCESS_KEY ... [SESSION_TOKEN ...]` |
| `Options` | Each option with its argument, such as `FORMAT AS CSV`, `IGNOREHEADER 1` or `GZIP` |

| `UnloadBreakdown` | Holds |
|---|---|
| `Query` | The query as SQL: the string's text, each `''` or `\'` one quote and each backslash escape the character it stands for. `GetQueryBreakdown()` breaks it down |
| `Destination`, `DestinationLocation` | The string after `TO`, and its text |
| `Authorization` | As in COPY |
| `Options` | Each option, such as `FORMAT AS PARQUET`, `PARTITION BY (region) INCLUDE` or `MAXFILESIZE 100 MB` |

```csharp
var copy = CopyBreakdown.Parse("COPY sales FROM 's3://bucket/sales/' IAM_ROLE default FORMAT AS CSV IGNOREHEADER 1");
copy.AddOption("REGION 'us-east-1'");
var sql = copy.GetSql();
```

## Blocks, transactions and scripts

`BlockBreakdown` reads the PL/pgSQL block of a procedure's body: its `Label`, `Declarations`, `Statements` and `ExceptionSection`. `BEGIN;`, `BEGIN TRANSACTION`, `START TRANSACTION`, `COMMIT`, `END`, `ROLLBACK` and `ABORT` are `TransactionBreakdown`s, whose `Action` says what each does.

`QueryBreakdownCollection.ParseScript` breaks down each statement of a script with `StatementBreakdown.Parse`; one it doesn't know, such as `CREATE`, `MERGE` or `VACUUM`, is kept as its text in a `RawSqlBreakdown`. `GetRedshiftScript()` writes them back, each ending with a semicolon.

## Related Documentation

- [SqlUtilities.PostgreSql.md](SqlUtilities.PostgreSql.md) - the PostgreSQL package this one is built on
- [src/SqlTools.Redshift/README.md](../src/SqlTools.Redshift/README.md) - the package's README, with its known limitations
