using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SqlTools.Query;

/// <summary>
/// #256: writes a <see cref="QueryConfig"/> as a SELECT for a database: SELECT, FROM, JOIN, WHERE, GROUP BY,
/// HAVING, ORDER BY and paging. Filters mean what the dialect packages' ExpressionFactory makes of them, and
/// names and literals are written as their CommandVisitors write them.
/// </summary>
public static partial class QuerySql
{
    /// <summary>The query as SQL for a database, with its WHERE on its own, its parameters and notes.</summary>
    /// <param name="config">The query.</param>
    /// <param name="dialect">The database to write it for.</param>
    /// <param name="options">The names of columns given by number, the fiscal year and today's date, when the query needs them.</param>
    /// <exception cref="QuerySqlException">The query can't be written, such as when it has no table or a column isn't known.</exception>
    public static QuerySqlResult Write(QueryConfig config, SqlDialect dialect, SqlOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        return new Writer(config, new SqlSyntax(dialect), options ?? new SqlOptions()).Run();
    }

    private sealed partial class Writer
    {
        private readonly QueryConfig _config;
        private readonly SqlSyntax _syntax;
        private readonly SqlOptions _options;
        private readonly List<string> _notes = [];
        private readonly List<string> _parameters = [];
        private readonly HashSet<string> _qualifiers = new(StringComparer.OrdinalIgnoreCase);
        private readonly DateTime _today;
        private readonly DateTime _fiscalYearStart;
        private QueryTable _from = null!;

        public Writer(QueryConfig config, SqlSyntax syntax, SqlOptions options)
        {
            _config = config;
            _syntax = syntax;
            _options = options;
            if (options.FiscalYearStartMonth is < 1 or > 12)
            {
                throw new QuerySqlException("The fiscal year's start month has to be from 1 to 12.");
            }

            _today = (options.Today ?? DateTime.UtcNow).Date;
            _fiscalYearStart = Periods.FiscalYearStart(_today, options.FiscalYearStartMonth);
        }

        private SqlDialect Dialect => _syntax.Dialect;

