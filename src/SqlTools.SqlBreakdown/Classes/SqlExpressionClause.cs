using System.Text;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.SqlBreakdown.Classes;

/// <summary>
/// Represents a SQL clause that can be parsed into Expression objects.
/// Used for SELECT and WHERE clauses that contain expressions.
/// </summary>
public class SqlExpressionClause : SqlClause, ISqlExpressionClause
{
    // Null when the clause was made from text, until a property that holds a list of columns takes it.
    private bool? _splitOnComma;

    /// <summary>
    /// Initializes a new instance of the <see cref="SqlExpressionClause"/> class.
    /// </summary>
    /// <param name="splitOnComma">
    /// If true, splits the clause on commas (for SELECT clauses with multiple columns).
    /// If false, treats the entire clause as a single expression (for WHERE clauses).
    /// </param>
    public SqlExpressionClause(bool splitOnComma = false)
    {
        _splitOnComma = splitOnComma;
        Clause = string.Empty;
    }

    /// <summary>Makes a clause from its text, as in <c>query.WhereClause = "c.IsActive = 1";</c>.</summary>
    /// <param name="text">The text. Null makes an empty clause.</param>
    /// <returns>The clause, with no comment.</returns>
    public static implicit operator SqlExpressionClause(string? text) => FromString(text);

    /// <summary>Makes a clause from its text, for languages without implicit conversions.</summary>
    /// <param name="text">The text. Null makes an empty clause.</param>
    /// <returns>The clause, with no comment.</returns>
    public static new SqlExpressionClause FromString(string? text) => new SqlExpressionClause { _splitOnComma = null, Clause = text ?? string.Empty };

    /// <summary>
    /// Treats a clause made from text as a list of columns, as SELECT and GROUP BY are. The properties that hold such a
    /// list call this, because text alone doesn't say which it is. A clause made with the constructor keeps what it was given.
    /// </summary>
    /// <returns>This clause.</returns>
    public SqlExpressionClause AsColumnList()
    {
        _splitOnComma ??= true;
        return this;
    }

    /// <summary>
    /// Parses the clause into one or more Expression objects.
    /// </summary>
    /// <param name="parser">The statement expression parser to use for parsing.</param>
    /// <returns>An enumerable collection of parsed Expression objects.</returns>
    /// <exception cref="FormatException">Thrown when the clause cannot be parsed.</exception>
    public IEnumerable<Expression> GetExpressions(IStatementExpressionParser parser)
    {
        if (string.IsNullOrWhiteSpace(Clause))
        {
            return Enumerable.Empty<Expression>();
        }

        var expressions = new List<Expression>();

        if (_splitOnComma == true)
        {
            // Split SELECT clause by commas (respecting parentheses and quoted strings)
            var items = SplitOnComma(Clause);

            foreach (var item in items)
            {
                if (string.IsNullOrWhiteSpace(item))
                {
                    continue;
                }

                try
                {
                    var expression = parser.Parse(item.Trim());
                    expressions.Add(expression);
                }
                catch (Exception ex)
                {
                    throw new FormatException($"Failed to parse expression '{item}': {ex.Message}", ex);
                }
            }
        }
        else
        {
            // Parse entire clause as single expression (for WHERE, HAVING, etc.)
            try
            {
                var expression = parser.Parse(Clause);
                expressions.Add(expression);
            }
            catch (Exception ex)
            {
                throw new FormatException($"Failed to parse expression: {ex.Message}", ex);
            }
        }

        return expressions;
    }

    /// <summary>
    /// Splits a clause by commas while respecting parentheses, quotes, and brackets.
    /// </summary>
    /// <param name="clause">The clause to split.</param>
    /// <returns>An enumerable collection of individual items.</returns>
    private static List<string> SplitOnComma(string clause)
    {
        var items = new List<string>();
        var current = new StringBuilder();
        var state = new SplitScanState();

        for (int i = 0; i < clause.Length; i++)
        {
            var ch = clause[i];

            // #234: a comma or an apostrophe in $$...$$ or q'[...]' is text.
            if (!state.InsideDelimiter && SqlTextSpans.EndOfPrefixedString(clause, i) is var end && end > i)
            {
                current.Append(clause, i, end - i);
                i = end - 1;
                continue;
            }

            // Handle escape sequences
            if (i < clause.Length - 1 && ch == '\\')
            {
                current.Append(ch);
                current.Append(clause[++i]);
                continue;
            }

            state.UpdateForCharacter(ch);

            // Split on comma only when not inside quotes, brackets, or parentheses
            if (ch == ',' && !state.InsideDelimiter && state.ParenDepth == 0)
            {
                items.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(ch);
            }
        }

        // Add the last item
        if (current.Length > 0)
        {
            items.Add(current.ToString());
        }

        return items;
    }

    /// <summary>
    /// Tracks quote, bracket, and parenthesis nesting while scanning a clause character by character,
    /// so the splitter knows when a comma is at the top level.
    /// </summary>
    private struct SplitScanState
    {
        public int ParenDepth;
        public bool InSingleQuote;
        public bool InDoubleQuote;
        public bool InBracket;

        /// <summary>Gets whether the scanner is currently inside a quoted string or bracketed identifier.</summary>
        public readonly bool InsideDelimiter => InSingleQuote || InDoubleQuote || InBracket;

        /// <summary>Updates the quote/bracket states and parenthesis depth for the given character.</summary>
        public void UpdateForCharacter(char ch)
        {
            // Toggle quote/bracket states
            if (ch == '\'' && !InDoubleQuote && !InBracket)
            {
                InSingleQuote = !InSingleQuote;
            }
            else if (ch == '"' && !InSingleQuote && !InBracket)
            {
                InDoubleQuote = !InDoubleQuote;
            }
            else if (ch == '[' && !InSingleQuote && !InDoubleQuote)
            {
                InBracket = true;
            }
            else if (ch == ']' && InBracket && !InSingleQuote && !InDoubleQuote)
            {
                InBracket = false;
            }

            // Track parenthesis depth only when outside quotes/brackets
            if (!InsideDelimiter)
            {
                if (ch == '(')
                {
                    ParenDepth++;
                }
                else if (ch == ')')
                {
                    ParenDepth--;
                }
            }
        }
    }
}

