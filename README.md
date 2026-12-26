# SqlTools


## General Information
SQL QueryBreakdown reads a SQL query and splits it into its parts: what it selects, which tables it joins, which rows it keeps, how it groups and sorts them, and which values it needs. You can then read, explain, check, change or convert it a part at a time. It only reads the text; it never runs the query or connects to a database.

* **QueryBreakdown** is one query, split into its parts. Everything else is built on it.
* **SqlTools** is the set of .NET libraries in this repository that make breakdowns and work with them.
* **SQL Playground** is a web page for trying the libraries on your own queries. Its **About SQL QueryBreakdown** page (`/about`) shows what they can do, with an example.

With the libraries you can write a query up as Markdown with diagrams, convert it between dialects, turn it into LINQ and C# and back, check it against rules, and analyse a whole script:

```csharp
using SqlTools.Breakdowns.LinqToSql;
using SqlTools.Breakdowns.SqlServer;
using SqlTools.Markdown.SqlServer;

var sql = """
    SELECT TOP 10 c.Name, SUM(o.Total) AS Revenue
    FROM Customers c
    JOIN Orders o ON o.CustomerId = c.Id
    WHERE o.OrderDate >= @since
      AND ISNULL(c.Region, 'EU') = 'EU'
    GROUP BY c.Name
    HAVING SUM(o.Total) > 1000
    ORDER BY Revenue DESC
    """;

var query = QueryBreakdown.Parse(sql);

// Read one part
Console.WriteLine(query.WhereClause);

// Write it up, with a diagram
string markdown = QueryBreakdownGenerator.GenerateMermaidDiagram(query, "Top customers");

// Convert it, and see what couldn't be converted
var result = SqlDialectConverter.Convert(sql, SqlDialect.SqlServer, SqlDialect.PostgreSql);
Console.WriteLine(result.Sql);
foreach (var note in result.KeptAsWritten) Console.WriteLine(note);
```

### Core Features
* **QueryBreakdown**: Deep parsing of SELECT statements into component parts (SELECT, FROM, WHERE, GROUP BY, HAVING, ORDER BY)
* **Expression Trees**: Type-safe expression building with operator overloading
* **WITH Clause Support**: Common Table Expressions (CTEs) parsing and generation
* **Comment Preservation**: Round-trip parsing that preserves SQL comments

### SQL Dialect Support
* **SQL Server**: Full T-SQL dialect support with bracket identifiers and @parameters
* **PostgreSQL**: PostgreSQL syntax with $n positional and :named parameters
* **Snowflake**: Snowflake SQL dialect with :parameters and uppercase identifiers
* **Oracle**: Oracle 12c and later, with :name and :1 bind parameters, OFFSET ... FETCH paging, PL/SQL blocks and SQL*Plus scripts
* **MySQL**: MySQL 8.0 and later, with backtick names, ? and @name parameters, LIMIT paging, BEGIN ... END blocks and DELIMITER scripts
* **MariaDB**: MariaDB 10.6 and later: what MySQL has, with RETURNING, OFFSET ... FETCH, INTERSECT and EXCEPT, FOR PORTION OF, SET STATEMENT and BEGIN NOT ATOMIC
* **SQLite**: SQLite syntax with ?, :name, @name and $name parameters, LIMIT ... OFFSET paging, upserts, triggers and scripts
* **BigQuery**: GoogleSQL with backtick names, @name and ? parameters, LIMIT ... OFFSET paging, QUALIFY, set operations, BEGIN ... END blocks and scripts
* **Amazon Redshift**: Redshift on its PostgreSQL base, with $n parameters, TOP or LIMIT paging, DML without RETURNING, COPY and UNLOAD, PL/pgSQL blocks and scripts
* **SAP ASE**: SAP ASE (Sybase) 15.5, 15.7 and 16.0 on its SQL Server base, with @name parameters, TOP or ROWS LIMIT paging, COMPUTE, the old *= outer joins, go batches, BEGIN ... END blocks and EXEC, refusing what only SQL Server has
* **SAP SQL Anywhere**: SQL Anywhere 12, 16 and 17 on its SQL Server base, in Watcom SQL or Transact-SQL, with TOP n START AT m, FIRST or LIMIT paging, ? and :name or @name parameters, KEY JOIN, ON EXISTING, CALL and EXEC, semicolon or go scripts and BEGIN ... END blocks, refusing what it doesn't have
* **LINQ to SQL**: Expression tree analysis for IQueryable queries

### Visualization
* **Mermaid Diagrams**: Generate flowcharts, sequence diagrams, and ER diagrams
* **Query Structure Visualization**: Visual representation of query clauses and flow
* **LINQ Method Chain Diagrams**: Visualize LINQ query execution pipelines
* **Collection Analysis**: Batch query analysis with parameter usage reports

