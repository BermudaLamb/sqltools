using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Enums.SQL;
using BigQueryBreakdown = SqlTools.Breakdowns.BigQuery.QueryBreakdown;
using MariaDbBreakdown = SqlTools.Breakdowns.MariaDb.QueryBreakdown;
using MySqlBreakdown = SqlTools.Breakdowns.MySql.QueryBreakdown;
using RedshiftBreakdown = SqlTools.Breakdowns.Redshift.QueryBreakdown;
using SapAseBreakdown = SqlTools.Breakdowns.SapAse.QueryBreakdown;
using SqlAnywhereBreakdown = SqlTools.Breakdowns.SqlAnywhere.QueryBreakdown;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;
using static SqlTools.Breakdowns.LinqToSql.CSharpCode;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>
/// Reads a <see cref="SqlServerQueryBreakdown"/> built in C# code, clause by clause, from its text (#65).
/// The C# is parsed, never compiled or run.
/// </summary>
public static class QueryBreakdownCode
{
    private static readonly string[] ConstructorParameters = ["selectClause", "fromClause", "whereClause", "orderByClause"];

    private static readonly Dictionary<string, Func<SqlServerQueryBreakdown, ISqlClause>> ClauseProperties = new(StringComparer.Ordinal)
    {
        ["SelectClause"] = q => q.SelectClause,
        ["FromClause"] = q => q.FromClause,
        ["WhereClause"] = q => q.WhereClause,
        ["GroupByClause"] = q => q.GroupByClause,
        ["HavingClause"] = q => q.HavingClause,
        ["SetOperationClause"] = q => q.SetOperationClause,
        ["OrderByClause"] = q => q.OrderByClause,
        ["OffsetClause"] = q => q.OffsetClause,
        ["FetchClause"] = q => q.FetchClause,
    };

    // #236: the clauses that also take a whole number.
    private static readonly Dictionary<string, Action<SqlServerQueryBreakdown, RowCountClause>> RowCountProperties = new(StringComparer.Ordinal)
    {
        ["OffsetClause"] = (q, rows) => q.OffsetClause = rows,
        ["FetchClause"] = (q, rows) => q.FetchClause = rows,
    };

    private const string DirectionIsRead = "The direction should be SortDirection.Ascending or SortDirection.Descending.";

    private const string WhatIsRead =
        "Only new QueryBreakdown(…), lines setting its clauses such as query.WhereClause = \"…\" or query.OffsetClause = 20, query.OrderByClause.Add(\"…\", SortDirection.Descending), query.AddWhereClause(\"…\"), query.AddWithClause(\"Name\", \"…\") and query.AddParameter(\"@name\", value) can be read.";