        public QuerySqlResult Run()
        {
            _from = _config.Table ?? throw new QuerySqlException("Add a table to read, such as queryConfig.From(\"dbo.Orders\", \"o\").");
            _qualifiers.Add(Qualifier(_from.Table, _from.Alias));
            foreach (var join in _config.Joins)
            {
                _qualifiers.Add(Qualifier(join.Table, join.Alias));
            }

            var rows = _config.Rows.ToList();
            var values = _config.Values.ToList();
            var rowExpressions = rows.Select(RowExpression).ToList();
            var valueExpressions = values.Select(Calculation).ToList();

            var items = new List<string>();
            for (var i = 0; i < rows.Count; i++)
            {
                var alias = rows[i].ColumnAlias;
                if (string.IsNullOrWhiteSpace(alias) && rows[i].DatePart != DatePart.Continuous)
                {
                    // A period has no name of its own, so it keeps its column's.
                    alias = ColumnName(rows[i]);
                }

                items.Add(string.IsNullOrWhiteSpace(alias) ? rowExpressions[i] : $"{rowExpressions[i]} AS {_syntax.Alias(alias)}");
            }

            for (var i = 0; i < values.Count; i++)
            {
                items.Add(string.IsNullOrWhiteSpace(values[i].ColumnAlias) ? valueExpressions[i] : $"{valueExpressions[i]} AS {_syntax.Alias(values[i].ColumnAlias)}");
                if (values[i].FilterGroups.Any())
                {
                    _notes.Add($"Value {values[i].ColumnAlias} has filter groups of its own, which the SQL leaves out: they aren't written yet.");
                }
            }

            if (items.Count == 0)
            {
                items.Add("*");
            }

            var joins = _config.Joins.Select(JoinSql).ToList();
            var where = Groups(_config.FilterGroups, "filter group", FilterTarget)?.Sql;
            var groupBy = values.Count > 0 ? rowExpressions : [];
            var having = Groups(_config.HavingGroups, "HAVING group", f => HavingTarget(f, rows, rowExpressions, values, valueExpressions))?.Sql;
            var orderBy = _config.Sorts.Count > 0
                ? _config.Sorts.Select(s => $"{SortTarget(s.Column, rows, values)} {s.Direction.ToSql()}").ToList()
                : rows.Select((r, i) => $"{rowExpressions[i]} {r.sortDirection.ToSql()}").ToList();

            if (_config.RowLimit < 0)
            {
                throw new QuerySqlException("RowLimit can't be less than 0. Use 0 for every row.");
            }

            if (_config.Offset > 0 && orderBy.Count == 0)
            {
                _notes.Add("There's no ORDER BY, so the rows come in no fixed order and a page can repeat rows from another. Sort by something unique, such as an id.");
                if (Dialect == SqlDialect.SqlServer)
                {
                    // OFFSET is part of ORDER BY in SQL Server.
                    orderBy.Add("(SELECT NULL)");
                }
            }

            if (_config.Offset > 0 && Dialect == SqlDialect.SapAse)
            {
                _notes.Add("ROWS LIMIT … OFFSET needs SAP ASE 16.0 SP03 or later. Without an offset, the row limit is TOP n, which every version has.");
            }

            if (_config.WithTotals)
            {
                _notes.Add("WithTotals is left out: the SQL has no totals row yet.");
            }

            var sql = new StringBuilder("SELECT ");
            if (_syntax.Top(_config.RowLimit, _config.Offset) is { } top)
            {
                sql.Append(top).Append(' ');
            }

            sql.AppendJoin(",\n       ", items).Append('\n');
            sql.Append("FROM ").Append(TableSql(_from.Table, _from.Alias));
            foreach (var join in joins)
            {
                sql.Append('\n').Append(join);
            }

            if (where is not null)
            {
                sql.Append("\nWHERE ").Append(where);
            }

            if (groupBy.Count > 0)
            {
                sql.Append("\nGROUP BY ").AppendJoin(", ", groupBy);
            }

            if (having is not null)
            {
                sql.Append("\nHAVING ").Append(having);
            }

            if (orderBy.Count > 0)
            {
                sql.Append("\nORDER BY ").AppendJoin(", ", orderBy);
            }

            if (_syntax.Paging(_config.RowLimit, _config.Offset) is { } paging)
            {
                sql.Append('\n').Append(paging);
            }

            return new QuerySqlResult(sql.ToString(), where, having, _parameters.ToList(), _notes.ToList());
        }

        // ---- Tables and joins ----

        private static string Qualifier(string table, string alias) => alias.Length > 0 ? alias : table.Split('.')[^1];

        private string TableSql(string table, string alias)
        {
            var name = string.Join('.', table.Split('.').Select(_syntax.TableName));
            return alias.Length > 0 ? $"{name} {_syntax.TableName(alias)}" : name;
        }

        private string JoinSql(TableJoin join)
        {
            var sql = $"{SqlSyntax.JoinWords(join.Type)} {TableSql(join.Table, join.Alias)}";
            if (join.Type == JoinType.Full && Dialect is SqlDialect.MySql or SqlDialect.MariaDb)
            {
                _notes.Add($"{Dialect} has no FULL JOIN, so this SQL won't run there. Join {join.Table} with LeftJoin, and add the rows it leaves out with a second query.");
            }

            if (join.Type is JoinType.Right or JoinType.Full && Dialect == SqlDialect.Sqlite)
            {
                _notes.Add($"The {SqlSyntax.JoinWords(join.Type)} of {join.Table} needs SQLite 3.39 or later.");
            }

            if (join.On is null)
            {
                return sql;
            }

            if (!JoinCondition.TryRead(join.On, out var comparisons, out var problem))
            {
                throw new QuerySqlException($"The join of {join.Table}: {problem}");
            }

            return $"{sql} ON {string.Join(" AND ", comparisons.Select(c => $"{Term(c.Left)} {c.Operator} {Term(c.Right)}"))}";
        }

