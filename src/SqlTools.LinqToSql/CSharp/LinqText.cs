using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static SqlTools.Breakdowns.LinqToSql.CSharpCode;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>
/// Reads a LINQ query written as C# text into SQL clauses (#65), without compiling or running it.
/// </summary>
/// <remarks>
/// Only an allow-list of syntax is read: LINQ query syntax, the standard query methods, lambdas,
/// member access, literals and operators, and a few string and aggregate methods. Anything else is
/// refused with its line. Tables are read by name, so <c>db.Customers</c>, <c>context.Customers</c>
/// and <c>Customers</c> are all table <c>Customers</c>, and <c>c.Name</c> is its column <c>Name</c>.
/// A variable from outside the query, such as <c>since</c>, becomes the parameter <c>@since</c>.
/// A navigation, such as <c>from o in c.Orders</c>, is read by EF's convention (#122): table
/// <c>Orders</c>, joined on <c>CustomerId</c>, the key Customers' class takes its name from.
/// </remarks>
internal sealed partial class LinqText
{
    private const string Allowed =
        "Only LINQ operators, lambdas, member access, literals and operators can be read.";

    private static readonly string[] QueryMethods =
    [
        "Where", "Select", "OrderBy", "OrderByDescending", "ThenBy", "ThenByDescending", "Join", "SelectMany", "GroupBy",
        "Distinct", "Take", "Skip", "Count", "LongCount", "First", "FirstOrDefault", "Single", "SingleOrDefault",
        "Sum", "Average", "Min", "Max", "AsQueryable", "AsNoTracking", "AsEnumerable", "ToList", "ToArray",
    ];

    private static readonly string[] PassThrough = ["AsQueryable", "AsNoTracking", "AsEnumerable", "ToList", "ToArray"];

    private static readonly Dictionary<string, string> Aggregates = new(StringComparer.Ordinal)
    {
        ["Sum"] = "SUM",
        ["Average"] = "AVG",
        ["Min"] = "MIN",
        ["Max"] = "MAX",
    };

    // What a name or expression in the query stands for.
    private abstract record Value;

    private sealed record Scalar(string Sql) : Value;

    private sealed record Row(IReadOnlyList<KeyValuePair<string, Value>> Members) : Value;

    private sealed record Group(Value Key, Value Element) : Value;

    private sealed record Table(string Name) : Value
    {
        public string? Alias { get; set; }
    }

    private sealed record Join(string Kind, Table Table, string? On);

    /// <summary>A navigation walked from a row (#122): c.Orders, or c.Orders.DefaultIfEmpty() for a LEFT JOIN.</summary>
    private sealed record Walk(Table Dependent, Table Principal, string Kind)
    {
        /// <summary>The join's ON, by convention: Customers c to Orders o on CustomerId. Call once both have aliases.</summary>
        public string On()
        {
            var key = EntityWriter.ClassName(Principal.Name) + "Id";
            return $"{Principal.Alias ?? Principal.Name}.{key} = {Dependent.Alias ?? Dependent.Name}.{key}";
        }
    }

    private readonly Dictionary<string, object?> _variables = new(StringComparer.Ordinal);
    private readonly Dictionary<string, object?> _parameters = new(StringComparer.Ordinal);
    private readonly List<Table> _tables = [];
    private readonly List<Join> _joins = [];
    private readonly List<string> _where = [];
    private readonly List<string> _having = [];
    private readonly List<string> _groupBy = [];
    private readonly List<string> _orderBy = [];
    private Value? _select;
    private Table? _from;
    private bool _grouped;
    private bool _distinct;
    private bool _finished;
    private bool _querySyntax;
    private string? _take;
    private string? _skip;
    private SyntaxNode? _skipNode;

    /// <summary>The clauses read from the C#.</summary>
    internal sealed record Clauses(
        string Select,
        string From,
        string? Where,
        string? GroupBy,
        string? Having,
        string? OrderBy,
        IReadOnlyDictionary<string, object?> Parameters,
        bool QuerySyntax)
    {
        /// <summary>Skip's row count, for OFFSET (#190).</summary>
        public string? Offset { get; init; }

        /// <summary>Take's row count after Skip, for FETCH (#191). Take on its own is TOP.</summary>
        public string? Fetch { get; init; }
    }

    /// <summary>Reads <paramref name="csharp"/>, whose last statement is the query.</summary>
    internal static Clauses Read(string csharp) => new LinqText().ReadAll(csharp);

