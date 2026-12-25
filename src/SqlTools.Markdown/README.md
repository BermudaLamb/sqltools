# SqlTools.Markdown

Markdown documentation generation for SQL queries and expressions from SqlTools.

## Overview

This library provides tools to generate markdown documentation and Mermaid diagrams from SQL query breakdowns and expression trees. It's designed to help document SQL queries and their structure in a human-readable format.

## Features

### SqlServer Folder - Mermaid Diagram Generation

#### QueryBreakdownGenerator
Generates Mermaid flowchart diagrams from SQL `QueryBreakdown` objects, visualizing:
- WITH clauses (Common Table Expressions)
- SELECT, FROM, WHERE clauses
- GROUP BY, HAVING, ORDER BY clauses
- Setup and Finish clauses

**Example Usage:**
```csharp
using SqlTools.Breakdowns.SqlServer;
using SqlTools.Markdown.SqlServer;

var query = QueryBreakdown.Parse(@"
    SELECT u.ID, u.Name, COUNT(o.OrderID) as OrderCount
    FROM Users u
    JOIN Orders o ON u.ID = o.UserID
    WHERE u.Active = 1
    GROUP BY u.ID, u.Name
    HAVING COUNT(o.OrderID) > 5
    ORDER BY OrderCount DESC
");

var generator = new QueryBreakdownGenerator();
string markdown = generator.GenerateMermaidDiagram(query, "User Orders Query");

// Output the markdown to a file or display
Console.WriteLine(markdown);
```

#### SqlStatementGenerator
Generates Mermaid sequence diagrams showing SQL statement execution flow and entity-relationship diagrams.

**Example Usage:**
```csharp
var seqGenerator = new SqlStatementGenerator();
string sequenceDiagram = seqGenerator.GenerateSequenceDiagram(sqlBreakdown, "Query Execution Flow");

// Generate ER diagram for tables
var tables = new[] { "Users", "Orders", "OrderDetails" };
string erDiagram = seqGenerator.GenerateEntityRelationshipDiagram(tables, "Database Schema");
```

### Snowflake Folder - Snowflake SQL Support

The library fully supports Snowflake SQL syntax, including Snowflake-specific features like:
- `:parameter` syntax (in addition to `@parameter`)
- Double-quoted identifiers `"identifier"`
- QUALIFY clauses for window functions
- Type casting with `::` operator
- JSON path notation with `:` accessor

#### QueryBreakdownGenerator (Snowflake)
Generates Mermaid flowchart diagrams from Snowflake `QueryBreakdown` objects.

**Example Usage:**
```csharp
using SqlTools.Breakdowns.Snowflake;
using SqlTools.Markdown.Snowflake;

// Parse Snowflake SQL with :parameter syntax
var query = QueryBreakdown.Parse(@"
    WITH ACTIVE_USERS AS (
        SELECT USER_ID, USER_NAME, EMAIL
        FROM USERS
        WHERE STATUS = :status AND REGION = :region
    )
    SELECT
        AU.USER_ID,
        AU.USER_NAME,
        COUNT(O.ORDER_ID) AS ORDER_COUNT,
        SUM(O.AMOUNT):: DECIMAL(10,2) AS TOTAL_AMOUNT
    FROM ACTIVE_USERS AU
    LEFT JOIN ORDERS O ON AU.USER_ID = O.USER_ID
    WHERE O.ORDER_DATE >= :startDate
    GROUP BY AU.USER_ID, AU.USER_NAME
    HAVING COUNT(O.ORDER_ID) > 0
    ORDER BY TOTAL_AMOUNT DESC
", isMicrosoftSql: false);

var generator = new QueryBreakdownGenerator();
string markdown = generator.GenerateMermaidDiagram(query, "Snowflake User Orders Analysis");

Console.WriteLine(markdown);
```

#### SqlStatementGenerator (Snowflake)
Generates sequence and ER diagrams for Snowflake SQL statements.

**Example Usage:**
```csharp
var seqGenerator = new SqlStatementGenerator();

// Generate sequence diagram for Snowflake query flow
string sequenceDiagram = seqGenerator.GenerateSequenceDiagram(snowflakeQuery, "Snowflake Query Flow");

// Generate ER diagram for Snowflake tables (typically uppercase)
var tables = new[] { "CUSTOMERS", "ORDERS", "ORDER_ITEMS", "PRODUCTS" };
string erDiagram = seqGenerator.GenerateEntityRelationshipDiagram(tables, "Snowflake Schema");
```

