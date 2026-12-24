using System.Globalization;
using System.Text;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Utilities;
using BigQueryBreakdown = SqlTools.Breakdowns.BigQuery.QueryBreakdown;
using BigQueryText = SqlTools.Statements.BigQuery.BigQueryText;
using MariaDbBreakdown = SqlTools.Breakdowns.MariaDb.QueryBreakdown;
using MySqlBreakdown = SqlTools.Breakdowns.MySql.QueryBreakdown;
using RedshiftBreakdown = SqlTools.Breakdowns.Redshift.QueryBreakdown;
using SapAseBreakdown = SqlTools.Breakdowns.SapAse.QueryBreakdown;
using SqlAnywhereBreakdown = SqlTools.Breakdowns.SqlAnywhere.QueryBreakdown;
using RedshiftText = SqlTools.Statements.Redshift.RedshiftText;
using SnowflakeBreakdown = SqlTools.Breakdowns.Snowflake.QueryBreakdown;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>Which way LINQ is written (#68).</summary>
public enum LinqSyntax
{
    /// <summary><c>from c in db.Customers where … select c</c>.</summary>
    Query,

    /// <summary><c>db.Customers.Where(c => …).Select(c => …)</c>.</summary>
    Method,
}

/// <summary>How LINQ writes a join (#122).</summary>
public enum LinqJoins
{
    /// <summary><c>join o in db.Orders on c.CustomerId equals o.CustomerId</c>: every join by its keys.</summary>
    Join,

    /// <summary>
    /// <c>from o in c.Orders</c>: a join from a table's key to another's foreign key walks the
    /// collection the entities (<see cref="QueryCSharp.ToEntityCode"/>) declare. Only a join on the
    /// key EF's convention names, as CustomerId for Customers, so the LINQ reads back as the same
    /// join; any other join is written by its keys.
    /// </summary>
    Navigation,
}

/// <summary>A query written as LINQ to SQL in C# (#68).</summary>
/// <param name="Code">The C#.</param>
/// <param name="Syntax">Query or method syntax.</param>
/// <param name="NotInLinq">
/// The parts of the SQL that LINQ can't express, each with why. The code leaves them out, with a
/// <c>// Not in LINQ:</c> comment for each. Empty when the LINQ is the whole query.
/// </param>
public sealed record LinqCode(string Code, LinqSyntax Syntax, IReadOnlyList<string> NotInLinq)
{
    /// <summary>True when the LINQ is the whole query, with nothing left out.</summary>
    public bool IsComplete => NotInLinq.Count == 0;
}

/// <summary>
/// Writes any query's breakdown as C# (#68): as LINQ to SQL, in query or method syntax, or as code
/// that builds the <c>QueryBreakdown</c> clause by clause.
/// </summary>
/// <remarks>
/// Tables and columns keep their SQL names: <c>dbo.Customers c</c> becomes <c>db.Customers</c> with
/// range variable <c>c</c>, where <c>db</c> stands for the DbContext or DataContext. A parameter such
/// as <c>@since</c> becomes the variable <c>since</c>, declared above the query, with its value when
/// the breakdown has one. A CTE becomes a variable of its own that the query reads from.
/// </remarks>
public static class QueryCSharp
{
    /// <summary>
    /// Writes the query as LINQ to SQL. SQL that LINQ can't express, such as a recursive CTE, a
    /// RIGHT JOIN or a window function, is left out with a <c>// Not in LINQ:</c> comment, and
    /// listed in <see cref="LinqCode.NotInLinq"/>.
    /// </summary>
    /// <param name="query">The breakdown. Every dialect's derives from the SQL Server one.</param>
    /// <param name="syntax">Query or method syntax.</param>
    /// <returns>The C#, and what it leaves out.</returns>
    public static LinqCode ToLinq(this SqlServerQueryBreakdown query, LinqSyntax syntax = LinqSyntax.Query) =>
        ToLinq(query, syntax, LinqJoins.Join);

    /// <summary>
    /// Writes the query as LINQ to SQL, with its joins written as <paramref name="joins"/> says (#122):
    /// by their keys, or through the entities' navigations, as <c>from o in c.Orders</c>.
    /// </summary>
    /// <param name="query">The breakdown. Every dialect's derives from the SQL Server one.</param>
    /// <param name="syntax">Query or method syntax.</param>
    /// <param name="joins">Joins by their keys, or through navigations.</param>
    /// <returns>The C#, and what it leaves out.</returns>
    public static LinqCode ToLinq(this SqlServerQueryBreakdown query, LinqSyntax syntax, LinqJoins joins)
    {
        ArgumentNullException.ThrowIfNull(query);
        return LinqWriter.Write(StandardQuery.Of(query), syntax, joins, StandardQuery.NotInLinq(query));
    }

    /// <summary>
    /// Writes the tables the query uses as EF Core entities (#79): a partial class per table, named in
    /// the singular, with the columns the query uses and the navigations its joins suggest. Types are
    /// guessed from how the query uses each column, and each says why in a comment.
    /// <see cref="ToDbContextCode"/> writes the context that goes with them.
    /// </summary>
    /// <param name="query">The breakdown.</param>
    /// <returns>The C#.</returns>
    public static string ToEntityCode(this SqlServerQueryBreakdown query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return EntityWriter.Write(StandardQuery.Of(query)).Entities;
    }

    /// <summary>
    /// Writes the context for <see cref="ToEntityCode"/>'s entities (#116): a partial
    /// <c>AppDbContext</c> with a <c>DbSet</c> for each table, named as <c>db.</c> uses it in
    /// <see cref="ToLinq(SqlServerQueryBreakdown, LinqSyntax)"/>'s code, and an <c>OnModelCreating</c> mapping the relationships the
    /// joins suggest.
    /// </summary>
    /// <param name="query">The breakdown.</param>
    /// <returns>The C#.</returns>
    public static string ToDbContextCode(this SqlServerQueryBreakdown query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return EntityWriter.Write(StandardQuery.Of(query)).DbContext;
    }

    /// <summary>
    /// Writes C# that builds the breakdown: <c>new QueryBreakdown(…)</c> with its SELECT, FROM and
    /// WHERE, then lines setting its other clauses, adding its CTEs and its parameters' values.
    /// </summary>
    /// <param name="query">The breakdown.</param>
    /// <returns>The C#.</returns>
    public static string ToQueryBreakdownCode(this SqlServerQueryBreakdown query)
    {
        ArgumentNullException.ThrowIfNull(query);
        const string indent = "    ";
        var rules = TextRules(query);
        // #75, #170, #178, #179, #180, #181, #182, #183, #184: the dialect's own namespace; every other dialect's QueryBreakdown derives from SQL Server's.
        var orderBy = OrderByText.Columns(query.OrderByClause.Clause ?? string.Empty, rules);
        var usings = $"using {query.GetType().Namespace};\n";
        if (orderBy?.Exists(c => c.Direction == SortDirection.Descending) == true)
        {
            usings += $"using {typeof(SortDirection).Namespace};\n";
        }

        var text = new StringBuilder($"{usings}\n// The query as a QueryBreakdown, clause by clause.\n");
        var arguments = new List<string>();
        void Argument(string name, string? clause)
        {
            if (!string.IsNullOrWhiteSpace(clause)) arguments.Add($"{indent}{name}: {CsText.Clause(clause, indent, rules)}");
        }

        Argument("selectClause", query.SelectClause.Clause);
        Argument("fromClause", query.FromClause.Clause);
        Argument("whereClause", query.WhereClause.Clause);
        text.Append("var query = new QueryBreakdown(\n").Append(string.Join(",\n", arguments)).Append(");\n");

        var lines = new List<string>();
        void Set(string property, string? clause)
        {
            if (!string.IsNullOrWhiteSpace(clause)) lines.Add($"query.{property} = {CsText.Clause(clause, string.Empty, rules)};");
        }

        // #236: a whole number as one, and anything else, such as @skip, as text.
        void SetRows(string property, string? clause)
        {
            if (long.TryParse(clause, NumberStyles.None, CultureInfo.InvariantCulture, out var rows))
            {
                lines.Add(string.Create(CultureInfo.InvariantCulture, $"query.{property} = {rows};"));
            }
            else
            {
                Set(property, clause);
            }
        }

        Set("GroupByClause", query.GroupByClause.Clause);
        Set("HavingClause", query.HavingClause.Clause);
        Set("SetOperationClause", query.SetOperationClause.Clause);

        // #179, #181, #183, #184: what only MariaDB's, BigQuery's, SAP ASE's or SQL Anywhere's breakdown has.
        foreach (var (property, clause) in OwnClauses(query)) Set(property, clause);
        if (query is MariaDbBreakdown mariaDb)
        {
            lines.AddRange(MariaDbQuery.Switches.Where(s => s.Value.Get(mariaDb)).Select(s => $"query.{s.Key} = true;"));
        }

        // #251: LIMIT ?, ? takes the offset first, so its values are given in that order.
        if (query is MySqlBreakdown { IsOffsetFirst: true })
        {
            lines.Add("query.IsOffsetFirst = true;");
        }

        // #182: Redshift's SELECT TOP n is written back as TOP, not LIMIT.
        if (query is RedshiftBreakdown { IsTopPaging: true })
        {
            lines.Add("query.IsTopPaging = true;");
        }

        // #183: SAP ASE's ROWS LIMIT n is written back as ROWS LIMIT, not TOP.
        if (query is SapAseBreakdown { IsRowsLimitPaging: true })
        {
            lines.Add("query.IsRowsLimitPaging = true;");
        }

        // #184: SQL Anywhere's Transact-SQL, and its FIRST or LIMIT, written back as they were read.
        if (query is SqlAnywhereBreakdown sqlAnywhere)
        {
            lines.AddRange(SqlAnywhereQuery.OptionLines(sqlAnywhere));
        }

        if (orderBy is null)
        {
            Set("OrderByClause", query.OrderByClause.Clause);
        }
        else
        {
            // #237: a line for each column, with its direction.
            lines.AddRange(orderBy.Select(c =>
                $"query.OrderByClause.Add({CsText.Clause(c.Column, string.Empty, rules)}{(c.Direction == SortDirection.Descending ? ", SortDirection.Descending" : string.Empty)});"));
        }

        SetRows("OffsetClause", query.OffsetClause.Clause);
        SetRows("FetchClause", query.FetchClause.Clause);

        // CTEs added in code, or a parsed query's, read from its WITH text.
        foreach (var cte in LinqWriter.Ctes(query))
        {
            lines.Add($"query.AddWithClause({CsText.String(cte.Name)}, {CsText.Clause(cte.Text, string.Empty, rules)});");
        }

        foreach (var (name, value) in query.Parameters)
        {
            lines.Add(ParameterLine(name, value));
        }

        if (lines.Count > 0)
        {
            text.Append('\n').Append(string.Join("\n", lines)).Append('\n');
        }

        return text.ToString().TrimEnd('\n');
    }

    // The clauses only the query's dialect has, by their names in C#, with their text.
    private static IEnumerable<(string Property, string? Clause)> OwnClauses(SqlServerQueryBreakdown query) => query switch
    {
        MariaDbBreakdown mariaDb => MariaDbQuery.Clauses.Select(c => (c.Key, c.Value(mariaDb).Clause)),
        BigQueryBreakdown bigQuery => BigQueryQuery.Clauses.Select(c => (c.Key, c.Value(bigQuery).Clause)),
        SapAseBreakdown sapAse => SapAseQuery.Clauses.Select(c => (c.Key, c.Value(sapAse).Clause)),
        SqlAnywhereBreakdown sqlAnywhere => SqlAnywhereQuery.Clauses.Select(c => (c.Key, c.Value(sqlAnywhere).Clause)),
        _ => [],
    };

    private static SqlTextRules TextRules(SqlServerQueryBreakdown query) => query switch
    {
        MySqlBreakdown => SqlTextRules.BackslashEscapes | SqlTextRules.HashComments,
        SnowflakeBreakdown => SqlTextRules.BackslashEscapes,
        BigQueryBreakdown => BigQueryText.Rules,
        RedshiftBreakdown => RedshiftText.Rules,
        _ => SqlTextRules.None,
    };

    // A parameter's value, or a comment for one with none. MySQL's ? has no name to give a value to (#178).
    private static string ParameterLine(string name, object? value)
    {
        if (value is null && name.TrimStart('@') == MySqlQuery.Placeholder)
        {
            return "// Each ? takes its value, in order, when the SQL runs.";
        }

        return CsText.Value(value) is { } literal
            ? $"query.AddParameter({CsText.String(name)}, {literal});"
            : $"// {name} has a value C# can't write here.";
    }

    /// <summary>True when the C# can be read back by <see cref="LinqQueryBreakdown.TryParse(string, out LinqQueryBreakdown?, out string?)"/>.</summary>
    /// <param name="code">The LINQ.</param>
    /// <returns>True when it can be read.</returns>
    public static bool CanRead(this LinqCode code)
    {
        ArgumentNullException.ThrowIfNull(code);
        try
        {
            LinqText.Read(code.Code);
            return true;
        }
        catch (Exception ex) when (ex is CSharpQueryException or FormatException or InvalidOperationException or ArgumentException)
        {
            return false;
        }
    }
}
