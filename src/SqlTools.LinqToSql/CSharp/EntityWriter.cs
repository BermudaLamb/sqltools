using System.Text;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>
/// Writes the tables a query uses as EF Core entities (#79): a partial class per table with the
/// columns the query uses. Separately (#116), a partial <c>DbContext</c> with a <c>DbSet</c> for each,
/// named as <c>db.</c> uses it in the LINQ, and the relationships the joins suggest. Each type is
/// guessed from how the query uses the column, with a comment saying why.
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

    // What a foreign key ends with: CustomerId, customer_id, CustomerID.
    private static readonly string[] KeySuffixes = ["_id", "Id", "ID"];

    private readonly IReadOnlyDictionary<string, object> _values;
    private readonly Dictionary<string, Entity> _entities = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _unplaced = [];

    // Each column an ON clause compares to a column of another table (#110), in the order met.
    private readonly List<(Column Left, Column Right)> _joins = [];

    // Each relationship as OnModelCreating maps it (#112), in the order the joins come.
    private readonly List<string> _mappings = [];

    // Each relationship Navigate makes, for the LINQ to walk (#122).
    private readonly List<Relationship> _relationships = [];

    private EntityWriter(IReadOnlyDictionary<string, object> values) => _values = values;

    /// <summary>A table as an entity: its class, and its columns in the order the query first uses them.</summary>
    private sealed class Entity(string table, string? schema)
    {
        public string Table { get; } = table;
        public string? Schema { get; } = schema;
        public string Class { get; set; } = ClassName(table);
        public Dictionary<string, Column> Columns { get; } = new(StringComparer.OrdinalIgnoreCase);
        public bool SelectsStar { get; set; }

        /// <summary>Navigation properties and notes about joins, written after the columns.</summary>
        public List<string> Navigations { get; } = [];

        /// <summary>The navigation properties' names, so a second one to the same table gets its own.</summary>
        public HashSet<string> Members { get; } = new(StringComparer.Ordinal);
    }

    private sealed class Column(string name, Entity owner)
    {
        public string Name { get; } = name;
        public Entity Owner { get; } = owner;
        public string? Type { get; set; }
        public string? Why { get; set; }
        public bool Nullable { get; set; }
        public bool Joined { get; set; }
    }

    /// <summary>The entity classes, and the context with their DbSets and relationships (#116).</summary>
    internal readonly record struct Code(string Entities, string DbContext);

    /// <summary>
    /// A relationship the entities declare (#122): the dependent table's foreign key, the principal
    /// table's key, and the principal's collection of dependents, as Customer.Orders.
    /// </summary>
    internal sealed record Relationship(string Dependent, string ForeignKey, string Principal, string Key, string PrincipalClass, string Collection);

    internal static Code Write(SqlServerQueryBreakdown query)
    {
        var writer = Build(query);
        return writer is null
            ? new Code(
                "// The query reads no tables, so there are no entities to write.",
                "// The query reads no tables, so the context has no DbSets to write.")
            : new Code(writer.EntitiesText(), writer.DbContextText());
    }

    /// <summary>The relationships the entities for <paramref name="query"/> declare, named as they name them.</summary>
    internal static IReadOnlyList<Relationship> Relationships(SqlServerQueryBreakdown query) => Build(query)?._relationships ?? [];

    /// <summary>An entity's class name from its table's: Customer for Customers.</summary>
    internal static string ClassName(string table) => Pascal(Singular(CsText.Id(table).TrimStart('@')));

    private static EntityWriter? Build(SqlServerQueryBreakdown query)
    {
        var writer = new EntityWriter(query.GetMergedParameters());
        var ctes = LinqWriter.Ctes(query);
        var cteNames = ctes.Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var cteQuery in ctes.Select(c => c.Query).OfType<SqlServerQueryBreakdown>())
        {
            writer.Read(cteQuery, cteNames);
        }

        writer.Read(query, cteNames);
        if (writer._entities.Count == 0) return null;

        writer.Finish();
        return writer;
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
            if (!cteNames.Contains(source.Table) && !_entities.TryGetValue(source.Table, out entity))
            {
                entity = new Entity(source.Table, source.Schema);
                _entities[source.Table] = entity;
            }

            scope[source.Alias] = entity;
            scope[source.Table] = entity;
        }

        var aliases = model.Select.Where(s => s.Alias is not null).Select(s => s.Alias!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var only = model.Sources.Count == 1 ? scope[model.Sources[0].Alias] : null;
        var context = new Scope(scope, only, model.Sources.Count == 1, aliases);

        foreach (var source in model.Sources.Where(s => s.On is not null)) Walk(source.On!, context, joined: true);
        foreach (var expr in model.Select.Select(item => item.Expr))
        {
            if (expr is SqlExpr.Star star)
            {
                foreach (var entity in StarEntities(star, context)) entity.SelectsStar = true;
            }
            else
            {
                Walk(expr, context);
            }
        }

        foreach (var e in model.Where.Concat(model.GroupBy).Concat(model.Having)) Walk(e, context);
        foreach (var item in model.OrderBy) Walk(item.Expr, context);
    }

    private sealed record Scope(Dictionary<string, Entity?> Tables, Entity? Only, bool Single, HashSet<string> SelectAliases);

    private static IEnumerable<Entity> StarEntities(SqlExpr.Star star, Scope scope)
    {
        if (star.Qualifier is null) return scope.Tables.Values.OfType<Entity>().Distinct();
        return scope.Tables.TryGetValue(star.Qualifier, out var e) && e is not null ? [e] : [];
    }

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
            found = new Column(column.Name, entity);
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
                WalkArithmetic(b, scope);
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
                WalkIn(i, scope);
                break;
            case SqlExpr.Between w:
                WalkBetween(w, scope);
                break;
            case SqlExpr.Call c:
                // DATEADD(day, …): the first argument is a date part, not a column.
                foreach (var argument in DatePart(c) ? c.Arguments.Skip(1) : c.Arguments) Walk(argument, scope);
                Call(c, scope);
                break;
            case SqlExpr.Case c:
                WalkCase(c, scope);
                break;
            case SqlExpr.Cast c:
                Walk(c.Operand, scope);
                break;
        }
    }

    /// <summary>a + b: text if either side is a string literal, otherwise numbers.</summary>
    private void WalkArithmetic(SqlExpr.Binary b, Scope scope)
    {
        Walk(b.Left, scope);
        Walk(b.Right, scope);
        var text = b.Op == "+" && (Unwrap(b.Left) is SqlExpr.Str || Unwrap(b.Right) is SqlExpr.Str);
        var (type, why) = text ? ("string", "joined to text with +") : ("decimal", "used in arithmetic");
        Guess(Find(b.Left, scope), type, why);
        Guess(Find(b.Right, scope), type, why);
    }

    /// <summary>x IN (…): x is typed like the first item whose type is known.</summary>
    private void WalkIn(SqlExpr.In i, Scope scope)
    {
        Walk(i.Operand, scope);
        foreach (var item in i.Items) Walk(item, scope);
        if (i.Items.Select(item => TypeOf(item, scope)).FirstOrDefault(t => t is not null) is { } inType)
        {
            Guess(Find(i.Operand, scope), inType.Type, $"listed with IN ({string.Join(", ", i.Items.Select(x => x.Text))})");
        }
    }

    /// <summary>x BETWEEN low AND high: x is typed like either bound.</summary>
    private void WalkBetween(SqlExpr.Between w, Scope scope)
    {
        Walk(w.Operand, scope);
        Walk(w.Low, scope);
        Walk(w.High, scope);
        if ((TypeOf(w.Low, scope) ?? TypeOf(w.High, scope)) is { } range)
        {
            Guess(Find(w.Operand, scope), range.Type, $"between {w.Low.Text} and {w.High.Text}");
        }
    }

    private void WalkCase(SqlExpr.Case c, Scope scope)
    {
        if (c.Subject is not null) Walk(c.Subject, scope);
        foreach (var (when, then) in c.Whens)
        {
            Walk(when, scope);
            Walk(then, scope);
        }

        if (c.Else is not null) Walk(c.Else, scope);
    }

    private void Compare(SqlExpr column, SqlExpr other, Scope scope, bool joined)
    {
        var found = Find(column, scope);
        if (found is null) return;
        if (joined && Find(other, scope) is { } key)
        {
            found.Joined = true;
            if (key != found) _joins.Add((found, key));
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
                DateArguments(call, name, scope);
                break;
            default:
                if (first is not null && FunctionType(name) is { } type) Guess(Find(first, scope), type, $"used in {name}");
                break;
        }
    }

    /// <summary>The date is the last argument: DATEADD(day, 1, OrderDate), DATE_TRUNC('month', created_at).</summary>
    private void DateArguments(SqlExpr.Call call, string name, Scope scope)
    {
        if (call.Arguments.Count > 0) Guess(Find(call.Arguments[^1], scope), "DateTime", $"used in {name}");
        if (name == "DATEDIFF" && call.Arguments.Count == 3) Guess(Find(call.Arguments[1], scope), "DateTime", "used in DATEDIFF");
    }

    /// <summary>The type a date or text function's first argument has: YEAR(x) a date, UPPER(x) text.</summary>
    private static string? FunctionType(string name)
    {
        if (DateFunctions.Contains(name)) return "DateTime";
        return StringFunctions.Contains(name) ? "string" : null;
    }

    // ---- Writing ----

    /// <summary>Gives each class a unique name, then relates the entities the joins connect.</summary>
    private void Finish()
    {
        // Class names unique, as Order for both Orders and dbo.Order would clash.
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entity in _entities.Values)
        {
            var name = entity.Class;
            for (var n = 2; !taken.Add(name); n++) name = entity.Class + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
            entity.Class = name;
        }

        Relate();
    }

    private string EntitiesText()
    {
        var text = new StringBuilder();
        var keyed = _entities.Values.Any(e => KeyOf(e) is not null);
        if (keyed) text.Append("using System.ComponentModel.DataAnnotations;\n");
        text.Append("using System.ComponentModel.DataAnnotations.Schema;\n\n");
        text.Append("// The tables the query uses, as EF Core entities, with the columns it uses.\n");
        text.Append("// Each class is partial, so your own file can add the rest. Types are guessed.\n");
        if (_unplaced.Count > 0)
        {
            text.Append("// Not placed, as the query doesn't say which table they're in: ").Append(string.Join(", ", _unplaced)).Append('.').Append('\n');
        }

        foreach (var entity in _entities.Values) WriteEntity(text, entity);
        return text.ToString().TrimEnd('\n');
    }

    private string DbContextText()
    {
        var text = new StringBuilder();
        text.Append("using Microsoft.EntityFrameworkCore;\n\n");
        text.Append("// db in the LINQ is this context, with a DbSet for each of the query's entities.\n");
        text.Append("public partial class AppDbContext : DbContext\n{\n");
        foreach (var entity in _entities.Values)
        {
            var set = CsText.Id(entity.Table);
            text.Append(Indent).Append("public DbSet<").Append(entity.Class).Append("> ").Append(set)
                .Append(" => Set<").Append(entity.Class).Append(">();\n");
        }

        if (_mappings.Count > 0)
        {
            text.Append('\n')
                .Append(Indent).Append("protected override void OnModelCreating(ModelBuilder modelBuilder)\n")
                .Append(Indent).Append("{\n")
                .Append(Indent).Append(Indent).Append("// The relationships the joins suggest; the entities' navigations say the same.\n")
                .Append(string.Join("\n\n", _mappings)).Append('\n')
                .Append(Indent).Append("}\n");
        }

        text.Append('}');
        return text.ToString();
    }

    /// <summary>One entity's class: its [Table], its columns with the key first, then its navigations.</summary>
    private static void WriteEntity(StringBuilder text, Entity entity)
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

        var lines = entity.Columns.Values.OrderBy(c => c == key ? 0 : 1).Select(c => ColumnLine(c, c == key)).ToList();
        foreach (var line in lines) text.Append(line).Append('\n');
        if (entity.Navigations.Count > 0)
        {
            if (lines.Count > 0) text.Append('\n');
            foreach (var navigation in entity.Navigations) text.Append(navigation).Append('\n');
        }

        text.Append("}\n");
    }

    /// <summary>A column's property, with its attributes and why its type was guessed.</summary>
    private static string ColumnLine(Column column, bool isKey)
    {
        var (type, why) = column.Type is null ? GuessedFromName(column.Name) : (column.Type, column.Why!);
        var id = CsText.Id(column.Name);
        var line = new StringBuilder();
        if (isKey) line.Append(Indent).Append("[Key]\n");
        if (id.TrimStart('@') != column.Name) line.Append(Indent).Append("[Column(").Append(CsText.String(column.Name)).Append(")]\n");
        var nullable = column.Nullable && !isKey;
        line.Append(Indent).Append("public ").Append(type).Append(nullable ? "?" : string.Empty).Append(' ').Append(id).Append(" { get; set; }");
        if (type == "string" && !nullable) line.Append(" = \"\";");
        line.Append(" // guessed: ").Append(why);
        if (nullable) line.Append("; tested for NULL");
        return line.ToString();
    }

    /// <summary>A type from the column's name alone, when nothing in the query says more.</summary>
    private static (string Type, string Why) GuessedFromName(string name)
    {
        var type = CsText.GuessType(name);
        return (type, type == "string" ? "nothing says otherwise" : "from its name");
    }

    /// <summary>
    /// The relationships the joins suggest (#110). A join from a column to another table's key makes
    /// the column a foreign key: a reference on its side, a collection on the key's side.
    /// </summary>
    private void Relate()
    {
        // Compare records each join both ways round, and a query may repeat one: each pair once.
        var seen = new HashSet<(Column, Column)>();
        foreach (var (left, right) in _joins)
        {
            if (!seen.Add((left, right)) || !seen.Add((right, left))) continue;
            var leftKey = KeyOf(left.Owner) == left;
            var rightKey = KeyOf(right.Owner) == right;
            if (leftKey == rightKey)
            {
                Note(left, right, leftKey);
                Note(right, left, leftKey);
            }
            else if (rightKey)
            {
                Navigate(left, right.Owner);
            }
            else
            {
                Navigate(right, left.Owner);
            }
        }
    }

    /// <summary>A join the query can't turn into a navigation: key to key, or neither a key.</summary>
    private static void Note(Column column, Column other, bool keys)
    {
        var why = keys
            ? "both keys, so perhaps one-to-one; add the navigation you want"
            : "neither is a key, so no navigation is guessed";
        column.Owner.Navigations.Add($"{Indent}// {column.Name} is joined to {other.Owner.Class}.{other.Name}: {why}.");
    }

    /// <summary>A reference from the foreign key's entity, and the collection back from the key's.</summary>
    private void Navigate(Column foreignKey, Entity principal)
    {
        var dependent = foreignKey.Owner;
        var key = KeyOf(principal)!;
        var reference = Unique(dependent, NavigationName(foreignKey.Name, principal.Class));
        var nullable = foreignKey.Nullable;
        dependent.Navigations.Add(
            $"{Indent}[ForeignKey(nameof({CsText.Id(foreignKey.Name)}))]\n"
            + $"{Indent}public {principal.Class}{(nullable ? "?" : "")} {reference} {{ get; set; }}{(nullable ? "" : " = null!;")}"
            + $" // guessed: {foreignKey.Name} is joined to {principal.Class}.{key.Name}");

        // Customer.Orders for Order.Customer; Customer.BillToCustomerOrders for Order.BillToCustomer.
        var collection = Unique(principal, reference == principal.Class ? Plural(dependent.Class) : reference + Plural(dependent.Class));
        principal.Navigations.Add(
            $"{Indent}[InverseProperty(nameof({dependent.Class}.{reference}))]\n"
            + $"{Indent}public List<{dependent.Class}> {collection} {{ get; set; }} = [];"
            + $" // guessed: {dependent.Class}.{foreignKey.Name} is joined to {key.Name}");
        _relationships.Add(new Relationship(dependent.Table, foreignKey.Name, principal.Table, key.Name, principal.Class, collection));

        // #112: the same relationship in the DbContext, for projects that configure it there.
        var d = Lambda(dependent.Class);
        var p = Lambda(principal.Class);
        var mapping = new StringBuilder()
            .Append(Indent).Append(Indent).Append("modelBuilder.Entity<").Append(dependent.Class).Append(">()\n")
            .Append(Indent).Append(Indent).Append(Indent).Append($".HasOne({d} => {d}.{reference})\n")
            .Append(Indent).Append(Indent).Append(Indent).Append($".WithMany({p} => {p}.{collection})\n")
            .Append(Indent).Append(Indent).Append(Indent).Append($".HasForeignKey({d} => {d}.{CsText.Id(foreignKey.Name)})");
        if (nullable) mapping.Append('\n').Append(Indent).Append(Indent).Append(Indent).Append(".IsRequired(false)");
        _mappings.Add(mapping.Append(';').ToString());
    }

    /// <summary>A lambda's parameter: the class's first letter, as o for Order.</summary>
    private static string Lambda(string className) => className.TrimStart('@')[..1].ToLowerInvariant();

    /// <summary>The reference's name: the foreign key without its Id, as Customer for CustomerId.</summary>
    private static string NavigationName(string foreignKey, string principalClass)
    {
        foreach (var suffix in KeySuffixes)
        {
            if (foreignKey.Length > suffix.Length && foreignKey.EndsWith(suffix, StringComparison.Ordinal))
            {
                return Pascal(CsText.Id(foreignKey[..^suffix.Length]).TrimStart('@'));
            }
        }

        return principalClass;
    }

    /// <summary>A member name not already used by the entity's columns, navigations or class.</summary>
    private static string Unique(Entity entity, string name)
    {
        bool Taken(string candidate) =>
            candidate == entity.Class
            || entity.Members.Contains(candidate)
            || entity.Columns.Values.Any(c => CsText.Id(c.Name).TrimStart('@') == candidate);

        var unique = name;
        for (var n = 2; Taken(unique); n++) unique = name + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        entity.Members.Add(unique);
        return unique;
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

    /// <summary>A collection's name from a class name: Orders, Categories, Addresses.</summary>
    internal static string Plural(string name)
    {
        if (name.Length > 1 && name.EndsWith('y') && !"aeiou".Contains(name[^2], StringComparison.OrdinalIgnoreCase)) return name[..^1] + "ies";
        if (name.EndsWith('s') || name.EndsWith('x') || name.EndsWith("ch", StringComparison.Ordinal) || name.EndsWith("sh", StringComparison.Ordinal))
        {
            return name + "es";
        }

        return name + "s";
    }
}
