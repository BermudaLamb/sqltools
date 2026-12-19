using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>
/// Reads C# text into syntax, and nothing more: the code is never compiled or run (#65).
/// </summary>
internal static class CSharpCode
{
    /// <summary>A top-level statement: a variable and its value, or an expression.</summary>
    internal sealed record Statement(SyntaxNode Node, string? Name, ExpressionSyntax? Expression);

    /// <summary>
    /// The statements of <paramref name="csharp"/>. Using lines and comments are skipped. Anything
    /// else, such as a class or a method, is refused.
    /// </summary>
    internal static List<Statement> ReadStatements(string csharp)
    {
        ArgumentNullException.ThrowIfNull(csharp);
        if (string.IsNullOrWhiteSpace(csharp))
        {
            throw new CSharpQueryException(0, "There's no C# to read.");
        }

        // Script code allows a last expression without a semicolon, and variables outside a method.
        var tree = CSharpSyntaxTree.ParseText(csharp, new CSharpParseOptions(LanguageVersion.Latest, kind: SourceCodeKind.Script));
        if (tree.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
        {
            throw new CSharpQueryException(
                error.Location.GetLineSpan().StartLinePosition.Line + 1,
                error.GetMessage(CultureInfo.InvariantCulture));
        }

        var statements = new List<Statement>();
        foreach (var member in ((CompilationUnitSyntax)tree.GetRoot()).Members)
        {
            switch (member)
            {
                case FieldDeclarationSyntax field:
                    AddDeclaration(statements, field.Declaration);
                    break;
                case GlobalStatementSyntax { Statement: LocalDeclarationStatementSyntax local }:
                    AddDeclaration(statements, local.Declaration);
                    break;
                case GlobalStatementSyntax { Statement: ExpressionStatementSyntax expression }:
                    statements.Add(new Statement(expression, null, expression.Expression));
                    break;
                case GlobalStatementSyntax { Statement: EmptyStatementSyntax }:
                    break;
                default:
                    throw Problem(member, "Only using lines, variables and the query can be read here, not classes, methods or other statements.");
            }
        }

        if (statements.Count == 0)
        {
            throw new CSharpQueryException(0, "There's no query in the C#.");
        }

        return statements;
    }

    private static void AddDeclaration(List<Statement> statements, VariableDeclarationSyntax declaration)
    {
        foreach (var variable in declaration.Variables)
        {
            if (variable.Initializer is null)
            {
                throw Problem(variable, $"{variable.Identifier.ValueText} needs a value.");
            }

            statements.Add(new Statement(variable, variable.Identifier.ValueText, variable.Initializer.Value));
        }
    }

    internal static int Line(SyntaxNode node) => node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;

    internal static CSharpQueryException Problem(SyntaxNode node, string reason) => new(Line(node), reason);

    /// <summary>The C# of a node on one line, shortened for a message.</summary>
    internal static string Brief(SyntaxNode node)
    {
        var text = string.Join(' ', node.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length <= 40 ? text : string.Concat(text.AsSpan(0, 39), "…");
    }

    /// <summary>The last name in <c>a.b.C</c> or <c>a.b.C&lt;T&gt;</c>.</summary>
    internal static string RightName(ExpressionSyntax name) => name switch
    {
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
        SimpleNameSyntax simple => simple.Identifier.ValueText,
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
        _ => name.ToString(),
    };

    /// <summary>
    /// A text value: a string literal of any kind (regular, verbatim or raw), or literals joined with +.
    /// A verbatim string that starts on a new line is read with its indent taken off, as a raw string
    /// is (#192), unless a string in its SQL spans lines: those lines are part of that value (#233).
    /// Null when it isn't one.
    /// </summary>
    internal static string? Text(ExpressionSyntax expression) => expression switch
    {
        LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression) => LiteralText(literal.Token),
        BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.AddExpression)
            => Text(binary.Left) is { } left && Text(binary.Right) is { } right ? left + right : null,
        ParenthesizedExpressionSyntax parenthesized => Text(parenthesized.Expression),
        _ => null,
    };

    private static string LiteralText(SyntaxToken token)
    {
        var value = token.ValueText;
        if (!token.Text.StartsWith("@\"", StringComparison.Ordinal)
            || !(value.StartsWith('\n') || value.StartsWith("\r\n", StringComparison.Ordinal)))
        {
            return value;
        }

        return CsText.HasTextOverLines(value, SqlTextRules.None) ? value.Trim() : string.Join('\n', CsText.Dedent(value));
    }

    /// <summary>
    /// A value to keep: a number, text, true, false, null or <c>new DateTime(…)</c> with numbers.
    /// Returns false when it's anything else.
    /// </summary>
    internal static bool TryValue(ExpressionSyntax expression, out object? value)
    {
        value = null;
        switch (expression)
        {
            case ParenthesizedExpressionSyntax parenthesized:
                return TryValue(parenthesized.Expression, out value);
            case CastExpressionSyntax cast:
                return TryValue(cast.Expression, out value);
            case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.NumericLiteralExpression):
                value = literal.Token.Value;
                return true;
            case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression)
                || literal.IsKind(SyntaxKind.CharacterLiteralExpression):
                value = literal.Token.ValueText;
                return true;
            case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.TrueLiteralExpression):
                value = true;
                return true;
            case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.FalseLiteralExpression):
                value = false;
                return true;
            case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.NullLiteralExpression)
                || literal.IsKind(SyntaxKind.DefaultLiteralExpression):
                // #68: DateTime since = default; is a parameter with no value yet.
                return true;
            case DefaultExpressionSyntax:
                return true;
            case PrefixUnaryExpressionSyntax negative when negative.IsKind(SyntaxKind.UnaryMinusExpression)
                && TryValue(negative.Operand, out var operand) && operand is IConvertible:
                value = operand switch
                {
                    int i => -i,
                    long l => -l,
                    decimal m => -m,
                    double d => -d,
                    float f => -f,
                    _ => null,
                };
                return value is not null;
            case BaseObjectCreationExpressionSyntax creation when TryDate(creation, out var date):
                value = date;
                return true;
            default:
                return false;
        }
    }

    /// <summary><c>new DateTime(year, month, day)</c>, optionally with hour, minute and second, all numbers.</summary>
    internal static bool TryDate(BaseObjectCreationExpressionSyntax creation, out DateTime date)
    {
        date = default;
        if (creation is ObjectCreationExpressionSyntax named && RightName(named.Type) != "DateTime")
        {
            return false;
        }

        var parts = new List<int>();
        foreach (var argument in creation.ArgumentList?.Arguments ?? default)
        {
            if (argument.Expression is not LiteralExpressionSyntax { Token.Value: int part })
            {
                return false;
            }

            parts.Add(part);
        }

        if (parts.Count is not (3 or 6))
        {
            return false;
        }

        try
        {
            date = parts.Count == 3
                ? new DateTime(parts[0], parts[1], parts[2], 0, 0, 0, DateTimeKind.Unspecified)
                : new DateTime(parts[0], parts[1], parts[2], parts[3], parts[4], parts[5], DateTimeKind.Unspecified);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }
}
