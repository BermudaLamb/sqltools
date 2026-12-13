using System.Data;
using System.Data.Common;
using System.Diagnostics;

namespace SqlTools.Breakdowns.Snowflake;

/// <summary>
/// A trace listener that writes trace messages to a Snowflake database.
/// </summary>
/// <remarks>
/// The listener resolves its ADO.NET provider through <see cref="DbProviderFactories"/>, so the
/// provider (by default the Snowflake.Data connector's <c>Snowflake.Data.Client</c>) must be
/// registered with <see cref="DbProviderFactories.RegisterFactory(string, DbProviderFactory)"/>
/// before the first message is written.
/// </remarks>
public sealed class SnowflakeTraceListener : TraceListener
{
    private readonly string _serverName;
    private readonly string _traceDbConnectionString;
    private readonly string _providerName;

    /// <summary>
    /// Initializes a new instance of the <see cref="SnowflakeTraceListener"/> class.
    /// </summary>
    /// <param name="serverName">The server name for logging.</param>
    /// <param name="traceDbConnectionString">The connection string to the trace database.</param>
    /// <param name="providerName">The provider name (default: "Snowflake.Data.Client").</param>
    public SnowflakeTraceListener(string serverName, string traceDbConnectionString, string providerName = "Snowflake.Data.Client")
    {
        _serverName = serverName;
        _traceDbConnectionString = traceDbConnectionString;
        _providerName = providerName;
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
    /// Writes a trace message to the Snowflake database.
    /// </summary>
    /// <param name="message">The message to write.</param>
    private void WriteTrace(string? message)
    {
        try
        {
            var factory = DbProviderFactories.GetFactory(_providerName);
            using var connection = factory.CreateConnection();

            if (connection == null)
            {
                return;
            }

            connection.ConnectionString = _traceDbConnectionString;
            connection.Open();

            using var command = connection.CreateCommand();
            command.CommandType = CommandType.Text;
            command.CommandText = "INSERT INTO Trace (SERVER, MESSAGE) VALUES(:SERVER, :MESSAGE)";

            var serverParam = command.CreateParameter();
            serverParam.ParameterName = "SERVER";
            serverParam.Value = _serverName;
            command.Parameters.Add(serverParam);

            var messageParam = command.CreateParameter();
            messageParam.ParameterName = "MESSAGE";
            messageParam.Value = message ?? (object)DBNull.Value;
            command.Parameters.Add(messageParam);

            command.ExecuteNonQuery();
        }
        catch (DbException)
        {
            // Open and ExecuteNonQuery raise a DbException (SnowflakeDbException for the Snowflake
            // connector) when the account is unreachable, the login fails, the Trace table is
            // missing or the insert is rejected. Tracing must not break the code being traced, so
            // the message is dropped.
            BreakIfDebugging();
        }
        catch (InvalidOperationException)
        {
            // Open and ExecuteNonQuery raise InvalidOperationException when the connection is in
            // a state that does not allow the call; dropped for the same reason.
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