        private string Term(JoinCondition.Term term) => term.Kind switch
        {
            JoinCondition.TermKind.Column => ColumnSql(term.Value),
            JoinCondition.TermKind.Text => _syntax.Text(term.Value),
            _ => term.Value,
        };

        // ---- Columns ----

        /// <summary>A column given by name, such as o.Total, as the dialect writes it.</summary>
        private string ColumnSql(string column)
        {
            var parts = SqlNames.Parts(column, 2)
                ?? throw new QuerySqlException($"'{column}' isn't a column. Give a column as a plain name with its table's short name in front, such as o.Total.");
            if (parts.Length == 2)
            {
                return _qualifiers.Contains(parts[0])
                    ? $"{_syntax.Identifier(parts[0])}.{_syntax.Identifier(parts[1])}"
                    : throw new QuerySqlException($"{parts[0]} in {column} isn't a table in the query. Its tables are {string.Join(", ", _qualifiers)}; add another with Join.");
            }

            // One table: its columns are its own, so they get its short name, as columns given by number do.
            return _config.Joins.Count == 0 && _from.Alias.Length > 0
                ? $"{_syntax.Identifier(_from.Alias)}.{_syntax.Identifier(parts[0])}"
                : _syntax.Identifier(parts[0]);
        }

        /// <summary>A column given by number, which is in the FROM table.</summary>
        private string ColumnSql(int dataColumnId)
        {
            var name = ColumnName(dataColumnId);
            return _from.Alias.Length > 0 ? $"{_syntax.Identifier(_from.Alias)}.{_syntax.Identifier(name)}" : _syntax.Identifier(name);
        }

        private string ColumnName(int dataColumnId)
        {
            if (!_options.Columns.TryGetValue(dataColumnId, out var name))
            {
                throw new QuerySqlException($"Column {dataColumnId} has no name. Give it one in SqlOptions.Columns, such as [{dataColumnId}] = \"OrderDate\", or give the column by name, such as o.OrderDate.");
            }

            return SqlNames.IsPlain(name)
                ? name
                : throw new QuerySqlException($"The name of column {dataColumnId} has to be a plain name (letters, digits and _), not '{name}'.");
        }

        private string ColumnName(Field field) =>
            string.IsNullOrWhiteSpace(field.Column) ? ColumnName(field.DataColumnId) : field.Column.Split('.')[^1];

        private string FieldSql(Field field) =>
            string.IsNullOrWhiteSpace(field.Column) ? ColumnSql(field.DataColumnId) : ColumnSql(field.Column);

        private string RowExpression(Row row)
        {
            var column = FieldSql(row);
            return row.DatePart == DatePart.Continuous ? column : _syntax.StartOf(row.DatePart, column, _options.FiscalYearStartMonth);
        }

        private string FilterTarget(Filter filter) =>
            string.IsNullOrWhiteSpace(filter.Column) ? ColumnSql(filter.DataColumnId) : ColumnSql(filter.Column);

        /// <summary>What a HAVING filter compares: a value's calculation or a row's column, by name; or a column or a calculation.</summary>
        private string HavingTarget(Filter filter, List<Row> rows, List<string> rowSql, List<Value> values, List<string> valueSql)
        {
            if (string.IsNullOrWhiteSpace(filter.Column))
            {
                return ColumnSql(filter.DataColumnId);
            }

            var value = values.FindIndex(v => string.Equals(v.ColumnAlias, filter.Column, StringComparison.OrdinalIgnoreCase));
            if (value >= 0)
            {
                return valueSql[value];
            }

            var row = rows.FindIndex(r => string.Equals(r.ColumnAlias, filter.Column, StringComparison.OrdinalIgnoreCase));
            if (row >= 0)
            {
                return rowSql[row];
            }

            return SqlNames.Parts(filter.Column, 2) is not null ? ColumnSql(filter.Column) : Calculation(filter.Column, "HAVING");
        }

