# Documentation Index

This folder documents the SqlTools libraries, published to nuget.org as the `SqlTools.QueryBreakdown*` packages. For an overview and a first example, start with the main [README.md](../README.md).

## Packages

| Package | Page |
|---|---|
| `SqlTools.QueryBreakdown` (core) | [SqlUtilities.Core.md](SqlUtilities.Core.md) - parsing, expressions, CTEs and the API reference |
| `SqlTools.QueryBreakdown.SqlServer` | [SqlUtilities.SqlServer.md](SqlUtilities.SqlServer.md) - SQL Server (T-SQL) |
| `SqlTools.QueryBreakdown.PostgreSql` | [SqlUtilities.PostgreSql.md](SqlUtilities.PostgreSql.md) - PostgreSQL, with parameter support |
| `SqlTools.QueryBreakdown.Snowflake` | [SqlUtilities.Snowflake.md](SqlUtilities.Snowflake.md) - Snowflake |
| `SqlTools.QueryBreakdown.Oracle` | [SqlUtilities.Oracle.md](SqlUtilities.Oracle.md) - Oracle 12c and later: bind parameters, OFFSET ... FETCH, PL/SQL blocks and SQL*Plus scripts |
| `SqlTools.QueryBreakdown.MySql` | [SqlUtilities.MySql.md](SqlUtilities.MySql.md) - MySQL 8.0 and later: LIMIT, compound statements and DELIMITER scripts |
| `SqlTools.QueryBreakdown.MariaDb` | [SqlUtilities.MariaDb.md](SqlUtilities.MariaDb.md) - MariaDB 10.6 and later, built on MySQL's: RETURNING, OFFSET ... FETCH, FOR PORTION OF |
| `SqlTools.QueryBreakdown.Sqlite` | [SqlUtilities.Sqlite.md](SqlUtilities.Sqlite.md) - SQLite: upserts, RETURNING, triggers and transactions |
| `SqlTools.QueryBreakdown.BigQuery` | [SqlUtilities.BigQuery.md](SqlUtilities.BigQuery.md) - BigQuery (GoogleSQL): QUALIFY, blocks and scripts |
| `SqlTools.QueryBreakdown.Redshift` | [SqlUtilities.Redshift.md](SqlUtilities.Redshift.md) - Amazon Redshift, built on PostgreSQL's, with COPY and UNLOAD |
| `SqlTools.QueryBreakdown.SapAse` | [SqlUtilities.SapAse.md](SqlUtilities.SapAse.md) - SAP ASE (Sybase), built on SQL Server's, with COMPUTE, ROWS LIMIT and go batches |
| `SqlTools.QueryBreakdown.SqlAnywhere` | [SqlUtilities.SqlAnywhere.md](SqlUtilities.SqlAnywhere.md) - SAP SQL Anywhere, built on SQL Server's, in Watcom SQL or Transact-SQL |
| `SqlTools.QueryBreakdown.LinqToSql` | [SqlUtilities.LinqToSql.md](SqlUtilities.LinqToSql.md) - LINQ query analysis, SQL to LINQ and C# and back, and conversion between dialects |
| `SqlTools.QueryBreakdown.Markdown` | [SqlUtilities.Markdown.md](SqlUtilities.Markdown.md) - Markdown write-ups with Mermaid diagrams |
| `SqlTools.QueryBreakdown.EFCore` | [EFCore_Integration_Guide.md](EFCore_Integration_Guide.md) - storing and querying breakdowns with Entity Framework Core |
| `SqlTools.QueryBreakdown.Query` | [SqlUtilities.Query.md](SqlUtilities.Query.md) - the Builder's model: QueryConfig, Row, Value, Filter and FilterGroup |
| `SqlTools.QueryBreakdown.Rules` | [SqlUtilities.Rules.md](SqlUtilities.Rules.md) - rule expressions, in C# or a Markdown/LaTeX syntax |

## Guides

- **[SqlBreakdownCollection_Usage.md](SqlBreakdownCollection_Usage.md)** - working with collections of queries and analysing them together
- **[Rules.ClassDiagram.md](Rules.ClassDiagram.md)** - the classes of SqlTools.Rules, with C# and Markdown examples
- **[RELEASING.md](RELEASING.md)** - how a version tag publishes the packages to nuget.org

## Archive

[archive/](archive/) holds documents that are out of date and kept for their history: an early architecture review, the CTE work's status report, the EFCore project's creation summary, and old implementation plans. Each says at the top why it was archived.

## Getting started

1. Read [../README.md](../README.md) for an overview and basic usage.
2. Install the package for your dialect, and read its page above.
3. See [SqlUtilities.Core.md](SqlUtilities.Core.md) for the API the dialects share.

## Documentation Standards

- Markdown, with Mermaid diagrams where they help
- Code examples in C#
- Each statement about a package matches its code. Most dialect packages also have a README in `src/<project>/README.md`, with their known limitations
