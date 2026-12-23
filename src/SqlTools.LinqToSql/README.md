# SqlTools.LinqToSql

LINQ to SQL support for SQL Utilities, providing query breakdown and analysis capabilities for LINQ to SQL queries.

## Overview

This library extends SqlTools to work with LINQ to SQL queries, allowing you to:

- Analyze LINQ query expressions
- Break down LINQ queries into their component parts
- Convert LINQ expressions to QueryBreakdown objects
- Generate SQL representations from LINQ queries
- Visualize LINQ query structure

## Features

### LINQ Query Analysis
- Extract SELECT, WHERE, JOIN, GROUP BY, and ORDER BY operations from LINQ expressions
- Identify data sources and table references
- Analyze query composition and complexity

### QueryBreakdown Integration
- Convert LINQ `IQueryable<T>` to `QueryBreakdown` objects
- Support for common LINQ methods: `Where`, `Select`, `OrderBy`, `GroupBy`, `Join`, etc.
- Parameter extraction and analysis

### Expression Visitors
- Custom expression visitors for LINQ expression trees
- Support for method call expressions, lambda expressions, and member access
- Handles both query syntax and method syntax

## Installation

```bash
dotnet add package SqlTools.QueryBreakdown.LinqToSql
```

## Usage

### Basic Query Breakdown

```csharp
using SqlTools.Breakdowns.LinqToSql;
using System.Linq;

// Your LINQ to SQL query
var query = from user in context.Users
            where user.Age > 21
            orderby user.Name
            select new { user.Id, user.Name, user.Email };

// Analyze the query
var breakdown = LinqQueryBreakdown.Analyze(query);

// Access breakdown components
Console.WriteLine($"Select: {breakdown.SelectClause}");
Console.WriteLine($"From: {breakdown.FromClause}");
Console.WriteLine($"Where: {breakdown.WhereClause}");
Console.WriteLine($"OrderBy: {breakdown.OrderByClause}");
```

### Expression Analysis

```csharp
using SqlTools.Visitors.LinqToSql;

// Analyze a specific expression
Expression<Func<User, bool>> predicate = u => u.Age > 21 && u.Status == "Active";

var visitor = new LinqExpressionVisitor();
visitor.Visit(predicate);

// Get analysis results
var conditions = visitor.GetConditions();
var parameters = visitor.GetParameters();
```

### SQL Generation

```csharp
// Generate SQL from LINQ query
var breakdown = LinqQueryBreakdown.Analyze(query);
string sql = breakdown.GetSql();

Console.WriteLine(sql);
// Output: SELECT u.Id, u.Name, u.Email FROM Users u WHERE u.Age > 21 ORDER BY u.Name
```

### Other Dialects