### Oracle Folder - Oracle SQL Support

`SqlTools.Markdown.Oracle` has the same generators for Oracle 12c and later: `QueryBreakdownGenerator`, `SqlStatementGenerator` and `QueryBreakdownCollectionGenerator`. Bind parameters are shown as `:name` or `:1`.

**Example Usage:**
```csharp
using SqlTools.Breakdowns.Oracle;
using SqlTools.Markdown.Oracle;

var query = QueryBreakdown.Parse("SELECT name FROM employees WHERE dept_id = :dept FETCH FIRST 10 ROWS ONLY");
string diagram = QueryBreakdownGenerator.GenerateMermaidDiagram(query, "Employees");

var script = new QueryBreakdownCollection();
script.ParseScript("SELECT name FROM employees WHERE dept_id = :dept; SELECT SYSDATE FROM dual;");
string report = QueryBreakdownCollectionGenerator.GenerateCollectionReport(script, "Employee queries");
```

### MySql Folder - MySQL Support

`SqlTools.Markdown.MySql` has the same generators for MySQL 8.0 and later: `QueryBreakdownGenerator`, `SqlStatementGenerator` and `QueryBreakdownCollectionGenerator`. Parameters are shown as `@name`, or as `?`, which is one row in a report however often it's used.

**Example Usage:**
```csharp
using SqlTools.Breakdowns.MySql;
using SqlTools.Markdown.MySql;

var query = QueryBreakdown.Parse("SELECT name FROM employees WHERE dept_id = ? LIMIT 10");
string diagram = QueryBreakdownGenerator.GenerateMermaidDiagram(query, "Employees");

var script = new QueryBreakdownCollection();
script.ParseScript("SELECT name FROM employees WHERE dept_id = @dept; SELECT NOW();");
string report = QueryBreakdownCollectionGenerator.GenerateCollectionReport(script, "Employee queries");
```

### MariaDb Folder - MariaDB Support

`SqlTools.Markdown.MariaDb` has the same generators for MariaDB 10.6 and later. Its flowchart also shows UNION, INTERSECT and EXCEPT, `ROWS EXAMINED` and the lock, which are clauses of their own in a MariaDB breakdown.

### Sqlite Folder - SQLite Support

`SqlTools.Markdown.Sqlite` has the same generators for SQLite: `QueryBreakdownGenerator`, `SqlStatementGenerator` and `QueryBreakdownCollectionGenerator`. Parameters are shown as written: `?1`, `:name`, `@name` or `$name`. A bare `?` has no name, so it's shown by its number.

**Example Usage:**
```csharp
using SqlTools.Breakdowns.Sqlite;
using SqlTools.Markdown.Sqlite;

var query = QueryBreakdown.Parse("SELECT name FROM employees WHERE dept_id = :dept LIMIT 10");
string diagram = QueryBreakdownGenerator.GenerateMermaidDiagram(query, "Employees");

var script = new QueryBreakdownCollection();
script.ParseScript("SELECT name FROM employees WHERE dept_id = :dept; SELECT datetime('now');");
string report = QueryBreakdownCollectionGenerator.GenerateCollectionReport(script, "Employee queries");
```

### BigQuery Folder - BigQuery Support

`SqlTools.Markdown.BigQuery` has the same generators for BigQuery's GoogleSQL. Its flowchart also shows QUALIFY, WINDOW and the queries a UNION, INTERSECT or EXCEPT adds, which are clauses of their own in a BigQuery breakdown, and its report has a BigQuery Features section that counts them. Parameters are `@name` or `?`. Blocks, transactions and the other statements of a script aren't queries, so the report leaves them out.

**Example Usage:**
```csharp
using SqlTools.Breakdowns.BigQuery;
using SqlTools.Markdown.BigQuery;

var query = QueryBreakdown.Parse("SELECT name FROM `my-project.hr.employees` WHERE dept_id = @dept LIMIT 10");
string diagram = QueryBreakdownGenerator.GenerateMermaidDiagram(query, "Employees");

var script = new QueryBreakdownCollection();
script.ParseScript("SELECT name FROM hr.employees WHERE dept_id = @dept; BEGIN TRANSACTION; DELETE hr.log WHERE TRUE; COMMIT;");
string report = QueryBreakdownCollectionGenerator.GenerateCollectionReport(script, "Employee queries");
```

