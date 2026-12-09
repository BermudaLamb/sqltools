namespace SqlTools.Query;

public class SqlResponse
{
    public string SqlQuery { get; }
    public IEnumerable<KeyValuePair<string, object>> Parameters { get; }

    public SqlResponse(string sqlQuery, IEnumerable<KeyValuePair<string, object>> parameters)
    {
        SqlQuery = sqlQuery;
        Parameters = parameters;
    }
}