    /// <summary>
    /// Reads C# that builds a <c>QueryBreakdown</c>: <c>new QueryBreakdown(…)</c> with text for its
    /// clauses, then lines setting its clauses, such as <c>query.GroupByClause = "c.Name";</c>.
    /// </summary>
    /// <remarks>
    /// The constructor's arguments can be given in order or by name (<c>selectClause</c>,
    /// <c>fromClause</c>, <c>whereClause</c>, <c>orderByClause</c>). Each clause is text: a string
    /// literal of any kind, including a raw <c>"""</c> string, or literals joined with <c>+</c>.
    /// <c>OffsetClause</c> and <c>FetchClause</c> also take a whole number: <c>query.OffsetClause = 20;</c>.
    /// The longer <c>query.GroupByClause.Clause = "c.Name";</c> is read too.
    /// <c>OrderByClause.Add("…", SortDirection.Descending)</c> adds a column to the ORDER BY, ascending with no direction.
    /// <c>AddWhereClause("…")</c> adds a condition with AND, and <c>AddParameter("@name", value)</c> sets a
    /// parameter's value. With <c>using SqlTools.Breakdowns.MariaDb;</c> the breakdown is MariaDB's (#179), whose own
    /// clauses can be set too, and <c>query.IsWithTies = true;</c> and the like. With <c>using SqlTools.Breakdowns.MySql;</c>
    /// it's MySQL's, and <c>query.IsOffsetFirst = true;</c> is read (#251). With <c>using SqlTools.Breakdowns.BigQuery;</c> it's
    /// BigQuery's (#181), and its QualifyClause, WindowClause and SetOperationClause can be set. With
    /// <c>using SqlTools.Breakdowns.Redshift;</c> it's Redshift's (#182), and <c>query.IsTopPaging = true;</c> is read. With
    /// <c>using SqlTools.Breakdowns.SapAse;</c> it's SAP ASE's (#183), whose ComputeClause and OptionsClause can be set, and
    /// <c>query.IsRowsLimitPaging = true;</c> is read. With <c>using SqlTools.Breakdowns.SqlAnywhere;</c> it's SAP SQL
    /// Anywhere's (#184), whose OptionsClause can be set, and <c>query.Syntax = SqlAnywhereSyntax.TransactSql;</c> and
    /// <c>query.RowLimit = SqlAnywhereRowLimit.Limit;</c> are read. Other using lines and comments are skipped. Anything
    /// else is refused with its line.
    /// </remarks>
    /// <param name="csharp">The C#.</param>
    /// <returns>The breakdown the C# builds.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="csharp"/> is null.</exception>
    /// <exception cref="CSharpQueryException">The C# has a syntax error, or code that isn't read.</exception>
    public static SqlServerQueryBreakdown Parse(string csharp)
    {
        var statements = ReadStatements(csharp);
        var query = NewBreakdown(statements[0].Node);
        string? name = null;
        var created = false;

        foreach (var statement in statements)
        {
            var expression = statement.Expression!;
            if (expression is BaseObjectCreationExpressionSyntax creation && IsQueryBreakdown(creation))
            {
                if (created)
                {
                    throw Problem(statement.Node, "There's already a QueryBreakdown. Build one per query.");
                }

                Construct(query, creation);
                name = statement.Name;
                created = true;
                continue;
            }

            if (!created)
            {
                throw Problem(statement.Node, $"Start with new QueryBreakdown(…). {WhatIsRead}");
            }

            switch (expression)
            {
                case AssignmentExpressionSyntax assignment when assignment.IsKind(SyntaxKind.SimpleAssignmentExpression):
                    Assign(query, assignment, name);
                    break;
                case InvocationExpressionSyntax call:
                    Invoke(query, call, name);
                    break;
                default:
                    throw Problem(statement.Node, WhatIsRead);
            }
        }

        if (!created)
        {
            throw new CSharpQueryException(0, "There's no new QueryBreakdown(…) in the C#.");
        }

        if (string.IsNullOrWhiteSpace(query.SelectClause.Clause) || string.IsNullOrWhiteSpace(query.FromClause.Clause))
        {
            throw new CSharpQueryException(0, "The QueryBreakdown needs a SELECT and a FROM, such as new QueryBreakdown(\"c.Name\", \"dbo.Customers c\").");
        }

        return query;
    }

    /// <summary>Tries to read C# that builds a <c>QueryBreakdown</c>. See <see cref="Parse(string)"/>.</summary>
    /// <param name="csharp">The C#.</param>
    /// <param name="result">The breakdown, or null when the C# can't be read.</param>
    /// <param name="errorMessage">Why it can't be read, starting with the line, or null.</param>
    /// <returns>True when the C# was read.</returns>
    public static bool TryParse(string csharp, out SqlServerQueryBreakdown? result, out string? errorMessage)
    {
        try
        {
            result = Parse(csharp);
            errorMessage = null;
            return true;
        }
        catch (CSharpQueryException ex)
        {
            result = null;
            errorMessage = ex.Message;
            return false;
        }
    }

    // An empty breakdown of the dialect whose using line the C# has: MariaDB's, BigQuery's (#181), Redshift's (#182), SAP
    // ASE's (#183), SQL Anywhere's (#184) or MySQL's (#251), or SQL Server's for any other.
    private static SqlServerQueryBreakdown NewBreakdown(SyntaxNode node)
    {
        var usings = ((CompilationUnitSyntax)node.SyntaxTree.GetRoot()).Usings.Select(u => u.Name?.ToString()).ToList();
        if (usings.Contains(typeof(MariaDbBreakdown).Namespace)) return new MariaDbBreakdown();
        if (usings.Contains(typeof(BigQueryBreakdown).Namespace)) return new BigQueryBreakdown();
        if (usings.Contains(typeof(RedshiftBreakdown).Namespace)) return new RedshiftBreakdown();
        if (usings.Contains(typeof(SapAseBreakdown).Namespace)) return new SapAseBreakdown();
        if (usings.Contains(typeof(SqlAnywhereBreakdown).Namespace)) return new SqlAnywhereBreakdown();
        return usings.Contains(typeof(MySqlBreakdown).Namespace) ? new MySqlBreakdown() : new SqlServerQueryBreakdown();
    }

    private static bool IsQueryBreakdown(BaseObjectCreationExpressionSyntax creation) =>
        creation is ObjectCreationExpressionSyntax named && RightName(named.Type) is "QueryBreakdown" or "LinqQueryBreakdown";