### Redshift Folder - Amazon Redshift Support

`SqlTools.Markdown.Redshift` has the same generators for Amazon Redshift. Its flowchart is PostgreSQL's: a `SELECT TOP n`'s count is the FETCH node, as LIMIT's is, and the queries a UNION, INTERSECT or EXCEPT adds come before ORDER BY. Its report has a Redshift Features section that counts the queries using TOP, LISTAGG … WITHIN GROUP, APPROXIMATE COUNT, a recursive CTE and set operations. Parameters are `$1`, `$2`, ... as in PostgreSQL. COPY, UNLOAD, blocks, transactions and the other statements of a script aren't queries, so the report leaves them out.

**Example Usage:**
```csharp
using SqlTools.Breakdowns.Redshift;
using SqlTools.Markdown.Redshift;

var query = QueryBreakdown.Parse("SELECT TOP 10 name FROM hr.employees WHERE dept_id = $1 ORDER BY name");
string diagram = QueryBreakdownGenerator.GenerateMermaidDiagram(query, "Employees");

var script = new QueryBreakdownCollection();
script.ParseScript("SELECT name FROM hr.employees WHERE dept_id = $1; COPY hr.log FROM 's3://bucket/log/' IAM_ROLE default;");
string report = QueryBreakdownCollectionGenerator.GenerateCollectionReport(script, "Employee queries");
```

### SapAse Folder - SAP ASE Support

`SqlTools.Markdown.SapAse` has the same generators for SAP ASE (formerly Sybase ASE). Its flowchart is SQL Server's: a `SELECT TOP n`'s count is the FETCH node, as `ROWS LIMIT n`'s is, the queries a UNION adds come before ORDER BY, and ASE's own clauses come after the paging, COMPUTE and then the options (`FOR UPDATE`, `FOR READ ONLY`, `AT ISOLATION`, `FOR BROWSE` and `PLAN`). Its report has a SAP ASE Features section that counts the queries using TOP, ROWS LIMIT, COMPUTE, the old outer joins (`*=` and `=*`), query options and set operations. Parameters are `@name`, as in SQL Server. INSERT, UPDATE, DELETE, EXEC, blocks, transactions and the other statements of a script aren't queries, so the report leaves them out.

**Example Usage:**
```csharp
using SqlTools.Breakdowns.SapAse;
using SqlTools.Markdown.SapAse;

var query = QueryBreakdown.Parse("SELECT region, total FROM sales ORDER BY region COMPUTE SUM(total) BY region");
string diagram = QueryBreakdownGenerator.GenerateMermaidDiagram(query, "Sales");

var script = new QueryBreakdownCollection();
script.ParseScript("SELECT TOP 10 name FROM customers WHERE region = @region\ngo\nEXEC close_month 2026\ngo");
string report = QueryBreakdownCollectionGenerator.GenerateCollectionReport(script, "Customer queries");
```

### SqlAnywhere Folder - SAP SQL Anywhere Support

`SqlTools.Markdown.SqlAnywhere` has the same generators for SAP SQL Anywhere, in Watcom SQL or Transact-SQL. Its flowchart is SQL Server's: the count of `TOP n`, `FIRST` or `LIMIT n` is the FETCH node and the offset of `START AT m` or `OFFSET m` the OFFSET node, the queries a UNION, INTERSECT or EXCEPT adds come before ORDER BY, and the options (`FOR UPDATE`, `FOR READ ONLY`, `FOR XML`, `FOR JSON` and `OPTION (...)`) come after the paging. Its report has a SQL Anywhere Features section that counts the queries using TOP, START AT, FIRST, LIMIT, KEY JOIN, NATURAL JOIN, query options and set operations. Parameters are shown as written: `:name` or `?` in Watcom SQL, `@name` in Transact-SQL. INSERT, UPDATE, DELETE, CALL, EXEC, blocks, transactions and the other statements of a script aren't queries, so the report leaves them out.