        /// <summary>What a sort sorts by: a row's or value's name, as the results have it, or a column.</summary>
        private string SortTarget(string column, List<Row> rows, List<Value> values)
        {
            var named = values.Select(v => v.ColumnAlias).Concat(rows.Select(r => r.ColumnAlias))
                .FirstOrDefault(alias => string.Equals(alias, column, StringComparison.OrdinalIgnoreCase));
            return named is not null ? _syntax.Alias(named) : ColumnSql(column);
        }

        // ---- Calculations ----

        private string Calculation(Value value) => Calculation(value.Calculation, $"value {value.ColumnAlias}");

        /// <summary>
        /// A calculation such as SUM({3}) or SUM(o.Total): {3} is column 3, {o.Total} and o.Total are that column,
        /// as the dialect writes them. Quoted text and names are left as they are.
        /// </summary>
        private string Calculation(string? calculation, string what)
        {
            if (string.IsNullOrWhiteSpace(calculation))
            {
                throw new QuerySqlException($"{char.ToUpperInvariant(what[0])}{what[1..]} has no calculation, such as \"SUM({{3}})\" or \"SUM(o.Total)\".");
            }

            var sql = new StringBuilder();
            var i = 0;
            while (i < calculation.Length)
            {
                var c = calculation[i];
                if (c is '\'' or '"' or '`' or '[')
                {
                    var close = c == '[' ? ']' : c;
                    var end = calculation.IndexOf(close, i + 1);
                    end = end < 0 ? calculation.Length - 1 : end;
                    sql.Append(calculation, i, end - i + 1);
                    i = end + 1;
                }
                else if (c == '{')
                {
                    var end = calculation.IndexOf('}', i + 1);
                    if (end < 0)
                    {
                        throw new QuerySqlException($"The {{ in the {what}'s calculation has no }} after it.");
                    }

                    var inside = calculation[(i + 1)..end].Trim();
                    sql.Append(Braced(inside, what));
                    i = end + 1;
                }
                else if (char.IsAsciiLetter(c) || c == '_')
                {
                    var start = i;
                    while (i < calculation.Length && (char.IsAsciiLetterOrDigit(calculation[i]) || calculation[i] is '_' or '$' or '.'))
                    {
                        i++;
                    }

                    var word = calculation[start..i];
                    var parts = SqlNames.Parts(word, 2);
                    sql.Append(parts is { Length: 2 } && _qualifiers.Contains(parts[0]) ? ColumnSql(word) : word);
                }
                else
                {
                    sql.Append(c);
                    i++;
                }
            }

            return sql.ToString();
        }

        // ---- Filters ----

        private Condition? Groups(IEnumerable<FilterGroup> groups, string kind, Func<Filter, string> target)
        {
            Condition? all = null;
            var groupNumber = 0;
            foreach (var group in groups)
            {
                groupNumber++;
                Condition? combined = null;
                var filterNumber = 0;
                foreach (var filter in group.Filters.Where(f => f.IsValid()))
                {
                    filterNumber++;
                    Condition condition;
                    try
                    {
                        condition = FilterSql(filter, target(filter));
                    }
                    catch (QuerySqlException ex)
                    {
                        var column = string.IsNullOrWhiteSpace(filter.Column) ? $"column {filter.DataColumnId}" : filter.Column;
                        throw new QuerySqlException($"Filter {filterNumber} in {kind} {groupNumber} ({column}, {filter.FilterType}): {ex.Message}", ex);
                    }

                    combined = Joined(combined, condition, group.LogicalOperator);
                }

                if (combined is not null)
                {
                    all = all is null ? combined : all & combined;
                }
            }

            return all;
        }

