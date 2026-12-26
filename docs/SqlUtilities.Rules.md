# SqlTools.Rules

**Rule expressions over an object's properties**

---

## Overview

The `SqlTools.Rules` package describes rules, such as "the query has a WHERE clause and fewer than four joins", as expression trees: properties of an input, literals, comparisons, and `AND` and `OR`. Rules can be built in C# or read from a Markdown/LaTeX syntax, grouped into rule sets, and walked with a visitor. It isn't tied to SQL or to the other packages: the input can be any object. The playground's **Rules** mode uses it to check rules against facts about a query.

### Key Features

- **Expressions**: `Property`, `Parameter`, `CollectionProperty`, literals (`NumberLiteral`, `StringLiteral`, `Literal`), `Equal`, `NotEqual`, `GreaterThan`, `And`, `Or`, `With` and `Any`
- **C# operators**: `==` and `!=` between expressions make comparisons, `&` and `|` between them join them, and a `decimal` or `string` converts to a literal
- **Rules and rule sets**: a named `SingleRule`, groups (`Groups.And`, `Groups.Or`, `Groups.With`) and a `RuleSet` with an id
- **A Markdown/LaTeX parser**, `Markdown.Parse` and `Markdown.TryParse`
- **Visitors**: `LocalVisitor` writes an expression as a C# lambda body; `Visitor` is a base for rewriting one

---

## Installation

```bash
dotnet add package SqlTools.QueryBreakdown.Rules
```

**Dependencies:**
- `RulesEngine`, used inside the package only
- .NET 8.0+

---

## Building rules in C#

```csharp
using SqlTools.Rules;
using SqlTools.Rules.Rule;
using SqlTools.Rules.Rule.Expression;
using RuleGroups = SqlTools.Rules.Rule.Groups;

var input = new Parameter("input");
var hasWhere = new SingleRule("Has a WHERE", input.Property("HasWhereClause") == new Literal(true));
var manyJoins = new SingleRule("More than 3 joins", new GreaterThan(input.Property("JoinCount"), 3m));

var ruleSet = new RuleSet(new RuleGroups.And([hasWhere, manyJoins]), Guid.NewGuid());
string lambda = ruleSet.Expression.Accept(new LocalVisitor());
// input.HasWhereClause == True && input.JoinCount > 3
```

`RuleSet.Expression` is its rules joined by the root group: `AND` for `Groups.And`, `OR` for `Groups.Or`. `GetAllSingleRules()` lists every `SingleRule` in it, through nested groups, and a rule's `Property` is the input property its comparison starts with.

The `And`, `Or` and `With` in `SqlTools.Rules.Rule.Expression` are expressions, and the ones in `SqlTools.Rules.Rule.Groups` are groups of rules, hence the alias above.

## The Markdown syntax

```csharp
var expression = Markdown.Parse("input.HasWhereClause = true AND input.JoinCount > 2");
// expression.Accept(new LocalVisitor()) == "input.HasWhereClause == True && input.JoinCount > 2"

if (Markdown.TryParse(@"$\text{input.Region} \neq ""East""$", out var rule))
{
    // rule is a NotEqual of input.Region and "East"
}
```

| Written | Means |
|---|---|
| `AND`, `\land`, `\wedge` | and |
| `OR`, `\lor`, `\vee` | or |
| `=` | equal |
| `!=`, `\neq` | not equal |
| `>`, `\gt` | greater than |
| `x.Name`, `\text{x.Name}`, `Name` | a property, of the parameter `x` or on its own |
| `"text"`, `'text'`, `\text{text}` | a string |
| `12`, `1.5` | a number |
| `true`, `false` | a boolean |
| `( ... )`, `\left( ... \right)` | brackets |

The text can be wrapped in `$...$`, `$$...$$` or a ```` ```math ```` fence. Put a space on each side of an operator: `a>2` isn't read. `Parse` throws an `ArgumentException` on text it can't read; `TryParse` returns false.

[Rules.ClassDiagram.md](Rules.ClassDiagram.md) has the class diagram and more examples.

## Known limitations

- The package has no public way to run a rule against an object: the engine that does, through Microsoft's `RulesEngine`, is internal. Evaluate the expression tree yourself, as the playground does, or use the lambda `LocalVisitor` writes.
- There's no less-than comparison: write `a < b` as `b > a`.
- `With` is written as `AND` by `LocalVisitor`.
- `Any` (a condition on any item of a collection) can be built in C#, but the Markdown syntax has no form for it.

## Related Documentation

- [Rules.ClassDiagram.md](Rules.ClassDiagram.md) - the classes, with C# and Markdown examples
