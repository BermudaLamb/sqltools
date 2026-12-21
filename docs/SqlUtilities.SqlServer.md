# SqlTools.SqlServer

Microsoft SQL Server T-SQL specific implementations for the SqlTools library.

## Features

- **QueryBreakdown**: Parse and generate T-SQL SELECT queries
- **DeleteBreakdown**: Parse and generate DELETE statements
- **InsertBreakdown**: Parse and generate INSERT statements
- **UpdateBreakdown**: Parse and generate UPDATE statements
- **ProcedureBreakdown**: Parse and generate stored procedure EXEC calls
- **Statement Parsing**: Token-based T-SQL parsing
- **Command Visitor**: T-SQL specific SQL generation

## Installation

```bash
dotnet add package SqlTools.QueryBreakdown.SqlServer
```

## Usage

```csharp
using SqlTools.Breakdowns.SqlServer;

// Parse a T-SQL query
var query = QueryBreakdown.Parse(@"
    SELECT CustomerID, CustomerName
    FROM Customers
    WHERE Region = @region
");

// Parameters are automatically extracted during parsing
Assert.That(query.Parameters, Does.ContainKey("@region"));

// Modify and regenerate - parameters are automatically extracted
query.AddWhereClause("IsActive = 1", "and");
query.AddWhereClause("CreatedDate > @startDate", "and");

// The @startDate parameter is now in the Parameters dictionary
query.SetParameterValue("@startDate", "2024-01-01");
query.SetParameterValue("@region", "West");

string sql = query.GetSql();
```

### Automatic Parameter Extraction

The `AddWhereClause` method automatically extracts `@parameter` references and adds them to the `Parameters` dictionary:

- Parameters are created with `null` values initially
- Use `SetParameterValue` to assign actual values
- Existing parameter values are preserved when adding additional WHERE clauses
- Type mismatches throw `InvalidOperationException` for safety

## Dependencies

- SqlTools (core library)
- Microsoft.Data.SqlClient (connections encrypt by default; see below)

### SqlTraceListener and connection encryption

`SqlTraceListener` writes trace messages to a `Trace` table through Microsoft.Data.SqlClient, which defaults to `Encrypt=True` (System.Data.SqlClient defaulted to `False`). A server without a certificate the client trusts will refuse the connection, and the listener drops the message. Fix the certificate, or set `TrustServerCertificate=True` or `Encrypt=False` in the trace connection string if that suits your security policy. The same applies to connection strings from `SqlUtils.GetSqlConnectionString`, which sets no encryption keyword.

## License

MIT License - see LICENSE for details
