# SqlTools.Query

**The Builder's model: a query described by its rows, values and filters**

---

## Overview

The `SqlTools.Query` package describes a query without writing SQL: the columns to show (**rows**), the calculations to show (**values**), the **filters**, and how many rows to return. Columns are named by number, a *data column id*, so the same description works for any table that maps those numbers to its columns. It's what the playground's **Builder** mode reads.

The package is the model only, with no references to the other packages. Turning its filters into SQL is the job of each dialect package's `ExpressionFactory` (below). There's no code in the packages yet that writes the SELECT, GROUP BY, ORDER BY or row limit from a `QueryConfig`: the playground's Builder writes those itself.

### Key Types

| Type | What it is |
|---|---|
| `QueryConfig` | The whole description: `Rows`, `Values`, `FilterGroups`, `WithTotals` and `RowLimit` (0 for every row) |
| `Row` | A column to show: its `DataColumnId`, a `ColumnAlias` for the results, a `DatePart` and a `sortDirection` |
| `Value` | A calculation to show, with each column as its id in braces, such as `SUM({3})`, its `ColumnAlias`, and the ids it uses in `CalculationDataColumnIds` |
| `Filter` | One condition on one column: a list of values, a date range or a run of periods |
| `FilterGroup` | Filters joined with `AND` or with `OR` (`LogicalOperator`). A `QueryConfig`'s groups are joined with `AND` |
| `DatePart` | `Continuous` (no period), `Year`, `Quarter`, `Month`, `Week`, `Day`, `FiscalYear`, `FiscalQuarter` |

---

## Installation

```bash
dotnet add package SqlTools.QueryBreakdown.Query
```

**Dependencies:**
- None. Every dialect package depends on it through `SqlTools.QueryBreakdown.SqlServer`, so it comes with any of them.
- .NET 8.0+

---

## Describing a query

```csharp
using SqlTools.Query;

var config = new QueryConfig { RowLimit = 100 };
config.Rows.Add(new Row(1, "Region"));                      // column 1, shown as Region
config.Values.Add(new Value("Total", "SUM({2})", 2));       // SUM of column 2, shown as Total

var filters = new FilterGroup(LogicalOperator.And);
filters.Add(Filter.In(1, "East", "West"));
filters.Add(Filter.Timeframe(3, DatePart.Month, -3, 3));    // column 3 in the last three whole months
config.FilterGroups.Add(filters);

int[] ids = config.GetAllColumnIds();                       // 2, 1, 3: every column the description uses
```

Every part can also be given to the constructors, `new QueryConfig(filterGroups, rows, values, withTotals, rowLimit)`, and a `QueryConfig` reads from and writes to JSON with `System.Text.Json`.

## Filters

| Made with | Keeps the rows whose column |
|---|---|
| `Filter.In(id, values...)` | is one of the values |
| `Filter.NotIn(id, values...)` | is none of the values |
| `Filter.InPeriods(id, datePart, periods...)` | is a date in one of the periods: `2026` for a year, `05-2026` for a month, `FY2026` for a fiscal year, `FY2026-Q1` for a fiscal quarter |
| `Filter.DateRange(id, start, end)` | is a date from `start` up to `end`, which isn't included |
| `Filter.Timeframe(id, datePart, offset, count)` | is a date in a run of `count` periods (`Day`, `Month`, `Year` or `FiscalYear`), starting `offset` periods from the current one; a negative count goes back from the start |

These check what they're given: at least one value, no nulls, and no list passed as a single value. A filter that has nothing to filter by isn't valid (`Filter.IsValid()`), and a `FilterGroup` leaves it out, as `QueryConfig`'s constructor leaves out empty groups. `FilterGroups.Add` on an existing `QueryConfig` doesn't check.

## Turning filters into SQL

Each dialect package has an abstract `ExpressionFactory`, built on `SqlTools.SqlServer.ExpressionFactory.ExpressionFactory`. Derive from your dialect's to say which column each id is, and when your fiscal year starts. Its `CreateBooleanExpression(filter)` gives the filter as a condition, which the dialect's `CommandVisitor` writes as SQL, or which a `QueryBreakdown`'s `AddWhereExpression` adds to a query:

```csharp
using SqlTools.Query;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Conditional;
using SqlTools.Visitors.SqlServer;

sealed class OrderFilters : SqlTools.SqlServer.ExpressionFactory.ExpressionFactory
{
    private static readonly RegisteredTableSource Orders = new(1, "dbo", "Orders", "o");
    private static readonly Dictionary<int, string> Columns = new() { [1] = "Region", [2] = "Amount", [3] = "OrderDate" };

    public BooleanExpression Condition(Filter filter) => CreateBooleanExpression(filter);

    protected override RegisteredTableColumnExpression GetColumnExpression(int dataColumnId) =>
        new(dataColumnId, Columns[dataColumnId], Orders);

    protected override DateTime GetCurrentFiscalYearStart() => new(2026, 7, 1);
}

var factory = new OrderFilters();
BooleanExpression? where = null;
foreach (var filter in filters.Filters)
{
    var condition = factory.Condition(filter);
    where = where is null ? condition : where & condition;   // the group's AND; use | for OR
}

string sql = where!.Accept(new CommandVisitor());
// [o].[Region] IN ('East', 'West') AND [o].[OrderDate] >= '2026-09-01' AND [o].[OrderDate] < '2026-12-01'
// (run in December 2026)
```

A list of one value is written with `=`, and of more with `IN`; `NotIn` negates it. Date filters are written as `>=` the start and `<` the end, and periods joined with `OR`. Timeframes count from today's date in UTC; call the base constructor that takes a `TimeProvider` to use another clock.

## Known limitations

- Only the filters are turned into SQL. Rows, values, `RowLimit` and `WithTotals` are a description that your code, or the playground, writes as it needs.
- `CreateBooleanExpression` doesn't support `FilterType.Conditions`, so a filter's `Conditions`, and `CalculationFilter`, aren't written.
- `Timeframe` with `DatePart.FiscalQuarter` isn't implemented yet, and `Quarter`, `Week` and `Continuous` aren't supported for timeframes.

## Related Documentation

- [SqlUtilities.Core.md](SqlUtilities.Core.md) - the expressions a filter becomes
- [SqlUtilities.SqlServer.md](SqlUtilities.SqlServer.md) - the SQL Server package, whose `ExpressionFactory` the others are built on