A breakdown can be written in SQL Server, PostgreSQL, Snowflake, Oracle (#170), MySQL (#178), MariaDB (#179), SQLite (#180), BigQuery (#181), Redshift (#182) or SAP ASE (#183) SQL, and converted between them:

```csharp
using SqlTools.Converters.LinqToSql;

string oracle = breakdown.ToOracleSql();            // also ToSqlServerSql, ToPostgreSqlSql, ToSnowflakeSql, ToMySqlSql, ToMariaDbSql, ToSqliteSql, ToBigQuerySql, ToRedshiftSql, ToSapAseSql
var postgres = breakdown.ConvertToPostgreSqlBreakdown();

// Any dialect's QueryBreakdown to another: "sqlserver", "postgresql", "snowflake", "oracle", "mysql", "mariadb", "sqlite", "bigquery", "redshift", "sapase" or "linq"
var query = SqlTools.Breakdowns.Oracle.QueryBreakdown.Parse("SELECT id FROM employees WHERE dept_id = :dept FETCH FIRST 5 ROWS ONLY");
var sqlServer = query.ConvertToDialect("sqlserver");
```

`SqlDialectConverter.Convert(sql, SqlDialect.SqlServer, SqlDialect.Oracle)` rewrites SQL text from one dialect to another, keeping comments and layout. For Oracle it writes `:name` parameters, double-quoted names, `NVL`, `SYSDATE` and `SYSTIMESTAMP`, `||`, `FETCH FIRST n ROWS ONLY` and `OFFSET n ROWS` paging, and `FROM DUAL` for a SELECT without FROM; going from Oracle it does the reverse, dropping `FROM DUAL` for SQL Server and PostgreSQL.

For MySQL (8.0, in its default SQL mode) it writes backtick names, `@name` and `?` parameters, `IFNULL`, `NOW()`, `CHAR_LENGTH`, `DATE_ADD`, `CONCAT(a, b)` for text joined with `||` or `+`, and `LIMIT n OFFSET m`, and drops `dbo.` and `public.`. Going from MySQL, `"text"` is a string, `||` means OR, `LIMIT m, n` has its offset first, and each `?` is numbered (`$1`, `:1` or `@p1`) except for Snowflake, which has `?` too. What has no exact form, such as `ISNULL(x)`, `DATE_FORMAT` or an expression in LIMIT, is kept as written and listed in `KeptAsWritten` with why.

For MariaDB (10.6 and later) it follows MySQL's rules, with MariaDB's own forms where it has them: `OFFSET n ROWS FETCH NEXT n ROWS ONLY` is left as it is, `TOP (n) WITH TIES` becomes `FETCH FIRST n ROWS WITH TIES`, and a sequence's next value is `NEXT VALUE FOR s` or `NEXTVAL(s)`, converted to and from `nextval('s')` and `s.NEXTVAL`. Between MySQL and MariaDB only what differs is rewritten: `a->'$.b'` becomes `JSON_EXTRACT(a, '$.b')`, `FOR SHARE` becomes `LOCK IN SHARE MODE`, and `OFFSET … FETCH` becomes `LIMIT`. What only one of them has, such as `ANY_VALUE`, `LATERAL`, `RETURNING` or `LIMIT … ROWS EXAMINED`, is kept as written and listed in `KeptAsWritten`.

For SQLite (3.3.5 and later) it writes `"name"` quotes, `?1` and named parameters, `IFNULL`, `LENGTH`, `SUBSTR`, `INSTR`, `CASE WHEN` for `IIF`, `||` for text joined with `+` or `CONCAT`, `GROUP_CONCAT`, `DATETIME(x, '1 day')` for `DATEADD`, and `LIMIT n OFFSET m` (`LIMIT -1` for an offset alone), and drops `dbo.`, `public.` and `FROM DUAL`. SQLite's `CURRENT_TIMESTAMP` is UTC, so `GETDATE()` and `NOW()` become `DATETIME('now', 'localtime')`, and `CURRENT_TIMESTAMP` becomes `GETUTCDATE()` and the like. Going from SQLite, `[names]` and backticks are read, `==` is `=`, `a IS b` compares NULLs too, and `LIMIT m, n` has its offset first. What has no exact form, such as `strftime`, `GLOB` or `date('now', '-30 days')`, is kept as written and listed in `KeptAsWritten` with why, and so is what SQLite has only from a later version, such as `RIGHT JOIN` (3.39).

For BigQuery (GoogleSQL) it writes backtick names, `@name` and `?` parameters, `\'` and `\\` in strings, `IFNULL`, `IF`, `LENGTH`, `STRPOS`, `SAFE_CAST` for `TRY_CAST`, `STRING`, `INT64` and the like in a CAST, `DATE_ADD(x, INTERVAL n DAY)` for `DATEADD`, `UNION DISTINCT` for a plain `UNION`, `EXCEPT DISTINCT` for `MINUS`, and `LIMIT n OFFSET m` (`LIMIT 9223372036854775807` for an offset alone). Going from BigQuery, `"text"`, `r'…'` and `'''…'''` are strings, `#` starts a comment, `` `project.dataset.table` `` is three names, `CURRENT_TIMESTAMP()` is UTC, and `DATE_ADD`, `DATE_SUB` and `TIMESTAMP_ADD` become each dialect's own. Snowflake has `QUALIFY` and `* EXCLUDE` too; for the others `QUALIFY`, `* EXCEPT (…)`, `SAFE.`, `WINDOW`, bytes and a table's project are kept as written and listed in `KeptAsWritten` with why.

For Redshift (built on PostgreSQL 8) it follows PostgreSQL's rules, with Redshift's own where they differ: `\` doubled in strings, as Redshift reads it as an escape, `GETDATE()` for the current time (its `NOW()` and `CURRENT_TIMESTAMP` run only on the leader node), `NVL` for `ISNULL` and `IFNULL`, SQL Server's `LEN`, `DATEADD`, `DATEDIFF`, `CHARINDEX` and `CONVERT(type, x)` as they are, `DATE_PART` for `DATEPART`, `LAST_DAY` for `EOMONTH`, `CASE WHEN` for `IIF`, `LISTAGG` for `STRING_AGG`, `VARCHAR(MAX)` for `TEXT` (Redshift's `TEXT` is `VARCHAR(256)`) and `VARBYTE` for `BYTEA`, `WITH RECURSIVE` with the CTE's column list, and `LIMIT n OFFSET m`. `ON CONFLICT`, `RETURNING`, `DISTINCT ON`, `RANGE` and `GROUPS` window frames, `WITH TIES` and a count or offset that's worked out are kept as written and listed in `KeptAsWritten` with why. Going from Redshift, `\'` and the other escapes in strings are read, `TOP n` is the others' paging, and `APPROXIMATE COUNT`, a SUPER path's `[0]` and Redshift's own functions, such as `CONVERT_TIMEZONE`, are kept as written with why.

For SAP ASE (15.5 and later, formerly Sybase ASE) it follows SQL Server's rules, as ASE's Transact-SQL is the language SQL Server's grew from, with ASE's own where they differ: `TOP n` without brackets for a number of rows alone, which every version runs, and `ROWS LIMIT n OFFSET m` for paging with an offset or a variable count, listed in `KeptAsWritten` as needing ASE 16.0 SP03 or later; `[name]` for `"name"` and backticks; `@name` parameters; `ISNULL` for `NVL` and `IFNULL`; `GETDATE()` for `NOW()`, `CURRENT_TIMESTAMP`, `SYSDATE` and `SYSDATETIME`; `CASE WHEN` for `IIF`, `IFF` and MySQL's `IF`; and `||` left as it is, as ASE joins text with it too. What ASE doesn't have is kept as written and listed in `KeptAsWritten` with why: CTEs, window functions (`OVER`), `INTERSECT`, `EXCEPT` and `MINUS`, `FULL` and `CROSS JOIN`, `APPLY`, more than one row of `VALUES`, `TOP … PERCENT` and `WITH TIES`, table hints, `LISTAGG`, `STRING_AGG` and `GROUP_CONCAT`, and SQL Server's `TRY_CONVERT`, `TRY_CAST`, `FORMAT`, `EOMONTH`, `CHOOSE`, `CONCAT_WS` and the like. Going from ASE, `ROWS LIMIT n OFFSET m` is the others' `LIMIT n OFFSET m` (`OFFSET … FETCH` for SQL Server), and its old outer joins (`*=` and `=*`), `COMPUTE`, `AT ISOLATION`, `FOR BROWSE`, `PLAN '…'`, `#temp` tables and its own functions, such as `STR_REPLACE`, are kept as written with why. An old outer join isn't rewritten as a `LEFT JOIN`: the inner table's other conditions in `WHERE` would then filter the joined rows instead of the join.

The C# writers (`ToLinq`, `ToEntityCode`, `ToQueryBreakdownCode`) take any dialect's query. A MySQL, MariaDB, SQLite or BigQuery `?` has no name, so LINQ calls them `p1`, `p2` and so on, and `skip` and `take` in LIMIT. BigQuery's `QUALIFY` and `WINDOW` are listed in `NotInLinq`, and `QueryBreakdownCode.Parse` reads them back, with its `SetOperationClause`, from `using SqlTools.Breakdowns.BigQuery;`. MariaDB's `WITH TIES`, `ROWS EXAMINED` and locks have no LINQ, so they're listed in `NotInLinq`; `ToQueryBreakdownCode` writes them, and `QueryBreakdownCode.Parse` reads them back with `using SqlTools.Breakdowns.MariaDb;`. It reads MySQL's with `using SqlTools.Breakdowns.MySql;`, and `query.IsOffsetFirst = true;` keeps `LIMIT ?, ?` in that order. `ConvertToDialect` leaves those three out, and BigQuery's `QUALIFY` and `WINDOW` too. A Redshift query is LINQ as PostgreSQL's is, with `TOP n` as `Take(n)` and its strings' escapes read; `QueryBreakdownCode.Parse` reads it back with `using SqlTools.Breakdowns.Redshift;`, and `query.IsTopPaging = true;` keeps `TOP`. A SAP ASE query is LINQ as SQL Server's is, with `TOP n` as `Take(n)` and `ROWS LIMIT n OFFSET m` as `Skip(m).Take(n)`; its `COMPUTE` clauses, its `FOR UPDATE`, `AT ISOLATION`, `FOR BROWSE` and `PLAN` options and an old outer join (`*=`, `=*`) are listed in `NotInLinq`. `QueryBreakdownCode.Parse` reads it back with `using SqlTools.Breakdowns.SapAse;`, with its `ComputeClause` and `OptionsClause`, and `query.IsRowsLimitPaging = true;` keeps `ROWS LIMIT`. `ConvertToDialect` leaves its `COMPUTE` and options out.

## Architecture

### Key Components

- **LinqQueryBreakdown**: Main class for analyzing LINQ queries and converting them to breakdown format
- **LinqExpressionVisitor**: Expression visitor for traversing LINQ expression trees
- **LinqToSqlConverter**: Converts LINQ expressions to SQL Server QueryBreakdown objects

### Supported LINQ Methods

- `Where` → WHERE clause
- `Select` → SELECT clause
- `OrderBy`, `OrderByDescending`, `ThenBy`, `ThenByDescending` → ORDER BY clause
- `GroupBy` → GROUP BY clause
- `Join`, `GroupJoin` → JOIN clauses
- `First`, `FirstOrDefault`, `Single`, `SingleOrDefault` → TOP 1
- `Take`, `Skip` → TOP n / OFFSET-FETCH
- `Distinct` → DISTINCT
- `Count`, `Sum`, `Average`, `Min`, `Max` → Aggregate functions

## Limitations

- LINQ to SQL translates to SQL Server T-SQL dialect
- Complex expressions may not be fully analyzed
- Some LINQ features may not have direct SQL equivalents
- Requires the query to be `IQueryable<T>` (not `IEnumerable<T>`)

## Integration with Markdown

Use with `SqlTools.Markdown` to generate visual diagrams:

```csharp
using SqlTools.Markdown.LinqToSql;

var breakdown = LinqQueryBreakdown.Analyze(query);
var generator = new QueryBreakdownGenerator();

string mermaidDiagram = generator.GenerateMermaidDiagram(breakdown, "User Query");
```

## See Also

- [SqlTools](../SqlTools/README.md) - Core SQL utilities
- [SqlTools.SqlServer](../SqlTools.SqlServer/README.md) - SQL Server support
- [SqlTools.PostgreSql](../SqlTools.PostgreSql/README.md), [SqlTools.Oracle](../SqlTools.Oracle/README.md), [SqlTools.MySql](../SqlTools.MySql/README.md), [SqlTools.MariaDb](../SqlTools.MariaDb/README.md), [SqlTools.Sqlite](../SqlTools.Sqlite/README.md), [SqlTools.BigQuery](../SqlTools.BigQuery/README.md) [SqlTools.Redshift](../SqlTools.Redshift/README.md) and [SqlTools.SapAse](../SqlTools.SapAse/README.md) - PostgreSQL, Oracle, MySQL, MariaDB, SQLite, BigQuery, Redshift and SAP ASE support
- [SqlTools.Markdown](../SqlTools.Markdown/README.md) - Markdown generation

## License

MIT License - Copyright © Lambda Associates 2024-2026