        private static Condition Joined(Condition? combined, Condition next, LogicalOperator logicalOperator)
        {
            if (combined is null)
            {
                return next;
            }

            return logicalOperator == LogicalOperator.Or ? combined | next : combined & next;
        }

        private string Braced(string inside, string what)
        {
            if (int.TryParse(inside, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
            {
                return ColumnSql(id);
            }

            return SqlNames.Parts(inside, 2) is not null
                ? ColumnSql(inside)
                : throw new QuerySqlException($"{{{inside}}} in the {what} isn't a column: give its number, such as {{3}}, or its name, such as {{o.Total}}.");
        }

        private Condition FilterSql(Filter filter, string x)
        {
            switch (filter.FilterType)
            {
                case FilterType.List when filter.DatePart == DatePart.Continuous:
                    var values = filter.Values.Select(Literal).ToList();
                    if (values.Count == 0)
                    {
                        throw new QuerySqlException("A list filter needs at least one value.");
                    }

                    var list = values.Count > 1 ? $"({string.Join(", ", values)})" : values[0];
                    var test = (values.Count > 1, filter.ListUseNotIn) switch
                    {
                        (true, true) => "NOT IN",
                        (true, false) => "IN",
                        (false, true) => "!=",
                        _ => "=",
                    };
                    return new Condition.Plain($"{x} {test} {list}");
                case FilterType.List:
                    if (filter.ListUseNotIn)
                    {
                        throw new QuerySqlException("A list of periods can't be left out (NOT IN). Use the periods to keep instead.");
                    }

                    return filter.Values
                        .Select(v => Periods.Named(filter.DatePart, Plain(v)?.ToString() ?? string.Empty, _fiscalYearStart))
                        .Select(range => Range(x, range.Start, range.End))
                        .Aggregate((current, next) => current | next);
                case FilterType.Timeframe:
                    var (start, end) = Periods.Timeframe(filter.DatePart, filter.DateTimeFrameOffset, filter.DateTimeFrameCount, _today, _fiscalYearStart);
                    return Range(x, start, end);
                case FilterType.Calendar:
                    var dates = filter.Values.Select(v => Plain(v)?.ToString()).ToList();
                    if (dates.Count != 2)
                    {
                        throw new QuerySqlException("A Calendar filter needs two dates: the first, and the one to stop before.");
                    }

                    return Range(x, Date(dates[0]), Date(dates[1]));
                case FilterType.Conditions:
                    return Comparisons(filter.Conditions.ToList(), x);
                default:
                    throw new QuerySqlException($"FilterType {filter.FilterType} isn't one the SQL can be written for.");
            }
        }

        private static DateTime Date(string? text) =>
            DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                ? date
                : throw new QuerySqlException($"'{text}' isn't a date. Write it as 2026-01-31.");

        private Condition Range(string x, DateTime start, DateTime end) =>
            new Condition.Plain($"{x} >= {_syntax.Date(start)}") & new Condition.Plain($"{x} < {_syntax.Date(end)}");

        private Condition Comparisons(List<FilterCondition> conditions, string x)
        {
            if (conditions.Count == 0)
            {
                throw new QuerySqlException("A Conditions filter needs a condition, such as Filter.Where(\"o.Total\", FilterOperator.GreaterThan, 0).");
            }

            Condition combined = Comparison(conditions[0], x);
            for (var i = 1; i < conditions.Count; i++)
            {
                var next = Comparison(conditions[i], x);
                combined = conditions[i - 1].LogicalOperator == LogicalOperator.Or ? combined | next : combined & next;
            }

            return combined;
        }

        private Condition.Plain Comparison(FilterCondition condition, string x)
        {
            var values = condition.Values?.ToList() ?? [];
            var needed = condition.Operator == FilterOperator.Between ? 2 : 1;
            if (values.Count != needed)
            {
                throw new QuerySqlException(needed == 2
                    ? "Between needs two values: the lowest and the highest."
                    : $"{condition.Operator} needs one value, not {values.Count}.");
            }

            string Pattern(string before, string after) =>
                Plain(values[0]) is string text
                    ? _syntax.Text($"{before}{text}{after}")
                    : throw new QuerySqlException($"{condition.Operator} needs some text to look for, not a number or a parameter.");

            return new Condition.Plain(condition.Operator switch
            {
                FilterOperator.Equals => $"{x} = {Literal(values[0])}",
                FilterOperator.NotEquals => $"{x} <> {Literal(values[0])}",
                FilterOperator.LessThan => $"{x} < {Literal(values[0])}",
                FilterOperator.LessThanOrEqualTo => $"{x} <= {Literal(values[0])}",
                FilterOperator.GreaterThan => $"{x} > {Literal(values[0])}",
                FilterOperator.GreaterThanOrEqualTo => $"{x} >= {Literal(values[0])}",
                FilterOperator.Between => $"{x} BETWEEN {Literal(values[0])} AND {Literal(values[1])}",
                FilterOperator.Contains => $"{x} LIKE {Pattern("%", "%")}",
                FilterOperator.StartsWith => $"{x} LIKE {Pattern(string.Empty, "%")}",
                FilterOperator.EndsWith => $"{x} LIKE {Pattern("%", string.Empty)}",
                _ => throw new QuerySqlException($"{condition.Operator} isn't a comparison the SQL can be written for."),
            });
        }

        // ---- Values ----

        /// <summary>A value read from JSON, as a plain string, number, bool or parameter.</summary>
        private static object? Plain(object? value) => value is JsonElement e
            ? e.ValueKind switch
            {
                JsonValueKind.String => e.GetString() ?? string.Empty,
                JsonValueKind.Number when e.TryGetInt64(out var whole) => whole,
                JsonValueKind.Number => e.GetDecimal(),
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Null => null,
                JsonValueKind.Object when e.TryGetProperty("parameter", out var name) && name.ValueKind == JsonValueKind.String
                    && e.EnumerateObject().Count() == 1 => new Parameter(name.GetString()!),
                _ => throw new QuerySqlException($"A filter value has to be a string, number, true, false or {{ \"parameter\": \"name\" }}, not {e.ValueKind}."),
            }
            : value;

        private string Literal(object? value) => Plain(value) switch
        {
            null => "NULL",
            Parameter parameter => ParameterSql(parameter.Name),
            bool b => _syntax.Boolean(b),
            DateTime d => _syntax.Date(d),
            DateOnly d => _syntax.Date(d.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)),
            DateTimeOffset d => _syntax.Date(d.UtcDateTime),
            double d => ((decimal)d).ToString(CultureInfo.InvariantCulture),
            float f => ((decimal)f).ToString(CultureInfo.InvariantCulture),
            byte or sbyte or short or ushort or int or uint or long or ulong or decimal => Convert.ToString(Plain(value), CultureInfo.InvariantCulture)!,
            // A date written as text, such as 2026-01-31, is a date, as it is to the ExpressionFactory.
            string s when IsoDate().IsMatch(s) && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) => _syntax.Date(date),
            var other => _syntax.Text(other.ToString() ?? string.Empty),
        };

        private string ParameterSql(string name)
        {
            var number = _parameters.FindIndex(p => string.Equals(p, name, StringComparison.OrdinalIgnoreCase));
            if (number < 0)
            {
                _parameters.Add(name);
                number = _parameters.Count - 1;
            }

            return _syntax.Parameter(name, number + 1);
        }

        [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}(?:[ T]\d{2}:\d{2}(?::\d{2}(?:\.\d{1,7})?)?)?$", RegexOptions.CultureInvariant, 1000)]
        private static partial Regex IsoDate();
    }
}