**Example Usage:**
```csharp
using SqlTools.Breakdowns.SqlAnywhere;
using SqlTools.Markdown.SqlAnywhere;

var query = QueryBreakdown.Parse("SELECT TOP 10 START AT 21 name FROM customers KEY JOIN orders WHERE region = :region ORDER BY name");
string diagram = QueryBreakdownGenerator.GenerateMermaidDiagram(query, "Customers");

var script = new QueryBreakdownCollection(SqlAnywhereSyntax.TransactSql);
script.ParseScript("SELECT TOP 5 name FROM customers WHERE region = @region\ngo\nEXEC close_month 2026\ngo");
string report = QueryBreakdownCollectionGenerator.GenerateCollectionReport(script, "Customer queries");
```

### Expressions Folder - Expression Documentation

#### ExpressionGenerator
Generates comprehensive markdown documentation for SQL expression trees with:
- Hierarchical structure visualization
- Type information
- Mermaid tree diagrams
- Mathematical notation using LaTeX (GitHub compatible)

**Example Usage:**
```csharp
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.Markdown.Expressions;

// Build an expression
Expression quantity = new ColumnExpression<TableSource>(tableSource, "Quantity");
Expression unitPrice = new ColumnExpression<TableSource>(tableSource, "UnitPrice");
Expression discount = new ColumnExpression<TableSource>(tableSource, "Discount");

var totalExpression = (quantity * unitPrice) * (1 - discount);

var generator = new ExpressionGenerator();
string markdown = generator.GenerateMarkdown(totalExpression, "Order Line Total Calculation");

// Output includes:
// - Expression structure tree
// - Type information
// - Mermaid diagram visualization
// - Mathematical expression in LaTeX format
Console.WriteLine(markdown);

// Or generate just the mathematical expression
string mathExpr = generator.GenerateMathematicalExpression(totalExpression);
// Produces: $$(Quantity \times UnitPrice) \times (1 - Discount)$$

// For inline math notation
string inlineMath = generator.GenerateMathematicalExpression(totalExpression, inline: true);
// Produces: $(Quantity \times UnitPrice) \times (1 - Discount)$

// For raw LaTeX expressions (e.g., mathematical formulas)
var cauchySchwarz = @"\left( \sum_{k=1}^n a_k b_k \right)^2 \leq \left( \sum_{k=1}^n a_k^2 \right) \left( \sum_{k=1}^n b_k^2 \right)";
string dollarFormat = generator.GenerateRawMathematicalExpression(cauchySchwarz);
// Produces: $$
//           \left( \sum_{k=1}^n a_k b_k \right)^2 \leq ...
//           $$

string mathCodeFence = generator.GenerateRawMathematicalExpression(cauchySchwarz, format: "math");
// Produces: ```math
//           \left( \sum_{k=1}^n a_k b_k \right)^2 \leq ...
//           ```
```

**Mathematical Notation Features:**
- Arithmetic operators: `+`, `-`, `×` (`\times`), `÷` (`\div`), `mod` (`\bmod`)
- Comparison operators: `=`, `≠` (`\neq`), `<`, `>`, `≤` (`\leq`), `≥` (`\geq`)
- Logical operators: `∧` (`\land`), `∨` (`\lor`), `¬` (`\neg`)
- Functions: `SUM` (`\sum`), `MIN` (`\min`), `MAX` (`\max`), `|x|` (ABS), `√` (`\sqrt`), powers, etc.
- Set operations: `∈` for BETWEEN and IN expressions
- Case expressions using piecewise notation (`\begin{cases}`)


#### SimpleExpressionGenerator
Generates simplified, readable markdown documentation for expressions with:
- SQL representation
- Type information
- Human-readable descriptions
- Comparison tables for multiple expressions
- Bulleted lists

**Example Usage:**
```csharp
var simpleGenerator = new SimpleExpressionGenerator();

// Generate simple markdown for a single expression
string simpleMarkdown = simpleGenerator.GenerateMarkdown(expression, "Price Filter");

// Generate comparison table for multiple expressions
var expressions = new Dictionary<string, Expression>
{
    ["Basic Filter"] = status == "Active",
    ["Date Filter"] = orderDate > new DateTime(2024, 1, 1),
    ["Complex Filter"] = (quantity > 10) & (price < 100)
};

string comparisonTable = simpleGenerator.GenerateComparisonTable(expressions, "Filter Expressions");

