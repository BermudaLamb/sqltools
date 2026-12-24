using SqlTools.Breakdowns.SqlAnywhere;
using SqlTools.DialectTests;
using SqlTools.SqlBreakdown.Classes;
using SaCollection = SqlTools.Breakdowns.SqlAnywhere.QueryBreakdownCollection;
using SaQuery = SqlTools.Breakdowns.SqlAnywhere.QueryBreakdown;

namespace SqlTools.SqlAnywhere.Tests.SqlAnywhere;

/// <summary>What's particular to SQL Anywhere's Watcom SQL in the tests every dialect shares (#248, #184).</summary>
public class WatcomDialect : Dialect
{
    public override Breakdowns.SqlServer.QueryBreakdown Create() => new SaQuery();

    public override Breakdowns.SqlServer.QueryBreakdown Parse(string sql) => SaQuery.Parse(sql);

    public override SqlBreakdownCollection CreateCollection() => new SaCollection();

    public override SqlBreakdownCollection ParseScript(string script)
    {
        var collection = new SaCollection();
        collection.ParseScript(script);
        return collection;
    }

    public override string Column => "[t].[id]";

    public override string Parameter => ":since";

    public override string TenRowsAfterTwenty => "TOP 10 START AT 21";

    public override IEnumerable<string> Strings =>
    [
        @"'it''s  x'",
        @"[a  b]",
        @"""my  column""",
    ];

    public override IEnumerable<string> LongStrings =>
    [
        "'it''s\n   -- y'",
    ];
}

/// <summary>What's particular to SQL Anywhere's Transact-SQL in the tests every dialect shares (#248, #184).</summary>
public class TransactSqlDialect : WatcomDialect
{
    public override Breakdowns.SqlServer.QueryBreakdown Create() => new SaQuery { Syntax = SqlAnywhereSyntax.TransactSql };

    public override Breakdowns.SqlServer.QueryBreakdown Parse(string sql) => SaQuery.Parse(sql, SqlAnywhereSyntax.TransactSql);

    public override SqlBreakdownCollection CreateCollection() => new SaCollection(SqlAnywhereSyntax.TransactSql);

    public override SqlBreakdownCollection ParseScript(string script)
    {
        var collection = new SaCollection(SqlAnywhereSyntax.TransactSql);
        collection.ParseScript(script);
        return collection;
    }

    public override string StatementSeparator => "go";

    public override string Parameter => "@since";
}
