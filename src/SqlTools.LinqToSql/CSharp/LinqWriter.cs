using System.Text;
using BigQueryBreakdown = SqlTools.Breakdowns.BigQuery.QueryBreakdown;
using MySqlBreakdown = SqlTools.Breakdowns.MySql.QueryBreakdown;
using RedshiftBreakdown = SqlTools.Breakdowns.Redshift.QueryBreakdown;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>
/// Writes a breakdown's query as LINQ to SQL in C# (#68), from its clauses: the tables, joins,
/// conditions, grouping, columns and order. What LINQ can't express is left out with a
/// <c>// Not in LINQ:</c> comment saying what and why.
/// </summary>
internal sealed class LinqWriter
{
    private const string Indent = "    ";

    private readonly LinqSyntax _syntax;
    private readonly IReadOnlyDictionary<string, object> _values;
    private readonly List<string> _notes = [];
    private readonly Dictionary<string, (string Variable, string Sql)> _parameters = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _ctes = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _variables = new(StringComparer.Ordinal) { "db" };

    // The relationships the entities declare, so a join can walk a navigation (#122).
    private readonly IReadOnlyList<EntityWriter.Relationship> _relationships;

    private LinqWriter(LinqSyntax syntax, IReadOnlyDictionary<string, object> values, IReadOnlyList<EntityWriter.Relationship> relationships)
    {
        _syntax = syntax;
        _values = values;
        _relationships = relationships;
    }

    internal static LinqCode Write(SqlServerQueryBreakdown query, LinqSyntax syntax, LinqJoins joins, List<string> notInLinq)
    {
        // #122: with no relationships to walk, every join is written by its keys.
        var relationships = joins == LinqJoins.Navigation ? EntityWriter.Relationships(query) : [];
        var writer = new LinqWriter(syntax, query.GetMergedParameters(), relationships);
        var blocks = new List<string>();
        foreach (var cte in Ctes(query))
        {
            blocks.Add(writer.WriteCte(cte));
        }

        writer._notes.AddRange(notInLinq);
        blocks.Add(writer.Statement("query", query, null, [.. notInLinq]));
        return new LinqCode(writer.Header() + string.Join("\n\n", blocks), syntax, writer._notes);
    }

    /// <summary>A CTE made ready to write: its query, or its anchor and the SQL of its recursive part.</summary>
    internal sealed record Cte(string Name, IReadOnlyList<string>? Columns, SqlServerQueryBreakdown? Query, string? RecursiveSql, string Text);

    /// <summary>
    /// The query's CTEs: those in a parsed query's WITH text, then those added in code.
    /// </summary>
    internal static List<Cte> Ctes(SqlServerQueryBreakdown query)
    {
        return CteText.Split(query.GetWithClauseValue(), Mask(query)).Select(c => new Cte(
            c.Name,
            c.Columns,
            SqlServerQueryBreakdown.TryParse(c.Anchor ?? c.Body, out var parsed, out _) ? StandardQuery.WithSetOperations(parsed) : null,
            c.Recursive,
            c.Body)).Concat(query.AddedWithClauses.Select(FromClause)).ToList();
    }

    // #178, #181, #182: MySQL's, BigQuery's and Redshift's own strings and comments are blanked before their WITH text is split.
    private static Func<string, string>? Mask(SqlServerQueryBreakdown query) => query switch
    {
        MySqlBreakdown => MySqlSource.Mask,
        BigQueryBreakdown => BigQuerySource.Mask,
        RedshiftBreakdown => RedshiftSource.Mask,
        _ => null,
    };

    private static Cte FromClause(SqlTools.SqlBreakdown.Classes.IWithClause w)
    {
        var query = w.Query as SqlServerQueryBreakdown;
        var recursive = w.IsRecursive && w.RecursiveQuery is SqlServerQueryBreakdown r ? r.GetSql(includeSetupFinish: false).Trim() : null;
        var text = query?.GetSql(includeSetupFinish: false).Trim() ?? w.Clause ?? string.Empty;

        // #219: a UNION in it goes after its last clause, where the writer finds it.
        var anchor = query is null ? null : StandardQuery.WithSetOperations(query);
        if (recursive is not null) text += "\nUNION ALL\n" + recursive;
        return new Cte(w.TableName, w.ColumnList, anchor, recursive, text);
    }