### Integration
* **Entity Framework Core**: Persist and query QueryBreakdown objects with EF Core

### SQL Playground
* **Web playground**: a jsfiddle-style page for trying the library in a browser, with query, rules, batch and builder modes and shareable links. QA and production run on the NAS; see [docs/ops/playground.md](docs/ops/playground.md).

## Credits
This library is developed and maintained by Lambda Associates

## Documentation

Comprehensive documentation is available in the [docs](docs/) folder:

### Core Documentation
- **[API Documentation](docs/SqlUtilities.Core.md)** - Complete API reference with examples, CTEs included
- **[Releasing](docs/RELEASING.md)** - How a version tag publishes the packages to nuget.org

### Dialect-Specific Guides
- **[SQL Server Guide](docs/SqlUtilities.SqlServer.md)** - T-SQL specific features
- **[PostgreSQL Guide](docs/SqlUtilities.PostgreSql.md)** - PostgreSQL syntax and parameter support
- **[Amazon Redshift Guide](docs/SqlUtilities.Redshift.md)** - Redshift on its PostgreSQL base: TOP, COPY, UNLOAD and what Redshift refuses
- **[SAP ASE Guide](docs/SqlUtilities.SapAse.md)** - SAP ASE (Sybase) on its SQL Server base: TOP, ROWS LIMIT, COMPUTE, go batches and what ASE refuses
- **[SAP SQL Anywhere Guide](docs/SqlUtilities.SqlAnywhere.md)** - SAP SQL Anywhere on its SQL Server base: Watcom SQL and Transact-SQL, TOP n START AT m, LIMIT, CALL and what SQL Anywhere refuses
- **[Snowflake Guide](docs/SqlUtilities.Snowflake.md)** - Snowflake SQL specific features
- **[Oracle Guide](docs/SqlUtilities.Oracle.md)** - Bind parameters, OFFSET ... FETCH, PL/SQL blocks and SQL*Plus scripts
- **[MySQL Guide](docs/SqlUtilities.MySql.md)** - Backtick names, LIMIT, compound statements and DELIMITER scripts
- **[MariaDB Guide](docs/SqlUtilities.MariaDb.md)** - MariaDB on its MySQL base: RETURNING, OFFSET ... FETCH, FOR PORTION OF and SET STATEMENT
- **[SQLite Guide](docs/SqlUtilities.Sqlite.md)** - Upserts, RETURNING, triggers and transactions
- **[BigQuery Guide](docs/SqlUtilities.BigQuery.md)** - GoogleSQL: QUALIFY, set operations, blocks and scripts
- **[LINQ to SQL Guide](docs/SqlUtilities.LinqToSql.md)** - LINQ query analysis and expression trees

### Integration & Visualization
- **[Markdown Visualization](docs/SqlUtilities.Markdown.md)** - Mermaid diagram generation guide
- **[EFCore Integration](docs/EFCore_Integration_Guide.md)** - Entity Framework Core patterns
- **[Query Builder](docs/SqlUtilities.Query.md)** - Describe a query by its rows, values and filters with QueryConfig
- **[Rules](docs/SqlUtilities.Rules.md)** - Rule expressions over objects, in C# or a Markdown/LaTeX syntax

See the [documentation index](docs/README.md) for a complete list.

## Branching and Versioning

Work is done on short-lived branches, such as `feat/123-short-name` or `fix/123-short-name`, and squash-merged into `main` through a pull request. Branches don't get package versions of their own.

A release is a tag. Every package is released together, with the version of a `vX.Y.Z` tag (or `vX.Y.Z-beta.1` for a prerelease) on the published repo `bermudalamb/sqltools`; the `<Version>` in each `.csproj` isn't used. Versions follow [SemVer](https://semver.org/). See [docs/RELEASING.md](docs/RELEASING.md).

## Usage

### Build and Test

Build the solution:
```bash
dotnet build SqlTools.QueryBreakdown.sln
```

Run tests:
```bash
dotnet test SqlTools.QueryBreakdown.sln
```

### TestContainer Integration Tests

The `testContainers` folder contains real-world integration tests for PostgreSQL and SQL Server using Docker containers. These tests are **not included in the main solution** to keep CI/CD builds fast and avoid Docker dependencies in the build pipeline.

**Requirements:**
- Docker Desktop installed and running
- Tests take 1-2 minutes to run (container startup time)

**Run TestContainer Tests:**

```bash
# Run SQL Server integration tests (18 tests)
dotnet test testContainers/SqlTools.SqlServer.TestContainers

# Run PostgreSQL integration tests (17 tests)
dotnet test testContainers/SqlTools.PostgreSql.TestContainers

# Run all TestContainer tests (35 tests)
dotnet test testContainers/SqlTools.SqlServer.TestContainers
dotnet test testContainers/SqlTools.PostgreSql.TestContainers
```