    private Clauses ReadAll(string csharp)
    {
        var statements = ReadStatements(csharp);
        var query = statements[^1];
        foreach (var statement in statements.Take(statements.Count - 1))
        {
            if (statement.Name is null)
            {
                throw Problem(statement.Node, "Only the last statement can be the query. Before it, set variables to values.");
            }

            if (!TryValue(statement.Expression!, out var value))
            {
                throw Problem(statement.Node,
                    $"{statement.Name} isn't a value. Write the query as one statement, the last; the variables before it can hold numbers, text, true, false or new DateTime(…).");
            }

            _variables[statement.Name] = value;
        }

        var row = Chain(query.Expression!, []);
        if (_from is null)
        {
            throw Problem(query.Node, "There's no table in the query. Start from one, such as db.Customers.");
        }

        return new Clauses(SelectSql(_select ?? row), FromSql(), And(_where), List(_groupBy), And(_having), OrderBySql(), _parameters, _querySyntax)
        {
            Offset = _skip,
            Fetch = _skip is null ? null : _take,
        };
    }

    // ---- Query methods: db.Customers.Where(…).Select(…) ----

    private Value Chain(ExpressionSyntax expression, Dictionary<string, Value> scope)
    {
        switch (expression)
        {
            case ParenthesizedExpressionSyntax parenthesized:
                return Chain(parenthesized.Expression, scope);
            case QueryExpressionSyntax query:
                return Query(query, scope);
            case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name: IdentifierNameSyntax } member } call
                when !IsTableSource(call):
                {
                    var method = member.Name.Identifier.ValueText;
                    if (!QueryMethods.Contains(method))
                    {
                        throw Problem(call, $"{Brief(member)} isn't allowed here. The query methods that can be read are {string.Join(", ", QueryMethods.Except(PassThrough))}.");
                    }

                    var row = Chain(member.Expression, scope);
                    return Apply(method, call, row, scope);
                }

