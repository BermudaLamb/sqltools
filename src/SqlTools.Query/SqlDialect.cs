namespace SqlTools.Query;

/// <summary>The databases <see cref="QueryConfig.ToSql(SqlDialect, SqlOptions?)"/> writes SQL for.</summary>
public enum SqlDialect
{
    SqlServer,
    PostgreSql,
    Snowflake,
    Oracle,
    MySql,
    MariaDb,
    Sqlite,
    BigQuery,
    Redshift,
    SapAse,
    SqlAnywhere,
}