    private string Header()
    {
        var text = new StringBuilder();
        var syntax = _syntax == LinqSyntax.Query ? "query syntax" : "method syntax";
        text.Append("// The query as LINQ to SQL, in ").Append(syntax).Append(_notes.Count > 0 ? ", as far as LINQ goes" : string.Empty)
            .Append(". Tables and columns are as in the SQL;\n")
            .Append("// db stands for your DbContext or DataContext.\n");
        foreach (var (name, (variable, sql)) in _parameters)
        {
            _ = name;
            var value = Lookup(sql);
            text.Append(CsText.Value(value) is { } literal
                ? $"var {variable} = {literal};\n"
                : $"{CsText.GuessType(variable)} {variable} = default; // {sql}: give it its value.\n");
        }

        return text.Append('\n').ToString();
    }

    private object? Lookup(string sql)
    {
        foreach (var (key, value) in _values)
        {
            if (string.Equals(key.TrimStart('@', ':', '$'), sql.TrimStart('@', ':', '$'), StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        return null;
    }

    private string Parameter(string sql)
    {
        var bare = sql.TrimStart('@', ':', '$');
        if (!_parameters.TryGetValue(bare, out var known))
        {
            var variable = CsText.Variable(bare);
            while (_variables.Contains(variable)) variable += "Value";
            _variables.Add(variable);
            known = (variable, sql);
            _parameters[bare] = known;
        }

        return known.Variable;
    }

    private string WriteCte(Cte cte)
    {
        var variable = CsText.Variable(cte.Name);
        while (_variables.Contains(variable)) variable += "Rows";
        _variables.Add(variable);

        string block;
        if (cte.Query is { } anchor)
        {
            var notes = new List<string>();
            if (cte.RecursiveSql is not null)
            {
                var note = $"the CTE {cte.Name} is recursive: it reads back from itself, which LINQ can't. Its first part is below.";
                _notes.Add(note);
                notes.Add(note);
            }

            block = Statement(variable, anchor, cte.Columns, notes);
            if (cte.RecursiveSql is { } recursive)
            {
                block += "\n// Not in LINQ:\n//     UNION ALL\n" + string.Join("\n", CsText.Dedent(recursive).Select(l => "//     " + l));
            }
        }
        else
        {
            var note = $"the CTE {cte.Name} couldn't be read";
            _notes.Add(note);
            block = $"// Not in LINQ: {note}:\n" + string.Join("\n", CsText.Dedent(cte.Text).Select(l => "//     " + l));
        }

        // Later queries read the CTE from its variable.
        _ctes[cte.Name] = variable;
        return block;
    }

    /// <summary>One query as <c>var name = …;</c>, after its "Not in LINQ" comments.</summary>
    private string Statement(string variable, SqlServerQueryBreakdown query, IReadOnlyList<string>? columns, List<string> notes)
    {
        var model = SqlQueryModel.Read(query);
        notes.AddRange(model.Notes);
        _notes.AddRange(model.Notes);

        string? body = null;
        if (model.Sources.Count > 0 && model.Sources[0].Kind == JoinKind.First)
        {
            var plan = new Plan(this, model, columns, notes);
            body = _syntax == LinqSyntax.Query ? plan.QuerySyntax() : plan.MethodSyntax();
        }
        else
        {
            const string none = "the query has no table LINQ can read, so there's no LINQ for it";
            notes.Add(none);
            _notes.Add(none);
        }

        var text = new StringBuilder();
        foreach (var note in notes.Distinct())
        {
            text.Append("// Not in LINQ: ").Append(note).Append('\n');
        }

        if (body is not null)
        {
            text.Append("var ").Append(variable).Append(" =").Append(body).Append(';');
        }

        return text.ToString().TrimEnd('\n');
    }

    /// <summary>A query's parts made ready to write: the joins' keys, the group, the columns and the order.</summary>
    private sealed class Plan
    {
        private readonly LinqWriter _writer;
        private readonly SqlQueryModel _model;
        private readonly IReadOnlyList<string>? _columns;
        private readonly List<string> _notes;
        private readonly List<SqlSelectItem> _select;
        private readonly List<SqlOrderItem> _order;
        private readonly bool _grouped;
        private readonly string _g;
        private readonly string _x;

        public Plan(LinqWriter writer, SqlQueryModel model, IReadOnlyList<string>? columns, List<string> notes)
        {
            _writer = writer;
            _model = model;
            _columns = columns;
            _notes = notes;
            var aliases = model.Sources.Select(s => s.Range).ToHashSet(StringComparer.Ordinal);
            _g = aliases.Contains("g") ? "grp" : "g";
            _x = aliases.Contains("x") ? "row" : "x";
            _select = model.Select;
            _order = model.OrderBy.Select(Resolve).ToList();
            _grouped = model.GroupBy.Count > 0 || _select.Any(s => CsExpr.HasAggregate(s.Expr))
                || model.Having.Count > 0 || _order.Any(o => CsExpr.HasAggregate(o.Expr));
        }

        private void Note(string note)
        {
            _notes.Add(note);
            _writer._notes.Add(note);
        }

        // ORDER BY Revenue, or ORDER BY 2: the SELECT's column of that name or place.
        private SqlOrderItem Resolve(SqlOrderItem item)
        {
            if (item.Expr is SqlExpr.Column { Qualifier: null } column
                && _select.FirstOrDefault(s => string.Equals(s.Alias, column.Name, StringComparison.OrdinalIgnoreCase)) is { } named)
            {
                return item with { Expr = named.Expr };
            }

            if (item.Expr is SqlExpr.Number { Value: var n } && int.TryParse(n, out var place) && place >= 1 && place <= _select.Count)
            {
                return item with { Expr = _select[place - 1].Expr };
            }

            return item;
        }

        private string Source(SqlSource source, List<SqlExpr> filters, RowScope scope)
        {
            var table = _writer._ctes.TryGetValue(source.Table, out var cte) ? cte : $"db.{CsText.Id(source.Table)}";
            return Filtered(table, source, filters, scope);
        }

        // The rows of a table or navigation that pass the ON's filters on that table.
        private string Filtered(string table, SqlSource source, List<SqlExpr> filters, RowScope scope)
        {
            if (filters.Count == 0)
            {
                return table;
            }

            var alias = source.Range;
            var own = new RowScope { Default = alias, Missing = scope.Missing };
            own.Rows[source.Alias] = alias;
            return $"{table}.Where({alias} => {And(filters, own)})";
        }

        /// <summary>
        /// The navigation a join walks (#122): the earlier table's collection of this one, as c.Orders
        /// for Orders joined on its CustomerId to Customers' key. Only when the entities declare it and
        /// "Edit as C#" reads it back as this join: on Customer + Id, the name EF's convention gives.
        /// </summary>
        private (string Principal, string Collection)? Navigation(SqlSource source, List<(SqlExpr Left, SqlExpr Right)> keys)
        {
            if (keys.Count != 1 || keys[0].Left is not SqlExpr.Column key || keys[0].Right is not SqlExpr.Column foreignKey)
            {
                return null;
            }

            static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
            var principalAlias = key.Qualifier ?? _model.Sources[0].Alias;
            var principal = _model.Sources.Find(s => Same(s.Alias, principalAlias));
            if (principal is null || _writer._ctes.ContainsKey(principal.Table) || _writer._ctes.ContainsKey(source.Table))
            {
                return null;
            }

            var relationship = _writer._relationships.FirstOrDefault(r =>
                Same(r.Dependent, source.Table) && Same(r.ForeignKey, foreignKey.Name) && Same(r.Principal, principal.Table) && Same(r.Key, key.Name));
            var conventional = relationship?.PrincipalClass + "Id";
            return relationship is not null && relationship.Collection == CsText.Id(source.Table)
                && Same(foreignKey.Name, conventional) && Same(key.Name, conventional)
                ? (principal.Alias, relationship.Collection)
                : null;
        }

        private void LeftOnNote(SqlSource source, List<SqlExpr> rest)
        {
            if (rest.Count > 0)
            {
                Note($"{source.Text}: ON {string.Join(" AND ", rest.Select(r => r.Text))} (a LEFT JOIN's ON can only match keys and filter its own table)");
            }
        }

        /// <summary>Splits a join's ON into key pairs (earlier table, this table), filters on this table, and the rest.</summary>
        private (List<(SqlExpr Left, SqlExpr Right)> Keys, List<SqlExpr> Filters, List<SqlExpr> Others) Join(SqlSource source, IReadOnlyCollection<string> earlier)
        {
            var keys = new List<(SqlExpr, SqlExpr)>();
            var filters = new List<SqlExpr>();
            var rest = new List<SqlExpr>();
            var first = _model.Sources[0].Alias;
            bool Only(SqlExpr e, Func<string, bool> test)
            {
                var qualifiers = CsExpr.Qualifiers(e).Select(q => q ?? first).ToList();
                return qualifiers.Count > 0 && qualifiers.All(test);
            }

            bool Mine(string q) => string.Equals(q, source.Alias, StringComparison.OrdinalIgnoreCase);
            bool Before(string q) => earlier.Contains(q, StringComparer.OrdinalIgnoreCase);

            foreach (var part in SqlQueryModel.Conjuncts(source.On))
            {
                if (part is SqlExpr.Binary { Op: "=" } equal)
                {
                    if (Only(equal.Left, Before) && Only(equal.Right, Mine))
                    {
                        keys.Add((equal.Left, equal.Right));
                        continue;
                    }

                    if (Only(equal.Right, Before) && Only(equal.Left, Mine))
                    {
                        keys.Add((equal.Right, equal.Left));
                        continue;
                    }
                }

                if (Only(part, Mine) && !CsExpr.HasAggregate(part))
                {
                    filters.Add(part);
                    continue;
                }

                rest.Add(part);
            }

            return (keys, filters, rest);
        }

        private string And(IEnumerable<SqlExpr> parts, RowScope rows, GroupScope? group = null) =>
            string.Join(" && ", parts.Select(p => WriteExpr(p, rows, group, wrapOr: true)));

        private string WriteExpr(SqlExpr expr, RowScope rows, GroupScope? group, bool wrapOr = false)
        {
            var text = new CsExpr(rows, group, _writer.Parameter).Write(expr);
            return wrapOr && expr is SqlExpr.Binary { Op: "OR" } ? $"({text})" : text;
        }

        /// <summary>Writes each part; those that can't be are noted and left out.</summary>
        private List<string> Each(IEnumerable<SqlExpr> parts, string clause, Func<SqlExpr, string> write)
        {
            var written = new List<string>();
            foreach (var part in parts)
            {
                try
                {
                    written.Add(write(part));
                }
                catch (NotInLinqException ex)
                {
                    Note($"{clause} {part.Text} ({ex.Message})");
                }
            }

            return written;
        }

        private static string Key(IReadOnlyList<(string Name, string Value)> parts) =>
            parts.Count == 1 ? parts[0].Value : Anonymous(parts.Select(p => Member(p.Name, p.Value)).ToList(), Indent, inline: true);

        private static string Member(string name, string value) =>
            value == name || value.EndsWith("." + name, StringComparison.Ordinal) ? value : $"{name} = {value}";

        /// <summary><c>new { a, b }</c> on one line when it's short, else a member a line.</summary>
        private static string Anonymous(IReadOnlyList<string> members, string indent, bool inline = false)
        {
            var oneLine = members.Count == 0 ? "new { }" : $"new {{ {string.Join(", ", members)} }}";
            if (inline || (oneLine.Length <= 60 && members.Count <= 3))
            {
                return oneLine;
            }

            var text = new StringBuilder("new\n").Append(indent).Append("{\n");
            foreach (var member in members)
            {
                text.Append(indent).Append(Indent).Append(member).Append(",\n");
            }

            return text.Append(indent).Append('}').ToString();
        }

        /// <summary>The names of the SELECT's columns in C#, unique, from the SQL's names, the CTE's column list, or the columns'.</summary>
        private List<string> Names()
        {
            var names = new List<string>();
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < _select.Count; i++)
            {
                var item = _select[i];
                var ownName = item.Alias ?? (item.Expr is SqlExpr.Column c ? c.Name : $"Column{i + 1}");
                var name = _columns is { } list && i < list.Count ? list[i] : ownName;
                var id = CsText.Id(name);
                var unique = id;
                for (var n = 2; !used.Add(unique); n++) unique = id + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
                names.Add(unique);
            }

            return names;
        }

        /// <summary>The SELECT as C#: a whole row, or new { … } of its columns. Null for the row as it is.</summary>
        private string? Projection(RowScope rows, GroupScope? group, string indent, out bool identity)
        {
            identity = false;
            var stars = _select.Where(s => s.Expr is SqlExpr.Star).ToList();
            if (_select.Count == 1 && stars.Count == 1)
            {
                return StarOnly((SqlExpr.Star)stars[0].Expr, rows, group, indent, out identity);
            }

            var names = Names();
            var members = new List<string>();
            for (var i = 0; i < _select.Count; i++)
            {
                var item = _select[i];
                if (item.Expr is SqlExpr.Star star)
                {
                    AddStarMembers(star, rows, group, members);
                    continue;
                }

                try
                {
                    members.Add(Member(names[i], WriteExpr(item.Expr, rows, group)));
                }
                catch (NotInLinqException ex)
                {
                    Note($"SELECT {item.Expr.Text}{(item.Alias is null ? string.Empty : " AS " + item.Alias)} ({ex.Message})");
                }
            }

            return Anonymous(members, indent);
        }

        // SELECT * or SELECT t.* on its own: the row itself when there's one source, otherwise every row.
        private string StarOnly(SqlExpr.Star star, RowScope rows, GroupScope? group, string indent, out bool identity)
        {
            identity = false;
            if (group is not null)
            {
                Note("SELECT * of a group (choose the columns to select)");
                return $"{group.Name}.Key";
            }

            if (star.Qualifier is { } q && rows.Rows.TryGetValue(q, out var row))
            {
                identity = _model.Sources.Count == 1;
                return row;
            }

            if (_model.Sources.Count == 1)
            {
                identity = true;
                return rows.Rows.Values.First();
            }

            return Anonymous(rows.Rows.Values.ToList(), indent);
        }

        // A * or t.* among other columns: every row, or that one row, as members.
        private void AddStarMembers(SqlExpr.Star star, RowScope rows, GroupScope? group, List<string> members)
        {
            if (group is not null)
            {
                Note($"SELECT {star.Text} of a group (choose the columns to select)");
                return;
            }

            if (star.Qualifier is null)
            {
                members.AddRange(rows.Rows.Values);
            }
            else if (rows.Rows.TryGetValue(star.Qualifier, out var row))
            {
                members.Add(row);
            }
        }

        /// <summary>The group: its key, and the scope for writing with it.</summary>
        private (string Key, GroupScope Scope) Group(RowScope rows, string element, RowScope elementRows)
        {
            var keys = new List<(SqlExpr Expr, string Name, string Value)>();
            var used = new HashSet<string>(StringComparer.Ordinal);
            var i = 0;
            foreach (var expr in _model.GroupBy)
            {
                i++;
                try
                {
                    var value = WriteExpr(expr, rows, null);
                    var name = CsText.Id(expr is SqlExpr.Column c ? c.Name : $"Key{i}");
                    if (!used.Add(name))
                    {
                        name = CsText.Id(expr is SqlExpr.Column { Qualifier: { } q } cq ? q + cq.Name : $"Key{i}");
                        used.Add(name);
                    }

                    keys.Add((expr, name, value));
                }
                catch (NotInLinqException ex)
                {
                    Note($"GROUP BY {expr.Text} ({ex.Message})");
                }
            }

            var key = keys.Count == 0 ? "1" : Key(keys.Select(k => (k.Name, k.Value)).ToList());
            var paths = new List<(SqlExpr Expr, string Path)>();
            foreach (var k in keys)
            {
                paths.Add((k.Expr, keys.Count == 1 ? $"{_g}.Key" : $"{_g}.Key.{k.Name}"));
            }

            return (key, new GroupScope { Name = _g, Keys = paths, Element = element, ElementRows = elementRows });
        }

        private (string Expression, bool Descending)? Order(SqlOrderItem item, RowScope rows, GroupScope? group)
        {
            try
            {
                return (WriteExpr(item.Expr, rows, group), item.Descending);
            }
            catch (NotInLinqException ex)
            {
                Note($"ORDER BY {item.Expr.Text} ({ex.Message})");
                return null;
            }
        }

        private List<string> Tail()
        {
            var tail = new List<string>();
            if (_model.Distinct) tail.Add(".Distinct()");
            foreach (var (name, expr) in new[] { ("Skip", _model.Skip), ("Take", _model.Take) })
            {
                if (expr is null) continue;
                try
                {
                    tail.Add($".{name}({WriteExpr(expr, new RowScope(), null)})");
                }
                catch (NotInLinqException ex)
                {
                    Note($"{name} {expr.Text} ({ex.Message})");
                }
            }

            if (_model.Skip is not null && _order.Count == 0)
            {
                Note("OFFSET needs an ORDER BY for Skip to page in order");
            }

            return tail;
        }

        // ---- Query syntax ----

        public string QuerySyntax()
        {
            var rows = new RowScope { Missing = _model.Missing };
            var lines = new List<string>();
            var where = new List<SqlExpr>();
            var first = _model.Sources[0];
            rows.Default = first.Range;
            var earlier = new List<string>();
            foreach (var source in _model.Sources)
            {
                if (!AddQuerySource(source, rows, lines, where, earlier))
                {
                    continue;
                }

                rows.Rows[source.Alias] = source.Range;
                earlier.Add(source.Alias);
            }

            where.AddRange(_model.Where);
            var conditions = Each(where, "WHERE", p => WriteExpr(p, rows, null, wrapOr: true));
            if (conditions.Count > 0)
            {
                lines.Add("where " + string.Join("\n" + Indent + Indent + "&& ", conditions));
            }

            GroupScope? scope = null;
            if (_grouped)
            {
                // The group's rows: one table's, when the aggregates read only that one.
                var used = _select.Select(s => s.Expr).Concat(_model.Having).Concat(_order.Select(o => o.Expr))
                    .SelectMany(CsExpr.Descendants).OfType<SqlExpr.Call>().Where(CsExpr.HasAggregate)
                    .SelectMany(c => c.Arguments).SelectMany(CsExpr.Qualifiers).Select(q => q ?? first.Alias)
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                var (element, elementRows) = GroupElement(rows, used);
                var parameter = element.StartsWith("new", StringComparison.Ordinal) ? _x : element;
                var (key, groupScope) = Group(rows, parameter, elementRows);
                scope = groupScope;
                lines.Add($"group {element} by {key} into {_g}");
                var having = Each(_model.Having, "HAVING", p => WriteExpr(p, rows, scope, wrapOr: true));
                if (having.Count > 0)
                {
                    lines.Add("where " + string.Join("\n" + Indent + Indent + "&& ", having));
                }
            }

            var order = _order.Select(o => Order(o, rows, scope)).Where(o => o.HasValue).Select(o => o.GetValueOrDefault()).ToList();
            if (order.Count > 0)
            {
                lines.Add("orderby " + string.Join(", ", order.Select(o => o.Expression + (o.Descending ? " descending" : string.Empty))));
            }

            lines.Add("select " + Projection(rows, scope, Indent, out _));

            var tail = Tail();
            var body = string.Join("\n", lines.Select(l => Indent + l));
            return tail.Count == 0
                ? "\n" + body
                : " (\n" + body + ")\n" + string.Join("\n", tail.Select(t => Indent + t));
        }

        // One FROM or JOIN source as query-syntax lines: from, join … on … equals, or a navigation walk.
        // False when it can't be written (a LEFT JOIN without equal keys), so it isn't in scope.
        private bool AddQuerySource(SqlSource source, RowScope rows, List<string> lines, List<SqlExpr> where, List<string> earlier)
        {
            var alias = source.Range;
            List<(SqlExpr Left, SqlExpr Right)> keys = [];
            List<SqlExpr> filters = [];
            List<SqlExpr> rest = [];
            if (source.Kind != JoinKind.First)
            {
                (keys, filters, rest) = Join(source, earlier);
            }

            var table = Source(source, filters, rows);
            if (source.Kind == JoinKind.First || source.Kind == JoinKind.Cross || keys.Count == 0)
            {
                if (source.Kind == JoinKind.Left)
                {
                    Note($"{source.Text} (a LEFT JOIN needs keys that are equal)");
                    rows.Missing.Add(source.Alias);
                    return false;
                }

                lines.Add($"from {alias} in {table}");
                where.AddRange(rest);
            }
            else if (Navigation(source, keys) is { } navigation)
            {
                var walk = $"{rows.Rows[navigation.Principal]}.{navigation.Collection}";
                if (source.Kind == JoinKind.Left)
                {
                    LeftOnNote(source, rest);
                    lines.Add($"from {alias} in {Filtered(walk, source, filters, rows)}.DefaultIfEmpty()");
                }
                else
                {
                    lines.Add($"from {alias} in {walk}");
                    where.AddRange(filters);
                    where.AddRange(rest);
                }
            }
            else
            {
                AddKeyJoin(source, table, keys, rest, rows, lines, where);
            }

            return true;
        }

        // join … on … equals …, and for a LEFT JOIN, into a group read with DefaultIfEmpty.
        private void AddKeyJoin(SqlSource source, string table, List<(SqlExpr Left, SqlExpr Right)> keys, List<SqlExpr> rest,
            RowScope rows, List<string> lines, List<SqlExpr> where)
        {
            var alias = source.Range;
            var left = Key(keys.Select((k, i) => (KeyName(k.Right, i), WriteExpr(k.Left, rows, null))).ToList());
            var inner = new RowScope { Default = alias, Missing = rows.Missing };
            inner.Rows[source.Alias] = alias;
            var right = Key(keys.Select((k, i) => (KeyName(k.Right, i), WriteExpr(k.Right, inner, null))).ToList());
            if (source.Kind == JoinKind.Left)
            {
                LeftOnNote(source, rest);

                var group = source.Range + "Join";
                lines.Add($"join {alias} in {table} on {left} equals {right} into {group}");
                lines.Add($"from {alias} in {group}.DefaultIfEmpty()");
            }
            else
            {
                lines.Add($"join {alias} in {table} on {left} equals {right}");
                where.AddRange(rest);
            }
        }

        // One joined source as method-syntax calls: SelectMany, Join, or GroupJoin for a LEFT JOIN.
        // Returns the scope of the rows after it, or null when it can't be written (a LEFT JOIN without equal keys).
        private RowScope? AddMethodSource(SqlSource source, SqlSource first, RowScope rows, string param,
            List<string> calls, List<SqlExpr> where, List<string> earlier)
        {
            var alias = source.Range;
            var (keys, filters, rest) = Join(source, earlier);
            var table = Source(source, filters, rows);
            var members = rows.Rows.Values.ToList();
            var next = new RowScope { Missing = rows.Missing };
            foreach (var r in rows.Rows) next.Rows[r.Key] = $"{_x}.{Last(r.Value)}";
            next.Rows[source.Alias] = $"{_x}.{alias}";
            next.Default = $"{_x}.{first.Range}";
            var result = Anonymous(members.Append(alias).ToList(), Indent, inline: true);

            if (source.Kind == JoinKind.Cross || keys.Count == 0)
            {
                if (source.Kind == JoinKind.Left)
                {
                    Note($"{source.Text} (a LEFT JOIN needs keys that are equal)");
                    rows.Missing.Add(source.Alias);
                    return null;
                }

                calls.Add($".SelectMany({param} => {table}, ({param}, {alias}) => {result})");
                where.AddRange(rest);
            }
            else if (Navigation(source, keys) is { } navigation)
            {
                var walk = $"{rows.Rows[navigation.Principal]}.{navigation.Collection}";
                if (source.Kind == JoinKind.Left)
                {
                    LeftOnNote(source, rest);
                    walk = Filtered(walk, source, filters, rows) + ".DefaultIfEmpty()";
                }
                else
                {
                    where.AddRange(filters);
                    where.AddRange(rest);
                }

                calls.Add($".SelectMany({param} => {walk}, ({param}, {alias}) => {result})");
            }
            else
            {
                var inner = new RowScope { Default = alias, Missing = rows.Missing };
                inner.Rows[source.Alias] = alias;
                var left = Key(keys.Select((k, i) => (KeyName(k.Right, i), WriteExpr(k.Left, rows, null))).ToList());
                var right = Key(keys.Select((k, i) => (KeyName(k.Right, i), WriteExpr(k.Right, inner, null))).ToList());
                if (source.Kind == JoinKind.Left)
                {
                    LeftOnNote(source, rest);

                    var group = source.Range + "Join";
                    var grouped = Anonymous(members.Append(group).ToList(), Indent, inline: true);
                    calls.Add($".GroupJoin({table}, {param} => {left}, {alias} => {right}, ({param}, {group}) => {grouped})");
                    var kept = rows.Rows.Values.Select(v => $"{_x}.{Last(v)}").Append(alias).ToList();
                    calls.Add($".SelectMany({_x} => {_x}.{group}.DefaultIfEmpty(), ({_x}, {alias}) => {Anonymous(kept, Indent, inline: true)})");
                }
                else
                {
                    calls.Add($".Join({table}, {param} => {left}, {alias} => {right}, ({param}, {alias}) => {result})");
                    where.AddRange(rest);
                }
            }

            return next;
        }

        // What a group holds: the one table's row when the aggregates read only one, otherwise every row together.
        private (string Element, RowScope Rows) GroupElement(RowScope rows, List<string> used)
        {
            var elementRows = new RowScope { Missing = rows.Missing };
            if (rows.Rows.Count == 1 || used.Count <= 1)
            {
                var only = used.Count == 1 && rows.Rows.TryGetValue(used[0], out var row) ? row : rows.Rows.Values.First();
                foreach (var r in rows.Rows) elementRows.Rows[r.Key] = r.Value;
                elementRows.Default = rows.Default;
                return (only, elementRows);
            }

            var element = Anonymous(rows.Rows.Values.ToList(), Indent, inline: true);
            foreach (var r in rows.Rows) elementRows.Rows[r.Key] = $"{_x}.{r.Value}";
            elementRows.Default = $"{_x}.{rows.Default}";
            return (element, elementRows);
        }

        // The member name of a row in an anonymous object: o for x.o.
        private static string Last(string path) => path[(path.LastIndexOf('.') + 1)..];

        private static string KeyName(SqlExpr right, int i) =>
            CsText.Id(right is SqlExpr.Column c ? c.Name : $"Key{i + 1}");

        // ---- Method syntax ----

        public string MethodSyntax()
        {
            var rows = new RowScope { Missing = _model.Missing };
            var calls = new List<string>();
            var where = new List<SqlExpr>();
            var first = _model.Sources[0];
            var param = first.Range;
            rows.Rows[first.Alias] = param;
            rows.Default = param;
            var head = Source(first, [], rows);
            var earlier = new List<string> { first.Alias };

            foreach (var source in _model.Sources.Skip(1))
            {
                var next = AddMethodSource(source, first, rows, param, calls, where, earlier);
                if (next is null)
                {
                    continue;
                }

                rows = next;
                param = _x;
                earlier.Add(source.Alias);
            }

            where.AddRange(_model.Where);
            var conditions = Each(where, "WHERE", p => WriteExpr(p, rows, null, wrapOr: true));
            if (conditions.Count > 0)
            {
                calls.Add($".Where({param} => {string.Join(" && ", conditions)})");
            }

            GroupScope? scope = null;
            var current = param;
            if (_grouped)
            {
                var (key, groupScope) = Group(rows, param, rows);
                scope = groupScope;
                calls.Add($".GroupBy({param} => {key})");
                var having = Each(_model.Having, "HAVING", p => WriteExpr(p, rows, scope, wrapOr: true));
                if (having.Count > 0)
                {
                    calls.Add($".Where({_g} => {string.Join(" && ", having)})");
                }

                current = _g;
            }

            var order = _order.Select(o => Order(o, rows, scope)).Where(o => o.HasValue).Select(o => o.GetValueOrDefault()).ToList();
            for (var i = 0; i < order.Count; i++)
            {
                var method = (i == 0 ? "OrderBy" : "ThenBy") + (order[i].Descending ? "Descending" : string.Empty);
                calls.Add($".{method}({current} => {order[i].Expression})");
            }

            var projection = Projection(rows, scope, Indent, out var identity);
            if (!identity)
            {
                calls.Add($".Select({current} => {projection})");
            }

            calls.AddRange(Tail());
            return " " + head + string.Concat(calls.Select(c => "\n" + Indent + c));
        }
    }
}
