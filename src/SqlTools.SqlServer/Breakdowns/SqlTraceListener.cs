using System.Data;
using System.Diagnostics;
using Microsoft.Data.SqlClient;

namespace SqlTools.Breakdowns.SqlServer;

/// <summary>
/// A trace listener that writes trace messages to a SQL Server database.
/// </summary>
public sealed class SqlTraceListener : TraceListener
{
    private readonly string _serverName;
    private readonly string _traceDbConnectionString;

    /// <summary>
    /// Initializes a new instance of the <see cref="SqlTraceListener"/> class.
    /// </summary>
    /// <param name="serverName">The server name for logging.</param>
    /// <param name="traceDbConnectionString">The connection string to the trace database.</param>
    public SqlTraceListener(string serverName, string traceDbConnectionString)
    {
        _serverName = serverName;
        _traceDbConnectionString = traceDbConnectionString;
    }

    /// <summary>
    /// Writes a message to the trace database.
    /// </summary>
    /// <param name="message">The message to write.</param>
    public override void Write(string? message)
    {
        WriteTrace(message);
    }

    /// <summary>
    /// Writes a message followed by a line terminator to the trace database.
    /// </summary>
    /// <param name="message">The message to write.</param>
    public override void WriteLine(string? message)
    {
        WriteTrace(message);
    }

    /// <summary>
    /// Writes a trace message to the database.
    /// </summary>
    /// <param name="message">The message to write.</param>
    private void WriteTrace(string? message)
    {
        using var sqlConnection = new SqlConnection();

        try
        {
            sqlConnection.ConnectionString = _traceDbConnectionString;
            sqlConnection.Open();

            using var command = sqlConnection.CreateCommand();
            command.CommandType = CommandType.Text;
            command.CommandText = "INSERT INTO Trace ([SERVER], [MESSAGE]) VALUES(@SERVER, @MESSAGE)";
            command.Parameters.Add(new SqlParameter("@SERVER", _serverName));
            command.Parameters.Add(new SqlParameter("@MESSAGE", message));
            command.ExecuteNonQuery();
        }
        catch (SqlException)
        {
            // Open and ExecuteNonQuery raise SqlException when the trace server is unreachable,
            // the login fails, the Trace table is missing or the insert is rejected. Tracing must
            // not break the code being traced, so the message is dropped.
            BreakIfDebugging();
        }
        catch (InvalidOperationException)
        {
            // Open raises InvalidOperationException when the connection string names no server
            // or the connection pool times out; dropped for the same reason.
            BreakIfDebugging();
        }
    }

    private static void BreakIfDebugging()
    {
        if (Debugger.IsAttached)
        {
            Debugger.Break();
        }
    }
}