    private static void Construct(SqlServerQueryBreakdown query, BaseObjectCreationExpressionSyntax creation)
    {
        if (creation.Initializer is not null)
        {
            throw Problem(creation.Initializer, "Set the clauses after new QueryBreakdown(…), such as query.WhereClause = \"…\";, not in { }.");
        }

        var arguments = creation.ArgumentList?.Arguments ?? default;
        if (arguments.Count > ConstructorParameters.Length)
        {
            throw Problem(creation, "new QueryBreakdown(…) takes at most four clauses: selectClause, fromClause, whereClause and orderByClause.");
        }

        var given = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < arguments.Count; i++)
        {
            var argument = arguments[i];
            var parameter = argument.NameColon?.Name.Identifier.ValueText ?? ConstructorParameters[i];
            if (!ConstructorParameters.Contains(parameter))
            {
                throw Problem(argument, $"new QueryBreakdown(…) has no parameter {parameter}. It has {string.Join(", ", ConstructorParameters)}.");
            }

            if (!given.Add(parameter))
            {
                throw Problem(argument, $"{parameter} is given twice.");
            }

            var text = Text(argument.Expression)
                ?? throw Problem(argument, $"{parameter} should be text in quotes, such as \"c.Name\".");
            var clause = parameter switch
            {
                "selectClause" => query.SelectClause,
                "fromClause" => query.FromClause,
                "whereClause" => query.WhereClause,
                _ => (ISqlClause)query.OrderByClause,
            };
            clause.Clause = text.Trim();
        }
    }

    private static void Assign(SqlServerQueryBreakdown query, AssignmentExpressionSyntax assignment, string? name)
    {
        // #246: query.WhereClause = "…", or the longer query.WhereClause.Clause = "…"
        var target = assignment.Left as MemberAccessExpressionSyntax;
        var isLong = target is { Name.Identifier.ValueText: "Clause", Expression: MemberAccessExpressionSyntax };
        var property = isLong ? (MemberAccessExpressionSyntax)target!.Expression : target;
        if (target is not null && SwitchOf(query, target.Name.Identifier.ValueText) is { } set)
        {
            CheckTarget(target.Expression, name);
            set(TryValue(assignment.Right, out var on) && on is bool isOn
                ? isOn
                : throw Problem(assignment.Right, $"{target.Name.Identifier.ValueText} should be true or false."));
            return;
        }

        // #184: SQL Anywhere's Syntax and RowLimit options, each set to one of its enum values
        if (target is not null && query is SqlAnywhereBreakdown sqlAnywhere
            && SqlAnywhereQuery.Options.TryGetValue(target.Name.Identifier.ValueText, out var option))
        {
            CheckTarget(target.Expression, name);
            var value = assignment.Right is MemberAccessExpressionSyntax member && RightName(member.Expression) == option.Type.Name
                ? member.Name.Identifier.ValueText
                : null;
            if (value is null || !option.Set(sqlAnywhere, value))
            {
                throw Problem(assignment.Right, $"{target.Name.Identifier.ValueText} should be one of {string.Join(", ", Enum.GetNames(option.Type).Select(n => $"{option.Type.Name}.{n}"))}.");
            }

            return;
        }

        if (property is null || ClauseOf(query, property.Name.Identifier.ValueText) is not { } clause)
        {
            throw Problem(assignment, $"Only a clause can be set, such as {name ?? "query"}.WhereClause = \"…\". The clauses are {string.Join(", ", ClauseProperties.Keys)}.");
        }

        CheckTarget(property.Expression, name);
        var clauseName = property.Name.Identifier.ValueText;
        if (Text(assignment.Right) is { } text)
        {
            clause.Clause = text.Trim();
            return;
        }

        // #236: query.OffsetClause = 20
        if (isLong || !RowCountProperties.TryGetValue(clauseName, out var setRows))
        {
            throw Problem(assignment.Right, $"{clauseName}{(isLong ? ".Clause" : string.Empty)} should be text in quotes.");
        }

        setRows(query, Rows(assignment.Right)
            ?? throw Problem(assignment.Right, $"{clauseName} should be a whole number, zero or more, such as 20, or text in quotes, such as \"@skip\"."));
    }

    // Sets the query's true or false property of that name, or null when it has none.
    private static Action<bool>? SwitchOf(SqlServerQueryBreakdown query, string name) => query switch
    {
        MySqlBreakdown mySql when name == nameof(MySqlBreakdown.IsOffsetFirst) => on => mySql.IsOffsetFirst = on,
        MariaDbBreakdown mariaDb when MariaDbQuery.Switches.TryGetValue(name, out var option) => on => option.Set(mariaDb, on),
        RedshiftBreakdown redshift when name == nameof(RedshiftBreakdown.IsTopPaging) => on => redshift.IsTopPaging = on,
        SapAseBreakdown sapAse when name == nameof(SapAseBreakdown.IsRowsLimitPaging) => on => sapAse.IsRowsLimitPaging = on,
        _ => null,
    };

    // The query's clause of that name, or null when it has none.
    private static ISqlClause? ClauseOf(SqlServerQueryBreakdown query, string name)
    {
        if (query is MariaDbBreakdown mariaDb && MariaDbQuery.Clauses.TryGetValue(name, out var own)) return own(mariaDb);
        if (query is BigQueryBreakdown bigQuery && BigQueryQuery.Clauses.TryGetValue(name, out var its)) return its(bigQuery);
        if (query is SapAseBreakdown sapAse && SapAseQuery.Clauses.TryGetValue(name, out var ase)) return ase(sapAse);
        if (query is SqlAnywhereBreakdown sqlAnywhere && SqlAnywhereQuery.Clauses.TryGetValue(name, out var sa)) return sa(sqlAnywhere);
        return ClauseProperties.TryGetValue(name, out var clause) ? clause(query) : null;
    }

    // A whole number, zero or more, or null when the C# isn't one.
    private static long? Rows(ExpressionSyntax expression) =>
        TryValue(expression, out var value) ? value switch
        {
            int i and >= 0 => i,
            uint u => u,
            long l and >= 0 => l,
            _ => null,
        } : null;

    private static void Invoke(SqlServerQueryBreakdown query, InvocationExpressionSyntax call, string? name)
    {
        if (call.Expression is not MemberAccessExpressionSyntax member)
        {
            throw Problem(call, $"{Brief(call.Expression)} isn't allowed here. {WhatIsRead}");
        }

        var method = member.Name.Identifier.ValueText;
        var arguments = call.ArgumentList.Arguments;
        switch (method)
        {
            case "Add" when arguments.Count is 1 or 2
                && member.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "OrderByClause" } orderBy:
                {
                    // #237: query.OrderByClause.Add("Revenue", SortDirection.Descending)
                    CheckTarget(orderBy.Expression, name);
                    var column = Text(arguments[0].Expression);
                    if (string.IsNullOrWhiteSpace(column))
                    {
                        throw Problem(arguments[0], "OrderByClause.Add takes a column as text in quotes, such as \"c.Name\".");
                    }

                    query.OrderByClause.Add(column, arguments.Count == 1 ? SortDirection.Ascending : Direction(arguments[1]));
                    break;
                }

            case "AddWhereClause" when arguments.Count == 1:
                {
                    CheckTarget(member.Expression, name);
                    var text = Text(arguments[0].Expression)
                        ?? throw Problem(arguments[0], "AddWhereClause takes text in quotes, such as \"c.IsActive = 1\".");
                    query.AddWhereClause(text.Trim());
                    break;
                }

            case "AddParameter" when arguments.Count == 2:
                {
                    CheckTarget(member.Expression, name);
                    var parameter = Text(arguments[0].Expression)
                        ?? throw Problem(arguments[0], "The parameter's name should be text in quotes, such as \"@since\".");
                    if (!TryValue(arguments[1].Expression, out var value) || value is null)
                    {
                        throw Problem(arguments[1], "The parameter's value should be a number, text, true, false or new DateTime(…).");
                    }

                    query.AddParameter(parameter, value);
                    break;
                }

            case "AddWithClause" when arguments.Count == 2:
                {
                    // #68: query.AddWithClause("Name", "SELECT …"), as QueryCSharp.ToQueryBreakdownCode writes a CTE.
                    CheckTarget(member.Expression, name);
                    var table = Text(arguments[0].Expression)
                        ?? throw Problem(arguments[0], "The CTE's name should be text in quotes, such as \"Recent\".");
                    var sql = Text(arguments[1].Expression)
                        ?? throw Problem(arguments[1], "The CTE's query should be text in quotes.");
                    try
                    {
                        query.AddWithClause(table.Trim(), sql.Trim());
                    }
                    catch (Exception ex) when (ex is not OutOfMemoryException)
                    {
                        throw Problem(call, $"The CTE {table} couldn't be added: {ex.Message}");
                    }

                    break;
                }

            default:
                throw Problem(call, $"{Brief(member)} isn't allowed here. {WhatIsRead}");
        }
    }

    private static SortDirection Direction(ArgumentSyntax argument) =>
        argument.Expression is MemberAccessExpressionSyntax member && RightName(member.Expression) == nameof(SortDirection)
            ? member.Name.Identifier.ValueText switch
            {
                nameof(SortDirection.Ascending) => SortDirection.Ascending,
                nameof(SortDirection.Descending) => SortDirection.Descending,
                _ => throw Problem(argument, DirectionIsRead),
            }
            : throw Problem(argument, DirectionIsRead);

    private static void CheckTarget(ExpressionSyntax target, string? name)
    {
        if (target is not IdentifierNameSyntax identifier || (name is not null && identifier.Identifier.ValueText != name))
        {
            throw Problem(target, name is null
                ? "Keep the QueryBreakdown in a variable, such as var query = new QueryBreakdown(…);, and set its clauses through it."
                : $"{Brief(target)} isn't the QueryBreakdown; that's {name}.");
        }
    }
}
