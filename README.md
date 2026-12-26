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
- **[Architecture Review](docs/ARCHITECTURE_REVIEW.md)** - Design patterns, class hierarchies, and extensibility guide
- **[API Documentation](docs/SqlUtilities.Core.md)** - Complete API reference with examples
- **[NuGet Packaging](docs/NUGET_PACKAGING.md)** - Build and publishing guidelines

### Dialect-Specific Guides
- **[SQL Server Guide](docs/SqlUtilities.SqlServer.md)** - T-SQL specific features
- **[PostgreSQL Guide](docs/SqlUtilities.PostgreSql.md)** - PostgreSQL syntax and parameter support
- **[Amazon Redshift Guide](docs/SqlUtilities.Redshift.md)** - Redshift on its PostgreSQL base: TOP, COPY, UNLOAD and what Redshift refuses
- **[SAP ASE Guide](docs/SqlUtilities.SapAse.md)** - SAP ASE (Sybase) on its SQL Server base: TOP, ROWS LIMIT, COMPUTE, go batches and what ASE refuses
- **[SAP SQL Anywhere Guide](docs/SqlUtilities.SqlAnywhere.md)** - SAP SQL Anywhere on its SQL Server base: Watcom SQL and Transact-SQL, TOP n START AT m, LIMIT, CALL and what SQL Anywhere refuses
- **[Snowflake Guide](docs/SqlUtilities.Snowflake.md)** - Snowflake SQL specific features
- **[LINQ to SQL Guide](docs/SqlUtilities.LinqToSql.md)** - LINQ query analysis and expression trees

### Integration & Visualization
- **[Markdown Visualization](docs/SqlUtilities.Markdown.md)** - Mermaid diagram generation guide
- **[EFCore Integration](docs/EFCore_Integration_Guide.md)** - Entity Framework Core patterns
- **[WITH Clause Implementation](docs/WITHCLAUSE_NEXT_STEPS.md)** - CTE feature details

See the [documentation index](docs/README.md) for a complete list.

## Branching and Versioning

| branch     | version format        | example         |
| ---------- | --------------------- | --------------- |
| main       | #.#.#                 | 1.2.3           |
| feature/\* | #.#+1.0-featureName.# | 1.3.0-newfeat.1 |
| fix/\*     | #.#.#+1-fixName.#     | 1.2.4-bug.1     |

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
* **SqlTools** - Core SQL parsing and expression library
* **SqlTools.SqlServer** - SQL Server (T-SQL) specific implementations
* **SqlTools.PostgreSql** - PostgreSQL specific implementations with parameter analysis
* **SqlTools.Snowflake** - Snowflake SQL specific implementations
* **SqlTools.Oracle** - Oracle specific implementations: queries, DML, PL/SQL blocks, procedure calls and scripts
* **SqlTools.MySql** - MySQL specific implementations: queries, DML, compound statements, CALL and scripts
* **SqlTools.MariaDb** - MariaDB specific implementations, built on SqlTools.MySql: queries, DML with RETURNING, compound statements, CALL and scripts
* **SqlTools.Sqlite** - SQLite specific implementations: queries, DML with upsert and RETURNING, triggers, transaction statements and scripts
* **SqlTools.BigQuery** - BigQuery (GoogleSQL) specific implementations: queries, DML, blocks, CALL, transaction statements and scripts
* **SqlTools.Redshift** - Amazon Redshift specific implementations, built on SqlTools.PostgreSql: queries, DML, COPY, UNLOAD, PL/pgSQL blocks, CALL, transaction statements and scripts
* **SqlTools.SapAse** - SAP ASE (Sybase) specific implementations, built on SqlTools.SqlServer: queries, DML, BEGIN ... END blocks, EXEC, transaction statements and go-separated scripts
* **SqlTools.SqlAnywhere** - SAP SQL Anywhere specific implementations, built on SqlTools.SqlServer: queries, DML, CALL and EXEC, BEGIN ... END blocks, transaction statements and scripts, in Watcom SQL or Transact-SQL
* **SqlTools.LinqToSql** - LINQ to SQL query analysis and expression tree parsing

#### Integration & Visualization Packages
* **SqlTools.Markdown** - Mermaid diagram generation for all SQL dialects
* **SqlTools.EFCore** - Entity Framework Core integration for QueryBreakdown persistence
* **SqlTools.Rules** - Rule engine for SQL query validation and analysis

### NuGet Packages

Every library listed above is set up as a NuGet package with the same name. The core library's project is `src/SqlTools.SqlBreakdown`, and its package is `SqlTools`. `SqlTools.Query`, which builds SQL from a description of the rows, values and filters you want, is a package too.

### Package Features

**Package Metadata:**
- Symbol packages (snupkg) for debugging support
- Source Link enabled for debugging into package source
- XML documentation included
- MIT License
- README included in package

**Code Quality:**
- .NET 8.0 target framework
- Nullable reference types enabled
- .NET Analyzers and code style enforcement
- Full XML documentation on public APIs
- EditorConfig for consistent code style

### Creating NuGet Packages

Build and create packages:
```bash
dotnet pack SqlTools.QueryBreakdown.sln -c Release
```

Packages will be output to the `bin/Release` folders of each project.

Create a specific package:
```bash
dotnet pack src/SqlTools.SqlBreakdown/SqlTools.SqlBreakdown.csproj -c Release -o ./nupkg
```

### Publishing to NuGet

Validate package before publishing:
```bash
dotnet tool install -g dotnet-validate
dotnet validate package nupkg/SqlTools.1.0.0.nupkg
```

Publish to NuGet.org:
```bash
dotnet nuget push nupkg/SqlTools.1.0.0.nupkg --api-key YOUR_API_KEY --source https://api.nuget.org/v3/index.json
```

### Publishing Checklist

Before publishing to NuGet.org:
- [ ] Verify all public APIs have XML documentation
- [ ] Run full test suite and ensure 100% pass rate
- [ ] Update version number according to SemVer
- [ ] Update PackageReleaseNotes with changes
- [ ] Test package installation in a clean project
- [ ] Validate package contents using `dotnet validate`
- [ ] Push symbols to symbol server for debugging support

## Development

### Prerequisites
- .NET 8.0 SDK or later
- Visual Studio 2022 or VS Code with C# extension

### Code Quality Tools
- **Analyzers**: Enabled for all projects
- **Code Coverage**: Run tests with coverage using your preferred tool
- **SonarQube**: Static analysis issues are tracked

### API Guidelines
- All public APIs must have XML documentation
- Follow [.NET API Design Guidelines](https://learn.microsoft.com/en-us/dotnet/standard/design-guidelines/)
- Maintain backward compatibility within major versions (SemVer)