**Note:** These integration tests are excluded from the main solution to support Docker-less build environments. They remain fully functional for local development and can be run independently as shown above.

#### Core & Dialect Packages
* **SqlTools.QueryBreakdown** - Core SQL parsing and expression library (project `src/SqlTools.SqlBreakdown`)
* **SqlTools.QueryBreakdown.SqlServer** - SQL Server (T-SQL) specific implementations
* **SqlTools.QueryBreakdown.PostgreSql** - PostgreSQL specific implementations with parameter analysis
* **SqlTools.QueryBreakdown.Snowflake** - Snowflake SQL specific implementations
* **SqlTools.QueryBreakdown.Oracle** - Oracle specific implementations: queries, DML, PL/SQL blocks, procedure calls and scripts
* **SqlTools.QueryBreakdown.MySql** - MySQL specific implementations: queries, DML, compound statements, CALL and scripts
* **SqlTools.QueryBreakdown.MariaDb** - MariaDB specific implementations, built on the MySQL package: queries, DML with RETURNING, compound statements, CALL and scripts
* **SqlTools.QueryBreakdown.Sqlite** - SQLite specific implementations: queries, DML with upsert and RETURNING, triggers, transaction statements and scripts
* **SqlTools.QueryBreakdown.BigQuery** - BigQuery (GoogleSQL) specific implementations: queries, DML, blocks, CALL, transaction statements and scripts
* **SqlTools.QueryBreakdown.Redshift** - Amazon Redshift specific implementations, built on the PostgreSQL package: queries, DML, COPY, UNLOAD, PL/pgSQL blocks, CALL, transaction statements and scripts
* **SqlTools.QueryBreakdown.SapAse** - SAP ASE (Sybase) specific implementations, built on the SQL Server package: queries, DML, BEGIN ... END blocks, EXEC, transaction statements and go-separated scripts
* **SqlTools.QueryBreakdown.SqlAnywhere** - SAP SQL Anywhere specific implementations, built on the SQL Server package: queries, DML, CALL and EXEC, BEGIN ... END blocks, transaction statements and scripts, in Watcom SQL or Transact-SQL
* **SqlTools.QueryBreakdown.LinqToSql** - LINQ to SQL query analysis and expression tree parsing

#### Integration & Visualization Packages
* **SqlTools.QueryBreakdown.Markdown** - Mermaid diagram generation for all SQL dialects
* **SqlTools.QueryBreakdown.EFCore** - Entity Framework Core integration for QueryBreakdown persistence
* **SqlTools.QueryBreakdown.Query** - The Builder's model: a query described by its rows, values and filters (`QueryConfig`), which each dialect's `ExpressionFactory` turns into WHERE conditions
* **SqlTools.QueryBreakdown.Rules** - Rule expressions over an object's properties, written in C# or in a Markdown/LaTeX syntax

### NuGet Packages

Each library above is a NuGet package with the name shown. Its project is in `src/`, named without `QueryBreakdown`: `SqlTools.QueryBreakdown.SqlServer` is `src/SqlTools.SqlServer`. The core library's project is `src/SqlTools.SqlBreakdown`, and its package is `SqlTools.QueryBreakdown`.

```bash
dotnet add package SqlTools.QueryBreakdown.SqlServer
```

A dialect package brings in what it's built on, and the core.

### Package Features

**Package Metadata:**
- Symbol packages (snupkg) for debugging support
- XML documentation included, for the members that have it
- MIT License
- README included in package

**Code Quality:**
- .NET 8.0 target framework
- Nullable reference types enabled
- .NET Analyzers and code style enforcement
- EditorConfig for consistent code style

### Releasing

The packages are published to nuget.org by a version tag, not by hand: see [docs/RELEASING.md](docs/RELEASING.md). To look at the packages before a release, pack them locally:

```bash
dotnet pack SqlTools.QueryBreakdown.sln -c Release -p:Version=1.2.3 -o ./artifacts
```

## Development

### Prerequisites
- .NET 8.0 SDK or later
- Visual Studio 2022 or VS Code with C# extension

### Code Quality Tools
- **Analyzers**: Enabled for all projects
- **Code Coverage**: Run tests with coverage using your preferred tool
- **SonarQube**: Static analysis issues are tracked

### API Guidelines
- Give public APIs XML documentation. Not every member has it yet, so the compiler warning for a missing one (CS1591) is turned off
- Follow [.NET API Design Guidelines](https://learn.microsoft.com/en-us/dotnet/standard/design-guidelines/)
- Maintain backward compatibility within major versions (SemVer)
