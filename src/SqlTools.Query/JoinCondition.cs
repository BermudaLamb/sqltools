using System.Globalization;
using System.Text;

namespace SqlTools.Query;

/// <summary>
/// The ON of a join, read from text such as <c>o.CustomerId = c.CustomerId AND o.Region = 'East'</c>: columns
/// and literals compared with =, &lt;&gt;, !=, &lt;, &lt;=, &gt; or &gt;=, and joined with AND. It's read rather than
/// copied into the SQL, so each column can be written as its dialect quotes it.
/// </summary>
internal static class JoinCondition
{
    internal enum TermKind
    {
        Column,
        Number,
        Text,
    }

    internal sealed record Term(TermKind Kind, string Value);

    internal sealed record Comparison(Term Left, string Operator, Term Right);

    private static readonly string[] Operators = ["<>", "!=", "<=", ">=", "=", "<", ">"];

    internal static void Check(string on, string parameter)
    {
        if (TryRead(on, out _, out var problem))
        {
            return;
        }

        throw new ArgumentException(problem, parameter);
    }

    internal static bool TryRead(string on, out List<Comparison> comparisons, out string problem)
    {
        comparisons = [];
        problem = string.Empty;
        var tokens = Tokens(on);
        if (tokens is null)
        {
            problem = Shape(on);
            return false;
        }

        var i = 0;
        while (true)
        {
            if (i + 3 > tokens.Count)
            {
                problem = Shape(on);
                return false;
            }

            var left = AsTerm(tokens[i]);
            var op = tokens[i + 1];
            var right = AsTerm(tokens[i + 2]);
            if (left is null || right is null || !Operators.Contains(op) || (left.Kind != TermKind.Column && right.Kind != TermKind.Column))
            {
                problem = Shape(on);
                return false;
            }

            comparisons.Add(new Comparison(left, op == "!=" ? "<>" : op, right));
            i += 3;
            if (i == tokens.Count)
            {
                return true;
            }

            if (!string.Equals(tokens[i], "AND", StringComparison.OrdinalIgnoreCase) || i + 1 == tokens.Count)
            {
                problem = Shape(on);
                return false;
            }

            i++;
        }
    }

    private static string Shape(string on) =>
        $"A join's ON is columns compared, joined with AND, such as o.CustomerId = c.CustomerId; not '{on}'.";

    private static Term? AsTerm(string token)
    {
        if (token.Length >= 2 && token[0] == '\'' && token[^1] == '\'')
        {
            return new Term(TermKind.Text, token[1..^1].Replace("''", "'", StringComparison.Ordinal));
        }

        if (decimal.TryParse(token, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _))
        {
            return new Term(TermKind.Number, token);
        }

        if (string.Equals(token, "AND", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return SqlNames.Parts(token, 2) is not null ? new Term(TermKind.Column, token) : null;
    }

    /// <summary>The text's words, operators and quoted strings; null when it has anything else.</summary>
    private static List<string>? Tokens(string text)
    {
        var tokens = new List<string>();
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            if (char.IsWhiteSpace(c))
            {
                i++;
            }
            else if (c == '\'')
            {
                var end = i + 1;
                var value = new StringBuilder("'");
                while (true)
                {
                    if (end >= text.Length)
                    {
                        return null;
                    }

                    if (text[end] == '\'' && end + 1 < text.Length && text[end + 1] == '\'')
                    {
                        value.Append("''");
                        end += 2;
                    }
                    else if (text[end] == '\'')
                    {
                        break;
                    }
                    else
                    {
                        value.Append(text[end]);
                        end++;
                    }
                }

                tokens.Add(value.Append('\'').ToString());
                i = end + 1;
            }
            else if (c is '<' or '>' or '=' or '!')
            {
                var two = i + 1 < text.Length ? text.Substring(i, 2) : string.Empty;
                var op = Operators.Contains(two) ? two : c.ToString();
                if (op == "!")
                {
                    return null;
                }

                tokens.Add(op);
                i += op.Length;
            }
            else if (char.IsAsciiLetterOrDigit(c) || c is '_' or '$' or '.' or '-')
            {
                var start = i;
                while (i < text.Length && (char.IsAsciiLetterOrDigit(text[i]) || text[i] is '_' or '$' or '.' || (text[i] == '-' && i == start)))
                {
                    i++;
                }

                tokens.Add(text[start..i]);
            }
            else
            {
                return null;
            }
        }

        return tokens;
    }
}