            default:
                {
                    var table = Source(expression, scope);
                    AddTable(table, "FROM", null);
                    return table;
                }
        }
    }

    private Value Apply(string method, InvocationExpressionSyntax call, Value row, Dictionary<string, Value> scope)
    {
        if (_finished)
        {
            throw Problem(call, $"{method} can't come after a method that ends the query, such as Count or First.");
        }

        var arguments = call.ArgumentList.Arguments.Select(a => a.Expression).ToList();
        switch (method)
        {
            case "Where":
                Expect(call, arguments, 1);
                Filter(Lambda(arguments[0], scope, row), arguments[0]);
                return row;

            case "Select":
                Expect(call, arguments, 1);
                _select = Lambda(arguments[0], scope, row);
                return _select;

            case "OrderBy" or "OrderByDescending" or "ThenBy" or "ThenByDescending":
                Expect(call, arguments, 1);
                if (method.StartsWith("OrderBy", StringComparison.Ordinal))
                {
                    _orderBy.Clear();
                }

                AddOrdering(Lambda(arguments[0], scope, row), method.EndsWith("Descending", StringComparison.Ordinal), arguments[0]);
                return row;

            case "Join":
                {
                    Expect(call, arguments, 4);
                    var inner = Source(arguments[0], scope);
                    var outerKey = Lambda(arguments[1], scope, row);
                    var innerKey = Lambda(arguments[2], scope, inner);
                    AddTable(inner, "INNER JOIN", Equal(outerKey, innerKey, call));
                    return Lambda(arguments[3], scope, row, inner);
                }

            case "SelectMany":
                {
                    Expect(call, arguments, 2);
                    var walk = WalkLambda(arguments[0], scope, row)
                        ?? throw Problem(arguments[0], "SelectMany can be read over a navigation, such as SelectMany(c => c.Orders, (c, o) => new { c, o }).");
                    var result = Lambda(arguments[1], scope, row, walk.Dependent);
                    AddTable(walk.Dependent, walk.Kind, walk.On());
                    return result;
                }

            case "GroupBy":
                return ApplyGroupBy(call, arguments, scope, row);

            case "Distinct":
                Expect(call, arguments, 0);
                _distinct = true;
                return row;

            case "Take":
                Expect(call, arguments, 1);
                _take = RowCount(arguments[0], scope);
                return row;

            case "Skip":
                Expect(call, arguments, 1);
                _skip = RowCount(arguments[0], scope);
                _skipNode = call;
                return row;

            case "Count" or "LongCount":
                FilterIfGiven(call, arguments, scope, row);
                _select = new Scalar("COUNT(*)");
                _finished = true;
                return _select;

            case "First" or "FirstOrDefault" or "Single" or "SingleOrDefault":
                FilterIfGiven(call, arguments, scope, row);
                _take = "1";
                _finished = true;
                return row;

            case "Sum" or "Average" or "Min" or "Max":
                {
                    if (arguments.Count > 1)
                    {
                        Expect(call, arguments, 1);
                    }

                    var target = arguments.Count == 1 ? Lambda(arguments[0], scope, row) : row;
                    _select = new Scalar($"{Aggregates[method]}({ScalarSql(target, call)})");
                    _finished = true;
                    return _select;
                }

            default:
                // AsQueryable, AsNoTracking, AsEnumerable, ToList, ToArray: nothing to read.
                Expect(call, arguments, 0);
                return row;
        }
    }

    private Value ApplyGroupBy(InvocationExpressionSyntax call, List<ExpressionSyntax> arguments, Dictionary<string, Value> scope, Value row)
    {
        if (arguments.Count is not (1 or 2))
        {
            throw Problem(call, "GroupBy can be read with a key, or a key and an element, such as GroupBy(o => o.CustomerId).");
        }

        var key = Lambda(arguments[0], scope, row);
        var element = arguments.Count == 2 ? Lambda(arguments[1], scope, row) : row;
        return GroupBy(key, element, arguments[0]);
    }

    private void FilterIfGiven(InvocationExpressionSyntax call, List<ExpressionSyntax> arguments, Dictionary<string, Value> scope, Value row)
    {
        if (arguments.Count > 1)
        {
            Expect(call, arguments, 1);
        }

        if (arguments.Count == 1)
        {
            Filter(Lambda(arguments[0], scope, row), arguments[0]);
        }
    }

    private static void Expect(InvocationExpressionSyntax call, List<ExpressionSyntax> arguments, int count)
    {
        if (arguments.Count != count)
        {
            var name = RightName(call.Expression);
            throw Problem(call, count switch
            {
                0 => $"{name}() takes nothing between its brackets here.",
                1 => $"{name} takes one argument here.",
                _ => $"{name} takes {count} arguments here.",
            });
        }
    }

    // ---- Query syntax: from c in db.Customers where … select … ----

    private Value Query(QueryExpressionSyntax query, Dictionary<string, Value> scope)
    {
        _querySyntax = true;
        var first = Chain(query.FromClause.Expression, scope);
        var variables = new Dictionary<string, Value>(scope, StringComparer.Ordinal);
        Bind(variables, query.FromClause.Identifier.ValueText, first);
        return Body(query.Body, variables);
    }

    private Value Body(QueryBodySyntax body, Dictionary<string, Value> variables)
    {
        foreach (var clause in body.Clauses)
        {
            switch (clause)
            {
                case FromClauseSyntax from when Navigation(from.Expression, variables) is { } walk:
                    Bind(variables, from.Identifier.ValueText, walk.Dependent);
                    AddTable(walk.Dependent, walk.Kind, walk.On());
                    break;

                case FromClauseSyntax from:
                    {
                        var table = Source(from.Expression, variables);
                        Bind(variables, from.Identifier.ValueText, table);
                        AddTable(table, "CROSS JOIN", null);
                        break;
                    }

                case JoinClauseSyntax join:
                    {
                        if (join.Into is not null)
                        {
                            throw Problem(join.Into, "join … into (a group join) can't be read yet. Use a plain join.");
                        }

                        var table = Source(join.InExpression, variables);
                        var left = Expr(join.LeftExpression, variables);
                        Bind(variables, join.Identifier.ValueText, table);
                        var right = Expr(join.RightExpression, variables);
                        AddTable(table, "INNER JOIN", Equal(left, right, join));
                        break;
                    }

                case WhereClauseSyntax where:
                    Filter(Expr(where.Condition, variables), where.Condition);
                    break;

                case LetClauseSyntax let:
                    variables[let.Identifier.ValueText] = Expr(let.Expression, variables);
                    break;

                case OrderByClauseSyntax orderBy:
                    foreach (var ordering in orderBy.Orderings)
                    {
                        AddOrdering(Expr(ordering.Expression, variables), ordering.IsKind(SyntaxKind.DescendingOrdering), ordering);
                    }

                    break;

                default:
                    throw Problem(clause, $"{Brief(clause)} isn't allowed here. {Allowed}");
            }
        }

        Value row;
        switch (body.SelectOrGroup)
        {
            case SelectClauseSyntax select:
                row = Expr(select.Expression, variables);
                _select = row;
                break;
            case GroupClauseSyntax group:
                row = GroupBy(Expr(group.ByExpression, variables), Expr(group.GroupExpression, variables), group.ByExpression);
                if (body.Continuation is null)
                {
                    _select = ((Group)row).Key;
                }

                break;
            default:
                throw Problem(body, $"{Brief(body.SelectOrGroup)} isn't allowed here. {Allowed}");
        }

        if (body.Continuation is { } continuation)
        {
            var next = new Dictionary<string, Value>(StringComparer.Ordinal);
            Bind(next, continuation.Identifier.ValueText, row);
            return Body(continuation.Body, next);
        }

        return row;
    }

    // ---- The pieces of a query ----

    private Group GroupBy(Value key, Value element, SyntaxNode node)
    {
        _groupBy.AddRange(Columns(key, node).Select(c => c.Value));
        _grouped = true;
        return new Group(key, element);
    }

    private void Filter(Value condition, SyntaxNode node)
    {
        var sql = ScalarSql(condition, node);
        (_grouped ? _having : _where).Add(sql);
    }

    private void AddOrdering(Value key, bool descending, SyntaxNode node)
    {
        foreach (var (_, sql) in Columns(key, node))
        {
            _orderBy.Add(descending ? $"{sql} DESC" : sql);
        }
    }

    private void AddTable(Table table, string kind, string? on)
    {
        if (_from is null)
        {
            _from = table;
        }
        else
        {
            _joins.Add(new Join(kind, table, on));
        }

        _tables.Add(table);
    }

    private static string Equal(Value left, Value right, SyntaxNode node)
    {
        var l = Columns(left, node);
        var r = Columns(right, node);
        if (l.Count != r.Count)
        {
            throw Problem(node, "The two sides of the join don't have the same number of keys.");
        }

        return string.Join(" AND ", l.Zip(r, (a, b) => $"{a.Value} = {b.Value}"));
    }

    private string RowCount(ExpressionSyntax expression, Dictionary<string, Value> scope) => Sql(expression, scope);

    /// <summary>Binds a range variable or lambda parameter; a table takes its name as its alias.</summary>
    private void Bind(Dictionary<string, Value> scope, string name, Value value)
    {
        if (value is Table { Alias: null } table)
        {
            var alias = name;
            for (var n = 2; _tables.Exists(t => !ReferenceEquals(t, table) && t.Alias == alias); n++)
            {
                alias = $"{name}{n}";
            }

            table.Alias = alias;
        }

        scope[name] = value;
    }

    private Value Lambda(ExpressionSyntax expression, Dictionary<string, Value> scope, params Value[] arguments)
    {
        List<ParameterSyntax> parameters;
        ExpressionSyntax? body;
        switch (expression)
        {
            case SimpleLambdaExpressionSyntax simple:
                parameters = [simple.Parameter];
                body = simple.ExpressionBody;
                break;
            case ParenthesizedLambdaExpressionSyntax parenthesized:
                parameters = [.. parenthesized.ParameterList.Parameters];
                body = parenthesized.ExpressionBody;
                break;
            default:
                throw Problem(expression, $"{Brief(expression)} should be a lambda, such as c => c.Name.");
        }

        if (body is null)
        {
            throw Problem(expression, "Write the lambda as an expression, such as c => c.Name, not a block in { }.");
        }

        if (parameters.Count != arguments.Length)
        {
            throw Problem(expression, arguments.Length == 1
                ? "This lambda takes one parameter, such as c => …."
                : $"This lambda takes {arguments.Length} parameters, such as (c, o) => ….");
        }

        var inner = new Dictionary<string, Value>(scope, StringComparer.Ordinal);
        for (var i = 0; i < arguments.Length; i++)
        {
            Bind(inner, parameters[i].Identifier.ValueText, arguments[i]);
        }

        return Expr(body, inner);
    }

    /// <summary>A table: <c>db.Customers</c>, <c>context.Customers</c>, <c>Customers</c> or <c>db.Set&lt;Customer&gt;()</c>.</summary>
    private Table Source(ExpressionSyntax expression, Dictionary<string, Value> scope)
    {
        switch (expression)
        {
            case ParenthesizedExpressionSyntax parenthesized:
                return Source(parenthesized.Expression, scope);
            case IdentifierNameSyntax name when !scope.ContainsKey(name.Identifier.ValueText) && !_variables.ContainsKey(name.Identifier.ValueText):
                return new Table(name.Identifier.ValueText);
            case MemberAccessExpressionSyntax member when Root(member) is { } root && !scope.ContainsKey(root) && !_variables.ContainsKey(root):
                return new Table(member.Name.Identifier.ValueText);
            case InvocationExpressionSyntax call when IsTableSource(call):
                {
                    var generic = (GenericNameSyntax)((MemberAccessExpressionSyntax)call.Expression).Name;
                    return new Table(RightName((ExpressionSyntax)generic.TypeArgumentList.Arguments[0]));
                }

            default:
                throw Problem(expression, $"{Brief(expression)} isn't a table. Start from a table, such as db.Customers.");
        }
    }

    /// <summary>A lambda that walks a navigation from its row, as c => c.Orders in SelectMany.</summary>
    private Walk? WalkLambda(ExpressionSyntax expression, Dictionary<string, Value> scope, Value row)
    {
        if (expression is not SimpleLambdaExpressionSyntax { ExpressionBody: { } body } lambda)
        {
            return null;
        }

        var inner = new Dictionary<string, Value>(scope, StringComparer.Ordinal);
        Bind(inner, lambda.Parameter.Identifier.ValueText, row);
        return Navigation(body, inner);
    }

    /// <summary>A table's collection of another, as c.Orders or x.o.Shipments, perhaps with DefaultIfEmpty().</summary>
    private Walk? Navigation(ExpressionSyntax expression, Dictionary<string, Value> scope)
    {
        var kind = "INNER JOIN";
        if (expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "DefaultIfEmpty" } outer, ArgumentList.Arguments.Count: 0 })
        {
            expression = outer.Expression;
            kind = "LEFT JOIN";
        }

        return expression is MemberAccessExpressionSyntax { Name: IdentifierNameSyntax name } member
            && Root(member) is { } root && scope.ContainsKey(root)
            && Expr(member.Expression, scope) is Table principal
            ? new Walk(new Table(name.Identifier.ValueText), principal, kind)
            : null;
    }

    private static bool IsTableSource(InvocationExpressionSyntax call) =>
        call.Expression is MemberAccessExpressionSyntax { Name: GenericNameSyntax { TypeArgumentList.Arguments.Count: 1 } generic }
        && generic.Identifier.ValueText is "Set" or "GetTable"
        && call.ArgumentList.Arguments.Count == 0;

    /// <summary>The first name of <c>a.b.c</c>, when the whole thing is names.</summary>
    private static string? Root(MemberAccessExpressionSyntax member) => member.Expression switch
    {
        IdentifierNameSyntax name => name.Identifier.ValueText,
        ThisExpressionSyntax => "this",
        MemberAccessExpressionSyntax inner => Root(inner),
        _ => null,
    };

    // ---- Expressions ----

    private Value Expr(ExpressionSyntax expression, Dictionary<string, Value> scope)
    {
        switch (expression)
        {
            case ParenthesizedExpressionSyntax parenthesized:
                {
                    var inner = Expr(parenthesized.Expression, scope);
                    return inner is Scalar scalar ? new Scalar($"({scalar.Sql})") : inner;
                }

            case CastExpressionSyntax cast:
                return Expr(cast.Expression, scope);

            case LiteralExpressionSyntax literal:
                return new Scalar(Literal(literal));

            case IdentifierNameSyntax name:
                return Name(name, scope);

            case MemberAccessExpressionSyntax member:
                return Member(member, scope);

            case BinaryExpressionSyntax binary:
                return Binary(binary, scope);

            case PrefixUnaryExpressionSyntax unary when unary.IsKind(SyntaxKind.LogicalNotExpression):
                return new Scalar($"NOT {Sql(unary.Operand, scope)}");

            case PrefixUnaryExpressionSyntax unary when unary.IsKind(SyntaxKind.UnaryMinusExpression):
                return new Scalar($"-{Sql(unary.Operand, scope)}");

            case ConditionalExpressionSyntax conditional:
                return new Scalar(
                    $"CASE WHEN {Sql(conditional.Condition, scope)} THEN {Sql(conditional.WhenTrue, scope)} ELSE {Sql(conditional.WhenFalse, scope)} END");

            case AnonymousObjectCreationExpressionSyntax anonymous:
                return new Row(anonymous.Initializers.Select(i => new KeyValuePair<string, Value>(
                    i.NameEquals?.Name.Identifier.ValueText ?? MemberName(i.Expression),
                    Expr(i.Expression, scope))).ToList());

            case BaseObjectCreationExpressionSyntax creation when TryDate(creation, out var date):
                return new Scalar($"'{DateText(date)}'");

            case InvocationExpressionSyntax call:
                return Call(call, scope);

            default:
                throw Problem(expression, $"{Brief(expression)} isn't allowed here. {Allowed}");
        }
    }

    private string Sql(ExpressionSyntax expression, Dictionary<string, Value> scope) => ScalarSql(Expr(expression, scope), expression);

    private static string ScalarSql(Value value, SyntaxNode? node) => value switch
    {
        Scalar scalar => scalar.Sql,
        Group group => ScalarSql(group.Key, node),
        _ when node is not null => throw Problem(node, $"{Brief(node)} is a whole row here, where a single value is needed."),
        _ => throw new CSharpQueryException(0, "A whole row is used where a single value is needed."),
    };

    private Value Name(IdentifierNameSyntax name, Dictionary<string, Value> scope)
    {
        var text = name.Identifier.ValueText;
        if (scope.TryGetValue(text, out var value))
        {
            return value;
        }

        // A variable from outside the query is a parameter, with its value when the C# sets one.
        _parameters.TryAdd($"@{text}", _variables.GetValueOrDefault(text));
        return new Scalar($"@{text}");
    }

    private Value Member(MemberAccessExpressionSyntax member, Dictionary<string, Value> scope)
    {
        if (member.Name is not IdentifierNameSyntax)
        {
            throw Problem(member, $"{Brief(member)} isn't allowed here. {Allowed}");
        }

        var name = member.Name.Identifier.ValueText;
        if (member.Expression is IdentifierNameSyntax { Identifier.ValueText: "DateTime" } && !scope.ContainsKey("DateTime"))
        {
            return name switch
            {
                "Now" => new Scalar("GETDATE()"),
                "UtcNow" => new Scalar("GETUTCDATE()"),
                "Today" => new Scalar("CAST(GETDATE() AS date)"),
                _ => throw Problem(member, $"DateTime.{name} isn't allowed here. DateTime.Now, UtcNow and Today can be read."),
            };
        }

        var target = Expr(member.Expression, scope);
        return target switch
        {
            Table table => new Scalar($"{table.Alias ?? table.Name}.{name}"),
            Row row => row.Members.FirstOrDefault(m => m.Key == name).Value
                ?? throw Problem(member, $"{name} isn't one of {string.Join(", ", row.Members.Select(m => m.Key))}."),
            Group group when name == "Key" => group.Key,
            Scalar scalar when name == "Length" => new Scalar($"LEN({scalar.Sql})"),
            Scalar scalar when name is "Year" or "Month" or "Day" => new Scalar($"{name.ToUpperInvariant()}({scalar.Sql})"),
            _ => throw Problem(member, $"{Brief(member)} isn't allowed here. {Allowed}"),
        };
    }

    private Scalar Binary(BinaryExpressionSyntax binary, Dictionary<string, Value> scope)
    {
        var kind = binary.Kind();
        if (kind is SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression)
        {
            var test = kind == SyntaxKind.EqualsExpression ? "IS NULL" : "IS NOT NULL";
            if (binary.Right.IsKind(SyntaxKind.NullLiteralExpression))
            {
                return new Scalar($"{Sql(binary.Left, scope)} {test}");
            }

            if (binary.Left.IsKind(SyntaxKind.NullLiteralExpression))
            {
                return new Scalar($"{Sql(binary.Right, scope)} {test}");
            }
        }

        if (kind == SyntaxKind.CoalesceExpression)
        {
            return new Scalar($"COALESCE({Sql(binary.Left, scope)}, {Sql(binary.Right, scope)})");
        }

        var op = kind switch
        {
            SyntaxKind.EqualsExpression => "=",
            SyntaxKind.NotEqualsExpression => "<>",
            SyntaxKind.LessThanExpression => "<",
            SyntaxKind.LessThanOrEqualExpression => "<=",
            SyntaxKind.GreaterThanExpression => ">",
            SyntaxKind.GreaterThanOrEqualExpression => ">=",
            SyntaxKind.LogicalAndExpression => "AND",
            SyntaxKind.LogicalOrExpression => "OR",
            SyntaxKind.AddExpression => "+",
            SyntaxKind.SubtractExpression => "-",
            SyntaxKind.MultiplyExpression => "*",
            SyntaxKind.DivideExpression => "/",
            SyntaxKind.ModuloExpression => "%",
            _ => throw Problem(binary, $"The operator {binary.OperatorToken.Text} isn't allowed here. {Allowed}"),
        };

        return new Scalar($"{Sql(binary.Left, scope)} {op} {Sql(binary.Right, scope)}");
    }

    private Scalar Call(InvocationExpressionSyntax call, Dictionary<string, Value> scope)
    {
        if (call.Expression is not MemberAccessExpressionSyntax { Name: IdentifierNameSyntax } member)
        {
            throw Problem(call, $"{Brief(call.Expression)} isn't allowed here. {Allowed}");
        }

        var method = member.Name.Identifier.ValueText;
        var arguments = call.ArgumentList.Arguments.Select(a => a.Expression).ToList();

        // A method on a type or a table, such as File.Exists or db.Orders.Any, is never run.
        if (!IsOnRowValue(member, scope))
        {
            throw Problem(call, $"{Brief(member)} isn't allowed here. {Allowed}");
        }

        var value = Expr(member.Expression, scope);
        if (value is Group group)
        {
            return Aggregate(method, call, arguments, group, scope);
        }

        if (value is not Scalar text)
        {
            throw Problem(call, $"{Brief(member)} isn't allowed here. {Allowed}");
        }

        switch (method)
        {
            case "Contains" or "StartsWith" or "EndsWith" when arguments.Count == 1:
                return new Scalar($"{text.Sql} LIKE {LikePattern(method, arguments[0], scope)}");

            case "ToUpper" or "ToUpperInvariant" when arguments.Count == 0:
                return new Scalar($"UPPER({text.Sql})");
            case "ToLower" or "ToLowerInvariant" when arguments.Count == 0:
                return new Scalar($"LOWER({text.Sql})");
            case "Trim" when arguments.Count == 0:
                return new Scalar($"TRIM({text.Sql})");
            default:
                throw Problem(call, $"{Brief(member)} isn't allowed here. {Allowed}");
        }
    }

    // Whether a method's receiver is a value from the query's rows or a variable, not a type or a table.
    private bool IsOnRowValue(MemberAccessExpressionSyntax member, Dictionary<string, Value> scope)
    {
        if (member.Expression is IdentifierNameSyntax target
            && !scope.ContainsKey(target.Identifier.ValueText)
            && !_variables.ContainsKey(target.Identifier.ValueText))
        {
            return false;
        }

        return !(member.Expression is MemberAccessExpressionSyntax inner && Root(inner) is { } root && !scope.ContainsKey(root));
    }

    // The LIKE pattern for Contains, StartsWith or EndsWith: quoted when the argument is a literal.
    private string LikePattern(string method, ExpressionSyntax argument, Dictionary<string, Value> scope)
    {
        if (argument is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression))
        {
            return Quote(method switch
            {
                "Contains" => $"%{literal.Token.ValueText}%",
                "StartsWith" => $"{literal.Token.ValueText}%",
                _ => $"%{literal.Token.ValueText}",
            });
        }

        return method switch
        {
            "Contains" => $"'%' + {Sql(argument, scope)} + '%'",
            "StartsWith" => $"{Sql(argument, scope)} + '%'",
            _ => $"'%' + {Sql(argument, scope)}",
        };
    }

    private Scalar Aggregate(string method, InvocationExpressionSyntax call, List<ExpressionSyntax> arguments, Group group, Dictionary<string, Value> scope)
    {
        switch (method)
        {
            case "Count" or "LongCount" when arguments.Count == 0:
                return new Scalar("COUNT(*)");
            case "Count" or "LongCount" when arguments.Count == 1:
                return new Scalar($"COUNT(CASE WHEN {ScalarSql(Lambda(arguments[0], scope, group.Element), arguments[0])} THEN 1 END)");
            case "Sum" or "Average" or "Min" or "Max" when arguments.Count == 1:
                return new Scalar($"{Aggregates[method]}({ScalarSql(Lambda(arguments[0], scope, group.Element), arguments[0])})");
            case "Sum" or "Average" or "Min" or "Max" when arguments.Count == 0 && group.Element is Scalar element:
                return new Scalar($"{Aggregates[method]}({element.Sql})");
            default:
                throw Problem(call, $"{method} on a group isn't allowed here. Count, Sum, Average, Min and Max can be read.");
        }
    }

    // ---- SQL text ----

    private static List<KeyValuePair<string, string>> Columns(Value value, SyntaxNode node) => value switch
    {
        Scalar scalar => [new(ColumnName(scalar.Sql) ?? string.Empty, scalar.Sql)],
        Row row => row.Members.SelectMany(m => m.Value is Scalar member
            ? [new(m.Key, member.Sql)]
            : Columns(m.Value, node)).ToList(),
        Group group => Columns(group.Key, node),
        _ => throw Problem(node, $"{Brief(node)} is a whole table here. Name its columns, such as c.Name."),
    };

    private string SelectSql(Value value)
    {
        var columns = SelectColumns(value).ToList();
        var top = _take is not null && _skip is null ? $"TOP ({_take}) " : string.Empty;
        var distinct = _distinct ? "DISTINCT " : string.Empty;
        return distinct + top + string.Join($",{Environment.NewLine}", columns);
    }

    private IEnumerable<string> SelectColumns(Value value)
    {
        switch (value)
        {
            case Scalar scalar:
                yield return scalar.Sql;
                break;
            case Table table:
                yield return _joins.Count == 0 ? "*" : $"{table.Alias ?? table.Name}.*";
                break;
            case Group group:
                foreach (var column in SelectColumns(group.Key))
                {
                    yield return column;
                }

                break;
            case Row row:
                foreach (var (name, member) in row.Members)
                {
                    if (member is Scalar scalar)
                    {
                        yield return ColumnName(scalar.Sql) == name ? scalar.Sql : $"{scalar.Sql} AS {name}";
                    }
                    else
                    {
                        foreach (var column in SelectColumns(member))
                        {
                            yield return column;
                        }
                    }
                }

                break;
        }
    }

    private string FromSql()
    {
        var lines = new List<string> { Named(_from!) };
        lines.AddRange(_joins.Select(j => j.On is null ? $"{j.Kind} {Named(j.Table)}" : $"{j.Kind} {Named(j.Table)} ON {j.On}"));
        return string.Join(Environment.NewLine, lines);
    }

    private static string Named(Table table) => table.Alias is null || table.Alias == table.Name ? table.Name : $"{table.Name} {table.Alias}";

    private string? OrderBySql()
    {
        if (_skip is not null && _orderBy.Count == 0)
        {
            throw Problem(_skipNode!, "Skip needs an OrderBy before it, so the rows it skips are always the same.");
        }

        return _orderBy.Count == 0 ? null : string.Join(", ", _orderBy);
    }

    private static string? And(List<string> conditions) => conditions.Count switch
    {
        0 => null,
        1 => conditions[0],
        _ => string.Join(" AND ", conditions.Select(c => c.Contains(" OR ", StringComparison.Ordinal) ? $"({c})" : c)),
    };

    private static string? List(List<string> columns) => columns.Count == 0 ? null : string.Join(", ", columns);

    /// <summary>The column a SQL expression names, such as Name for c.Name; null for anything else.</summary>
    private static string? ColumnName(string sql) => ColumnPattern().Match(sql) is { Success: true } match ? match.Groups[1].Value : null;

    private static string MemberName(ExpressionSyntax expression) => expression switch
    {
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
        IdentifierNameSyntax name => name.Identifier.ValueText,
        _ => throw Problem(expression, $"Give {Brief(expression)} a name, such as Total = {Brief(expression)}."),
    };

    private static string Literal(LiteralExpressionSyntax literal) => literal.Kind() switch
    {
        SyntaxKind.StringLiteralExpression or SyntaxKind.CharacterLiteralExpression => Quote(literal.Token.ValueText),
        SyntaxKind.TrueLiteralExpression => "1",
        SyntaxKind.FalseLiteralExpression => "0",
        SyntaxKind.NullLiteralExpression => "NULL",
        SyntaxKind.NumericLiteralExpression => Convert.ToString(literal.Token.Value, CultureInfo.InvariantCulture) ?? literal.Token.Text,
        _ => throw Problem(literal, $"{Brief(literal)} isn't allowed here. {Allowed}"),
    };

    private static string Quote(string text) => $"'{text.Replace("'", "''", StringComparison.Ordinal)}'";

    private static string DateText(DateTime date) => date.TimeOfDay == TimeSpan.Zero
        ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        : date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^(?:\w+\.)?(\w+)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ColumnPattern();
}
