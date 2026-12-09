using System.Text;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>
/// Writes the tables a query uses as EF Core entities (#79): a partial class per table with the
/// columns the query uses, and a partial <c>DbContext</c> with a <c>DbSet</c> for each, named as
/// <c>db.</c> uses it in the LINQ. Each type is guessed from how the query uses the column, with a
/// comment saying why.
/// </summary>
internal sealed class EntityWriter
{
    private const string Indent = "    ";

    private static readonly HashSet<string> Comparisons = new(StringComparer.Ordinal) { "=", "<>", "!=", "<", ">", "<=", ">=" };
    private static readonly HashSet<string> Arithmetic = new(StringComparer.Ordinal) { "+", "-", "*", "/", "%" };
    private static readonly HashSet<string> DateFunctions = new(StringComparer.OrdinalIgnoreCase)
    {
        "YEAR", "MONTH", "DAY", "DATEPART", "DATENAME", "DATEDIFF", "DATE_TRUNC", "EOMONTH", "DATEADD",
    };
    private static readonly HashSet<string> StringFunctions = new(StringComparer.OrdinalIgnoreCase)
    {
        "UPPER", "LOWER", "LEN", "LENGTH", "SUBSTRING", "LEFT", "RIGHT", "TRIM", "LTRIM", "RTRIM", "REPLACE", "CHARINDEX", "CONCAT",
    };
    private static readonly HashSet<string> Now = new(StringComparer.OrdinalIgnoreCase)
    {
        "GETDATE", "GETUTCDATE", "SYSDATETIME", "NOW", "CURRENT_TIMESTAMP", "CURRENT_DATE", "DATEADD",
    };

    private readonly IReadOnlyDictionary<string, object> _values;
    private readonly Dictionary<string, Entity> _entities = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _unplaced = [];

    private EntityWriter(IReadOnlyDictionary<string, object> values) => _values = values;

    /// <summary>A table as an entity: its class, and its columns in the order the query first uses them.</summary>
    private sealed class Entity(string table, string? schema)
    {
        public string Table { get; } = table;
        public string? Schema { get; } = schema;
        public string Class { get; set; } = Pascal(Singular(CsText.Id(table).TrimStart('@')));
        public Dictionary<string, Column> Columns { get; } = new(StringComparer.OrdinalIgnoreCase);
        public bool SelectsStar { get; set; }
    }

    private sealed class Column(string name)
    {
        public string Name { get; } = name;
        public string? Type { get; set; }
        public string? Why { get; set; }
        public bool Nullable { get; set; }
        public bool Joined { get; set; }
    }

    internal static string Write(SqlServerQueryBreakdown query)
    {
        var writer = new EntityWriter(query.GetMergedParameters());
        var ctes = LinqWriter.Ctes(query);
        var cteNames = ctes.Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var cte in ctes)
        {
            if (cte.Query is not null) writer.Read(cte.Query, cteNames);
        }

