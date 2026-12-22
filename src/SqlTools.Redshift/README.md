# SqlTools.Redshift

The Amazon Redshift dialect of the QueryBreakdown SQL parsing and generation framework, published as `SqlTools.QueryBreakdown.Redshift`. It reads Redshift statements into their clauses, and writes them back.

Redshift is built on PostgreSQL 8, so this package is built on `SqlTools.PostgreSql`: its `QueryBreakdown` derives from PostgreSQL's and reads with PostgreSQL's parser and reader, with what Redshift adds.

## Features

- **SELECT**: every clause, with CTEs, set operations, and `LIMIT ... OFFSET` or `TOP n` paging
- **INSERT, UPDATE and DELETE**: several rows of values, `DEFAULT VALUES`, `INSERT ... SELECT`, `UPDATE ... FROM` and `DELETE ... USING`
- **COPY and UNLOAD**: the table or query, the S3 location, the authorization and each option
- **CALL**: the procedure and its arguments, in order
- **PL/pgSQL blocks**: `[<<label>>] [DECLARE ...] BEGIN ... [EXCEPTION ...] END`, each statement broken down
- **Transactions**: `BEGIN`, `START TRANSACTION`, `COMMIT`, `END`, `ROLLBACK` and `ABORT`
- **Scripts**: split on `;`, but not inside strings, quoted names, comments, `$$` bodies or blocks
- **Names and strings**: names in double quotes, strings in single quotes with `''` or `\'` for a quote and a backslash escaping the character after it, as in `'it\'s'`
- **Comments**: `--` and `/* */`, kept with their clause
- **Parameters**: `$1`, `$2`, ... as in PostgreSQL

## Queries

```csharp
using SqlTools.Breakdowns.Redshift;

var query = QueryBreakdown.Parse(
    "SELECT TOP 10 region, APPROXIMATE COUNT(DISTINCT user_id) AS users, "
    + "LISTAGG(name, ', ') WITHIN GROUP (ORDER BY name) AS names "
    + "FROM events e WHERE e.payload.device[0].os = 'ios' AND sold > DATEADD(day, -7, GETDATE()) GROUP BY region");
// query.FetchClause.Clause == "10", query.IsTopPaging == true: it's written back as SELECT TOP 10
// query.WhereClause.Clause holds the PartiQL path e.payload.device[0].os as written
```

`TOP n` and `LIMIT` are both the `FetchClause`. A query read with `TOP` is written with it, unless it has an `OFFSET`: then it's written as `LIMIT ... OFFSET`. Redshift doesn't take `TOP` and `LIMIT` together, so a query with both isn't read.

`GETDATE()`, `NVL`, `DATEADD`, `DATEDIFF`, `LISTAGG ... WITHIN GROUP`, `APPROXIMATE COUNT(DISTINCT ...)`, `SUPER` values, `::` casts and PartiQL paths such as `c.orders[0].id` stay in their clauses as written. `GetSelectExpressions()` reads a PartiQL path as one column, reads `APPROXIMATE COUNT(...)` as the count, and passes over `WITHIN GROUP (...)` and `::type`.

`SET` and `CREATE TABLE` statements before a query go to `SetupClauses`, with their `DISTSTYLE`, `DISTKEY`, `SORTKEY` and `ENCODE`, and so does the `CREATE TABLE ... AS` of the query.

## INSERT, UPDATE, DELETE and CALL

```csharp
var insert = InsertBreakdown.Parse("INSERT INTO sales.orders (id, note) VALUES (1, 'it''s'), ($1, NULL)");
// insert.ValuesClause.Clause == "1, 'it''s'", insert.AdditionalRows[0] == "$1, NULL"

var delete = DeleteBreakdown.Parse("DELETE FROM events USING old_users u WHERE events.user_id = u.id");
// delete.UsingClause.Clause == "old_users u"

var call = ProcedureBreakdown.Parse("CALL etl.load_day('2026-12-01')");
```

Redshift has no `RETURNING` and no `ON CONFLICT`. An `INSERT`, `UPDATE` or `DELETE` with either isn't read: `TryParse` gives false and an error that says so, and `Parse` throws a `FormatException` with it.

## COPY and UNLOAD

```csharp
var copy = CopyBreakdown.Parse(
    "COPY sales.orders (id, amount) FROM 's3://bucket/orders/' "
    + "IAM_ROLE 'arn:aws:iam::123456789012:role/Loader' FORMAT AS CSV IGNOREHEADER 1 REGION 'us-east-1'");
// copy.TableName.Clause == "sales.orders", copy.ColumnList.Clause == "id, amount"
// copy.Source.Clause == "'s3://bucket/orders/'", copy.SourceLocation == "s3://bucket/orders/"
// copy.Authorization.Clause == "IAM_ROLE 'arn:aws:iam::123456789012:role/Loader'"
// copy.Options: "FORMAT AS CSV", "IGNOREHEADER 1" and "REGION 'us-east-1'"

var unload = UnloadBreakdown.Parse(
    "UNLOAD ('SELECT * FROM users WHERE name <> ''bob''') TO 's3://bucket/users_' "
    + "IAM_ROLE default FORMAT AS PARQUET PARTITION BY (region)");
// unload.Query.Clause == "SELECT * FROM users WHERE name <> 'bob'": the string's text, as SQL
// unload.GetQueryBreakdown() breaks the query down
// unload.Destination.Clause == "'s3://bucket/users_'", unload.Authorization.Clause == "IAM_ROLE default"
```

The authorization is `IAM_ROLE`, `[WITH] CREDENTIALS`, or `ACCESS_KEY_ID`, `SECRET_ACCESS_KEY` and `SESSION_TOKEN`, wherever it is among the options. Each option is one clause, with its argument and its comments; the commas between options are left out. Each is written on a line of its own.

## Blocks and transactions

`BEGIN` means two things in Redshift:

- In a stored procedure's body, `BEGIN ... END` is a PL/pgSQL block. `BlockBreakdown` gives its `Label`, its `Declarations`, its `Statements` and its `ExceptionSection`.
- `BEGIN;`, `BEGIN TRANSACTION` and `BEGIN ISOLATION LEVEL ...` start a transaction. `TransactionBreakdown` keeps it, `COMMIT`, `END` and `ROLLBACK`, and says what each does in its `Action`.

## Scripts

```csharp
var script = new QueryBreakdownCollection();
script.ParseScript("BEGIN; COPY t FROM 's3://b/t/' IAM_ROLE default CSV; DELETE FROM t WHERE bad; END; SELECT COUNT(*) FROM t;");
// script.Breakdowns: a TransactionBreakdown, a CopyBreakdown, a DeleteBreakdown, a TransactionBreakdown and a QueryBreakdown
var sql = script.GetRedshiftScript();
```

`StatementBreakdown.Parse(statement)` breaks down any one statement. One it doesn't know is kept as its text in a `RawSqlBreakdown`.

## Known Limitations

- These are kept as text: `CREATE` (tables, views and procedures), `MERGE`, `ALTER`, `ANALYZE`, `VACUUM`, cursors, and PL/pgSQL's assignments, `RAISE`, `IF` and loops.
- `TOP` is read only as a number, as Redshift writes it: `TOP 10`.
- A backslash in a string always escapes the character after it, as Redshift reads it, so a string that ends in one is written `'C:\\'`: `'C:\'` isn't closed.
- An option that isn't one of COPY's or UNLOAD's documented ones is read as part of the option before it; as the first, the statement isn't read.

## Testing

```bash
dotnet test tests/SqlTools.Redshift.Tests
```

## License

See LICENSE in the repository root.
