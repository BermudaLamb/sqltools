using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;

namespace SqlTools.Breakdowns.SqlServer;

/// <summary>
/// A trace listener that writes trace messages to a SQL Server database.
/// </summary>
public class TraceListener : System.Diagnostics.TraceListener
{
    private readonly string _serverName;
    private readonly string _traceDbConnectionString;

    /// <summary>
    /// Initializes a new instance of the <see cref="TraceListener"/> class.
    /// </summary>
    /// <param name="serverName">The server name for logging.</param>
    /// <param name="traceDbConnectionString">The connection string to the trace database.</param>
    public TraceListener(string serverName, string traceDbConnectionString)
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
            if (Debugger.IsAttached)
            {
                Debugger.Break();
            }
        }
        catch (Exception)
        {
            if (Debugger.IsAttached)
            {
                Debugger.Break();
            }
        }
    }
}