        writer.Read(query, cteNames);
        return writer.Text();
    }

    private void Read(SqlServerQueryBreakdown query, HashSet<string> cteNames)
    {
        var model = SqlQueryModel.Read(query.SelectClause.Clause, query.FromClause.Clause, query.WhereClause.Clause,
            query.GroupByClause.Clause, query.HavingClause.Clause, query.OrderByClause.Clause);

        // Each alias to its table's entity; a CTE is a query, not a table, so it has none.
        var scope = new Dictionary<string, Entity?>(StringComparer.OrdinalIgnoreCase);
        foreach (var source in model.Sources)
        {
            Entity? entity = null;
            if (!cteNames.Contains(source.Table))
            {
                if (!_entities.TryGetValue(source.Table, out entity))
                {
                    entity = new Entity(source.Table, source.Schema);
                    _entities[source.Table] = entity;
                }
            }

            scope[source.Alias] = entity;
            scope[source.Table] = entity;
        }

        var aliases = model.Select.Where(s => s.Alias is not null).Select(s => s.Alias!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var only = model.Sources.Count == 1 ? scope[model.Sources[0].Alias] : null;
        var context = new Scope(scope, only, model.Sources.Count == 1, aliases);

        foreach (var source in model.Sources.Where(s => s.On is not null)) Walk(source.On!, context, joined: true);
        foreach (var item in model.Select)
        {
            if (item.Expr is SqlExpr.Star star)
            {
                foreach (var entity in StarEntities(star, context)) entity.SelectsStar = true;
            }
            else
            {
                Walk(item.Expr, context);
            }
        }

        foreach (var e in model.Where.Concat(model.GroupBy).Concat(model.Having)) Walk(e, context);
        foreach (var item in model.OrderBy) Walk(item.Expr, context);
    }

    private sealed record Scope(Dictionary<string, Entity?> Tables, Entity? Only, bool Single, HashSet<string> SelectAliases);

    private static IEnumerable<Entity> StarEntities(SqlExpr.Star star, Scope scope) =>
        star.Qualifier is null
            ? scope.Tables.Values.OfType<Entity>().Distinct()
            : scope.Tables.TryGetValue(star.Qualifier, out var e) && e is not null ? [e] : [];

    /// <summary>The column a reference names, added to its table's entity, or null when it isn't one.</summary>
    private Column? Find(SqlExpr expr, Scope scope)
    {
        if (Unwrap(expr) is not SqlExpr.Column column) return null;
        Entity? entity;
        if (column.Qualifier is not null)
        {
            if (!scope.Tables.TryGetValue(column.Qualifier, out entity)) return null;
        }
        else if (scope.SelectAliases.Contains(column.Name))
        {
            return null;
        }
        else if (scope.Single)
        {
            entity = scope.Only;
        }
        else
        {
            if (!_unplaced.Contains(column.Name, StringComparer.OrdinalIgnoreCase)) _unplaced.Add(column.Name);
            return null;
        }

        if (entity is null) return null;
        if (!entity.Columns.TryGetValue(column.Name, out var found))
        {
            found = new Column(column.Name);
            entity.Columns[column.Name] = found;
        }

        return found;
    }

    private static SqlExpr Unwrap(SqlExpr expr) => expr is SqlExpr.Parens p ? Unwrap(p.Inner) : expr;

    private static void Guess(Column? column, string? type, string why)
    {
        if (column is null || type is null || column.Type is not null) return;
        column.Type = type;
        column.Why = why;
    }

    /// <summary>The C# type a value has: a literal, a parameter, a date function, or a column already typed.</summary>
    private (string Type, string Why)? TypeOf(SqlExpr expr, Scope scope)
    {
        switch (Unwrap(expr))
        {
            case SqlExpr.Number n:
                return n.Value.Contains('.', StringComparison.Ordinal) ? ("decimal", $"compared to {n.Value}") : ("int", $"compared to {n.Value}");
            case SqlExpr.Str s:
                return ("string", $"compared to '{s.Value}'");
            case SqlExpr.Bool:
                return ("bool", "compared to a true or false");
            case SqlExpr.Parameter p:
                var type = ParameterType(p.Name);
                return (type, $"compared to {p.Name}, a {type}");
            case SqlExpr.Call c when Now.Contains(c.Name):
                return ("DateTime", $"compared to {c.Name.ToUpperInvariant()}()");
            case SqlExpr.Column:
                var other = Find(expr, scope);
                return other?.Type is { } known ? (known, $"compared to {other.Name}") : null;
            default:
                return null;
        }
    }

    private string ParameterType(string name)
    {
        if (_values.TryGetValue(name, out var value) && value is not null and not DBNull)
        {
            return value switch
            {
                DateTime or DateTimeOffset => "DateTime",
                int or short or byte => "int",
                long => "long",
                decimal or double or float => "decimal",
                bool => "bool",
                _ => "string",
            };
        }

        return CsText.GuessType(name.TrimStart('@', ':', '$'));
    }

    private void Walk(SqlExpr expr, Scope scope, bool joined = false)
    {
        switch (expr)
        {
            case SqlExpr.Column:
                Find(expr, scope);
                break;
            case SqlExpr.Parens p:
                Walk(p.Inner, scope, joined);
                break;
            case SqlExpr.Binary { Op: "AND" or "OR" } b:
                Walk(b.Left, scope, joined);
                Walk(b.Right, scope, joined);
                break;
            case SqlExpr.Binary b when Comparisons.Contains(b.Op):
                Walk(b.Left, scope, joined);
                Walk(b.Right, scope, joined);
                Compare(b.Left, b.Right, scope, joined);
                Compare(b.Right, b.Left, scope, joined);
                break;
            case SqlExpr.Binary b when Arithmetic.Contains(b.Op):
                Walk(b.Left, scope);
                Walk(b.Right, scope);
                var text = b.Op == "+" && (Unwrap(b.Left) is SqlExpr.Str || Unwrap(b.Right) is SqlExpr.Str);
                Guess(Find(b.Left, scope), text ? "string" : "decimal", text ? "joined to text with +" : "used in arithmetic");
                Guess(Find(b.Right, scope), text ? "string" : "decimal", text ? "joined to text with +" : "used in arithmetic");
                break;
            case SqlExpr.Binary b:
                Walk(b.Left, scope);
                Walk(b.Right, scope);
                break;
            case SqlExpr.Not n:
                Walk(n.Operand, scope);
                break;
            case SqlExpr.Negate n:
                Walk(n.Operand, scope);
                Guess(Find(n.Operand, scope), "decimal", "negated");
                break;
            case SqlExpr.IsNull n:
                Walk(n.Operand, scope);
                if (Find(n.Operand, scope) is { } nullable) nullable.Nullable = true;
                break;
            case SqlExpr.Like l:
                Walk(l.Operand, scope);
                Walk(l.Pattern, scope);
                Guess(Find(l.Operand, scope), "string", "matched with LIKE");
                break;
            case SqlExpr.In i:
                Walk(i.Operand, scope);
                foreach (var item in i.Items) Walk(item, scope);
                if (i.Items.Select(item => TypeOf(item, scope)).FirstOrDefault(t => t is not null) is { } inType)
                {
                    Guess(Find(i.Operand, scope), inType.Type, $"listed with IN ({string.Join(", ", i.Items.Select(x => x.Text))})");
                }

                break;
            case SqlExpr.Between w:
                Walk(w.Operand, scope);
                Walk(w.Low, scope);
                Walk(w.High, scope);
                if ((TypeOf(w.Low, scope) ?? TypeOf(w.High, scope)) is { } range)
                {
                    Guess(Find(w.Operand, scope), range.Type, $"between {w.Low.Text} and {w.High.Text}");
                }

                break;
            case SqlExpr.Call c:
                // DATEADD(day, …): the first argument is a date part, not a column.
                foreach (var argument in DatePart(c) ? c.Arguments.Skip(1) : c.Arguments) Walk(argument, scope);
                Call(c, scope);
                break;
            case SqlExpr.Case c:
                if (c.Subject is not null) Walk(c.Subject, scope);
                foreach (var (when, then) in c.Whens)
                {
                    Walk(when, scope);
                    Walk(then, scope);
                }

                if (c.Else is not null) Walk(c.Else, scope);
                break;
            case SqlExpr.Cast c:
                Walk(c.Operand, scope);
                break;
        }
    }

    private void Compare(SqlExpr column, SqlExpr other, Scope scope, bool joined)
    {
        var found = Find(column, scope);
        if (found is null) return;
        if (joined && Find(other, scope) is { } key)
        {
            found.Joined = true;
            var type = KeyType(found.Name) ?? KeyType(key.Name);
            Guess(found, type, $"joined to {other.Text}");
            return;
        }

        if (TypeOf(other, scope) is { } typed) Guess(found, typed.Type, typed.Why);
    }

    private static string? KeyType(string name) =>
        name.EndsWith("Id", StringComparison.Ordinal) || name.EndsWith("_id", StringComparison.OrdinalIgnoreCase) || name.EndsWith("ID", StringComparison.Ordinal)
            ? "int"
            : null;

    private void Call(SqlExpr.Call call, Scope scope)
    {
        var name = call.Name.ToUpperInvariant();
        var first = call.Arguments.Count > 0 ? call.Arguments[0] : null;
        switch (name)
        {
            case "SUM" or "AVG" when first is not null:
                Guess(Find(first, scope), "decimal", name == "SUM" ? "summed" : "averaged");
                break;
            case "MIN" or "MAX" when first is not null:
                Guess(Find(first, scope), CsText.GuessType(Find(first, scope)?.Name ?? string.Empty), $"{name} of it, typed from its name");
                break;
            case "ISNULL" or "COALESCE" or "NULLIF" or "IFNULL" or "NVL" when first is not null:
                if (Find(first, scope) is { } nullable) nullable.Nullable = true;
                break;
            case "DATEADD" or "DATEPART" or "DATENAME" or "DATEDIFF" or "DATE_TRUNC":
                // The date is the last argument: DATEADD(day, 1, OrderDate), DATE_TRUNC('month', created_at).
                if (call.Arguments.Count > 0) Guess(Find(call.Arguments[^1], scope), "DateTime", $"used in {name}");
                if (name == "DATEDIFF" && call.Arguments.Count == 3) Guess(Find(call.Arguments[1], scope), "DateTime", "used in DATEDIFF");
                break;
            default:
                if (first is not null && DateFunctions.Contains(name)) Guess(Find(first, scope), "DateTime", $"used in {name}");
                else if (first is not null && StringFunctions.Contains(name)) Guess(Find(first, scope), "string", $"used in {name}");
                break;
        }
    }

    // ---- Writing ----

    private string Text()
    {
        var text = new StringBuilder();
        if (_entities.Count == 0)
        {
            return "// The query reads no tables, so there are no entities to write.";
        }

        // Class names unique, as Order for both Orders and dbo.Order would clash.
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entity in _entities.Values)
        {
            var name = entity.Class;
            for (var n = 2; !taken.Add(name); n++) name = entity.Class + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
            entity.Class = name;
        }

        var keyed = _entities.Values.Any(e => KeyOf(e) is not null);
        if (keyed) text.Append("using System.ComponentModel.DataAnnotations;\n");
        text.Append("using System.ComponentModel.DataAnnotations.Schema;\n");
        text.Append("using Microsoft.EntityFrameworkCore;\n\n");
        text.Append("// The tables the query uses, as EF Core entities, with the columns it uses.\n");
        text.Append("// Each class is partial, so your own file can add the rest. Types are guessed.\n");
        if (_unplaced.Count > 0)
        {
            text.Append("// Not placed, as the query doesn't say which table they're in: ").Append(string.Join(", ", _unplaced)).Append('.').Append('\n');
        }

        foreach (var entity in _entities.Values)
        {
            text.Append('\n');
            text.Append(entity.Schema is null
                ? $"[Table({CsText.String(entity.Table)})]\n"
                : $"[Table({CsText.String(entity.Table)}, Schema = {CsText.String(entity.Schema)})]\n");
            text.Append("public partial class ").Append(entity.Class).Append("\n{\n");
            if (entity.SelectsStar)
            {
                text.Append(Indent).Append("// The query selects *, so it names only the columns below; add the rest.\n");
            }

            var key = KeyOf(entity);
            if (key is null)
            {
                text.Append(Indent).Append("// No key in the query: add one, or mark the class [Keyless].\n");
            }

            var lines = new List<string>();
            foreach (var column in entity.Columns.Values.OrderBy(c => c == key ? 0 : 1))
            {
                var (type, why) = column.Type is null
                    ? (CsText.GuessType(column.Name), CsText.GuessType(column.Name) == "string" ? "nothing says otherwise" : "from its name")
                    : (column.Type, column.Why!);
                var id = CsText.Id(column.Name);
                var line = new StringBuilder();
                if (column == key) line.Append(Indent).Append("[Key]\n");
                if (id.TrimStart('@') != column.Name) line.Append(Indent).Append("[Column(").Append(CsText.String(column.Name)).Append(")]\n");
                var nullable = column.Nullable && column != key;
                line.Append(Indent).Append("public ").Append(type).Append(nullable ? "?" : string.Empty).Append(' ').Append(id).Append(" { get; set; }");
                if (type == "string" && !nullable) line.Append(" = \"\";");
                var reasons = nullable ? $"{why}; tested for NULL" : why;
                line.Append(" // guessed: ").Append(reasons);
                lines.Add(line.ToString());
            }

            text.Append(string.Join("\n", lines));
            if (lines.Count > 0) text.Append('\n');
            text.Append("}\n");
        }

        text.Append("\n// db in the LINQ is this context.\n");
        text.Append("public partial class AppDbContext : DbContext\n{\n");
        foreach (var entity in _entities.Values)
        {
            var set = CsText.Id(entity.Table);
            text.Append(Indent).Append("public DbSet<").Append(entity.Class).Append("> ").Append(set)
                .Append(" => Set<").Append(entity.Class).Append(">();\n");
        }

        text.Append('}');
        return text.ToString();
    }

    /// <summary>The key: a column named Id, or the class's name and Id, as OrderId for Order.</summary>
    private static Column? KeyOf(Entity entity) =>
        entity.Columns.Values.FirstOrDefault(c => c.Name.Equals("Id", StringComparison.OrdinalIgnoreCase))
        ?? entity.Columns.Values.FirstOrDefault(c =>
            c.Name.Equals(entity.Class + "Id", StringComparison.OrdinalIgnoreCase)
            || c.Name.Equals(entity.Class + "_id", StringComparison.OrdinalIgnoreCase));

    private static bool DatePart(SqlExpr.Call call) =>
        call.Name.ToUpperInvariant() is "DATEADD" or "DATEPART" or "DATENAME" or "DATEDIFF"
        && call.Arguments.Count > 0 && Unwrap(call.Arguments[0]) is SqlExpr.Column { Qualifier: null };

    /// <summary>A class name starting with a capital letter, as User for users.</summary>
    private static string Pascal(string name) => name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..];

    /// <summary>The singular of a table's name, for its class: Customers is Customer, Categories is Category.</summary>
    internal static string Singular(string name)
    {
        if (name.Length > 3 && name.EndsWith("ies", StringComparison.OrdinalIgnoreCase)) return name[..^3] + (char.IsUpper(name[^1]) ? "Y" : "y");
        if (name.Length > 4 && (name.EndsWith("sses", StringComparison.OrdinalIgnoreCase) || name.EndsWith("xes", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith("ches", StringComparison.OrdinalIgnoreCase) || name.EndsWith("shes", StringComparison.OrdinalIgnoreCase)))
        {
            return name[..^2];
        }

        if (name.Length > 1 && name.EndsWith('s') && !name.EndsWith("ss", StringComparison.OrdinalIgnoreCase) && !name.EndsWith("us", StringComparison.OrdinalIgnoreCase))
        {
            return name[..^1];
        }

        if (name.Length > 1 && name.EndsWith('S') && !name.EndsWith("SS", StringComparison.Ordinal)) return name[..^1];
        return name;
    }
}