// Generate bullet list
var expressionList = new List<Expression> { expr1, expr2, expr3 };
string bulletList = simpleGenerator.GenerateBulletList(expressionList, "Common Filters");
```

## Installation

Add a reference to this project in your .csproj file:

```xml
<ItemGroup>
  <ProjectReference Include="..\SqlTools.Markdown\SqlTools.Markdown.csproj" />
</ItemGroup>
```

## Dependencies

- SqlTools - Core SQL utilities library
- SqlTools.SqlServer - SQL Server specific implementations
- SqlTools.Snowflake - Snowflake specific implementations
- SqlTools.Oracle - Oracle specific implementations
- SqlTools.MySql - MySQL specific implementations
- SqlTools.MariaDb - MariaDB specific implementations
- SqlTools.Sqlite - SQLite specific implementations
- SqlTools.BigQuery - BigQuery (GoogleSQL) specific implementations
- SqlTools.Redshift - Amazon Redshift specific implementations
- SqlTools.SapAse - SAP ASE (Sybase) specific implementations
- SqlTools.SqlAnywhere - SAP SQL Anywhere specific implementations
- .NET 9.0 or later

## Use Cases

1. **Documentation Generation**: Automatically generate documentation for complex SQL queries
2. **Code Review**: Visualize query structure for easier code reviews
3. **Learning Tool**: Help developers understand complex SQL queries through visual diagrams
4. **Query Analysis**: Analyze query patterns and structures
5. **API Documentation**: Document SQL expressions used in query builders

## Output Examples

### Mermaid Flowchart
The `QueryBreakdownGenerator` produces flowcharts like:

```mermaid
flowchart TD
    Start([Query Start]) --> Node1
    Node1["SELECT<br/>u.ID, u.Name, COUNT(o.OrderID)"]
    Node1 --> Node2
    Node2["FROM<br/>Users u JOIN Orders o"]
    Node2 --> Node3
    Node3{"WHERE<br/>u.Active = 1"}
    Node3 --> Node4
    Node4["GROUP BY<br/>u.ID, u.Name"]
    Node4 --> Node5
    Node5{"HAVING<br/>COUNT(o.OrderID) > 5"}
    Node5 --> Node6
    Node6["ORDER BY<br/>OrderCount DESC"]
    Node6 --> End([Query End])
```

### Expression Documentation

#### Comprehensive Expression Markdown (ExpressionGenerator)

The `ExpressionGenerator` produces detailed documentation including structure, type info, diagrams, and mathematical notation:

```markdown
# Order Line Total Calculation

## Expression Structure
- **Type**: ArithmeticExpression
- **Operator**: Multiply (*)
- **Left Expression**: ArithmeticExpression (Quantity * UnitPrice)
- **Right Expression**: ArithmeticExpression (1 - Discount)

## Mermaid Diagram
```mermaid
graph TD
    Root["* (Multiply)"]
    Root --> Left["* (Multiply)"]
    Root --> Right["- (Subtract)"]
    Left --> LeftLeft["Quantity (Column)"]
    Left --> LeftRight["UnitPrice (Column)"]
    Right --> RightLeft["1 (Constant)"]
    Right --> RightRight["Discount (Column)"]
```

## Mathematical Expression
$$(Quantity \times UnitPrice) \times (1 - Discount)$$
```

#### Simple Expression Markdown (SimpleExpressionGenerator)

The `SimpleExpressionGenerator` produces concise, readable output:

**Single Expression:**
```markdown
# Price Filter

**Expression Type**: ComparisonExpression

**SQL Representation**:
```sql
UnitPrice < 100
```

**Description**: Filters records where UnitPrice is less than 100
```

**Comparison Table:**
```markdown
# Filter Expressions Comparison

| Name | Expression Type | SQL Representation |
|------|----------------|-------------------|
| Basic Filter | ComparisonExpression | `Status = 'Active'` |
| Date Filter | ComparisonExpression | `OrderDate > '2024-01-01'` |
| Complex Filter | LogicalExpression | `(Quantity > 10) AND (Price < 100)` |
```

**Bullet List:**
```markdown
# Common Filters

- **Status = 'Active'** (ComparisonExpression)
- **OrderDate > '2024-01-01'** (ComparisonExpression)
- **(Quantity > 10) AND (Price < 100)** (LogicalExpression)
```

## Contributing

Contributions are welcome! Please ensure all code follows the existing patterns and includes appropriate documentation.

## License

MIT License - Copyright © Lambda Associates 2024-2026
