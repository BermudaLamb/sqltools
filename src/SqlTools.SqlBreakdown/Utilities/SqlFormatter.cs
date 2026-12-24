using System.Text;

namespace SqlTools.SqlBreakdown.Utilities;

/// <summary>
/// Lays out SQL in one consistent, readable shape, whatever shape it came in (#91).
/// </summary>
/// <remarks>
/// <para>
/// Each clause keyword starts a line, with its items on the lines below, one indent in: one SELECT,
/// GROUP BY or ORDER BY item per line, each JOIN on its own line with its ON, and each AND or OR of
/// WHERE, HAVING and QUALIFY on its own line. DISTINCT and TOP stay on SELECT's line, and LIMIT,
/// OFFSET and FETCH on their own. A subquery or a CTE's body is indented inside its parentheses.
/// </para>
/// <para>
/// CASE, BETWEEN … AND, function calls and window specifications such as
/// <c>OVER (PARTITION BY … ORDER BY …)</c> stay on one line. Keywords are upper-cased; names,
/// functions, parameters, literals and comments are kept as written. The SQL isn't validated:
/// anything the formatter doesn't recognise is written as it came, with single spaces.
/// </para>
/// </remarks>
public static class SqlFormatter
{
    /// <summary>The indent for one level: four spaces.</summary>
    public const string DefaultIndent = "    ";

    /// <summary>
    /// Lays out <paramref name="sql"/> one clause per line, with its items indented below it.
    /// </summary>
    /// <param name="sql">The SQL: one statement or several, in any dialect the library reads.</param>
    /// <param name="indent">The indent for one level.</param>
    /// <returns>The formatted SQL, its lines joined with <see cref="Environment.NewLine"/>; empty for blank SQL.</returns>
    public static string Format(string? sql, string indent = DefaultIndent) => Format(sql, SqlTextRules.None, indent);

    /// <summary>
    /// Lays out <paramref name="sql"/> as the other overload does, reading its strings and comments by a dialect's
    /// rules, so they're kept as written (#240).
    /// </summary>
    /// <param name="sql">The SQL: one statement or several.</param>
    /// <param name="rules">What the dialect's strings and comments have beyond standard SQL.</param>
    /// <param name="indent">The indent for one level.</param>
    /// <returns>The formatted SQL, its lines joined with <see cref="Environment.NewLine"/>; empty for blank SQL.</returns>
    public static string Format(string? sql, SqlTextRules rules, string indent = DefaultIndent)
        => string.IsNullOrWhiteSpace(sql)
            ? string.Empty
            : new Layout(SqlFormatterTokenizer.Tokenize(sql, SqlFormatterTokenizer.ReaderFor(rules)), indent ?? DefaultIndent).Write();

    /// <summary>
    /// Lays out MySQL as <see cref="Format(string?, string)"/> does, by its own rules (#214): <c>#</c> starts a comment, a backslash
    /// escapes in <c>'…'</c> and <c>"…"</c>, and <c>&lt;=&gt;</c>, <c>:=</c>, <c>&amp;&amp;</c>, <c>&lt;&lt;</c> and
    /// <c>&gt;&gt;</c> are operators.
    /// </summary>
    /// <param name="sql">The MySQL: one statement or several.</param>
    /// <param name="indent">The indent for one level.</param>
    /// <returns>The formatted SQL, its lines joined with <see cref="Environment.NewLine"/>; empty for blank SQL.</returns>
    public static string FormatMySql(string? sql, string indent = DefaultIndent)
        => string.IsNullOrWhiteSpace(sql)
            ? string.Empty
            : new Layout(SqlFormatterTokenizer.Tokenize(sql, SqlFormatterTokenizer.ReadMySql), indent ?? DefaultIndent).Write();

    /// <summary>
    /// Lays out SQLite as <see cref="Format(string?, string)"/> does, by its own rules (#225): <c>?1</c> and <c>$name</c> are
    /// parameters, <c>==</c>, <c>&lt;&lt;</c> and <c>&gt;&gt;</c> are operators, <c>[…]</c> is always a name that ends
    /// at its first <c>]</c>, and a number can have <c>_</c> between its digits.
    /// </summary>
    /// <param name="sql">The SQLite SQL: one statement or several.</param>
    /// <param name="indent">The indent for one level.</param>
    /// <returns>The formatted SQL, its lines joined with <see cref="Environment.NewLine"/>; empty for blank SQL.</returns>
    public static string FormatSqlite(string? sql, string indent = DefaultIndent)
        => string.IsNullOrWhiteSpace(sql)
            ? string.Empty
            : new Layout(SqlFormatterTokenizer.Tokenize(sql, SqlFormatterTokenizer.ReadSqlite), indent ?? DefaultIndent).Write();

    private static readonly HashSet<string> AlwaysKeywords = new(StringComparer.Ordinal)
    {
        "SELECT", "DISTINCT", "TOP", "PERCENT", "FROM", "WHERE", "GROUP", "BY", "HAVING", "ORDER", "ASC", "DESC",
        "LIMIT", "OFFSET", "FETCH", "JOIN", "INNER", "LEFT", "RIGHT", "FULL", "OUTER", "CROSS", "APPLY", "NATURAL",
        "ON", "USING", "AND", "OR", "NOT", "IN", "IS", "NULL", "LIKE", "ILIKE", "RLIKE", "BETWEEN", "EXISTS", "AS",
        "CASE", "WHEN", "THEN", "ELSE", "END", "UNION", "ALL", "EXCEPT", "INTERSECT", "MINUS", "WITH", "RECURSIVE",
        "QUALIFY", "OVER", "PARTITION", "WITHIN", "LATERAL", "INTO", "VALUES", "INSERT", "UPDATE", "DELETE", "SET",
        "MERGE", "MATCHED", "ESCAPE", "ANY", "SOME", "INTERVAL", "TRUE", "FALSE", "COLLATE", "PIVOT", "UNPIVOT",
        "FOR", "DECLARE",
    };

    /// <summary>Clauses whose items go one per line, split at their commas.</summary>
    private static bool SplitsOnComma(string? clause) =>
        clause is "SELECT" or "FROM" or "GROUP BY" or "ORDER BY" or "WITH" or "VALUES" or "SET";

    /// <summary>Clauses whose conditions go one per line, split before AND and OR.</summary>
    private static bool SplitsOnAndOr(string? clause) => clause is "WHERE" or "HAVING" or "QUALIFY";

    /// <summary>Clauses whose items go on the lines below the keyword, not on its line.</summary>
    private static bool IsBlockClause(string clause) =>
        SplitsOnComma(clause) || SplitsOnAndOr(clause);

    private static bool IsSetOperator(string word) => word is "UNION" or "EXCEPT" or "INTERSECT" or "MINUS";

    private static bool IsJoinWord(string? word) =>
        word is "JOIN" or "INNER" or "LEFT" or "RIGHT" or "FULL" or "CROSS" or "NATURAL" or "OUTER" or "KEY";

    /// <summary>A query, or a pair of parentheses, being written.</summary>
    private sealed class Context
    {
        /// <summary>Whether this holds a query (the whole SQL, or a subquery), not an expression.</summary>
        public bool IsQuery { get; init; }

        /// <summary>The level this query's clause keywords are written at.</summary>
        public int Base { get; init; }

        /// <summary>The level of the line a subquery's opening parenthesis is on, where its closing one goes.</summary>
        public int OpenLevel { get; init; }

        /// <summary>Whether these parentheses hold TOP's count, which stays on SELECT's line.</summary>
        public bool HoldsHead { get; init; }

        public string? Clause { get; set; }

        public int CaseDepth { get; set; }

        public bool BetweenOpen { get; set; }

        /// <summary>Whether TOP's count is still to come, to keep on SELECT's line.</summary>
        public bool TopArg { get; set; }
    }

    private readonly record struct Written(SqlTokenKind Kind, string Text, bool IsKeyword, bool IsUnary);

    private sealed class Layout
    {
        private readonly List<SqlToken> _tokens;
        private readonly string _indent;
        private readonly List<string> _lines = [];
        private readonly StringBuilder _line = new();
        private readonly Stack<Context> _contexts = new();
        private int _level;
        private int? _pendingBreak;
        private Context? _head;
        private Written? _last;

        public Layout(List<SqlToken> tokens, string indent)
        {
            _tokens = tokens;
            _indent = indent;
        }

        public string Write()
        {
            _contexts.Push(new Context { IsQuery = true });
            for (var i = 0; i < _tokens.Count; i++)
            {
                i = Step(i);
            }

            Flush();
            while (_lines.Count > 0 && _lines[^1].Length == 0)
            {
                _lines.RemoveAt(_lines.Count - 1);
            }

            return string.Join(Environment.NewLine, _lines);
        }

        /// <summary>Writes the token at <paramref name="i"/>, and returns the index of the last token it used.</summary>
        private int Step(int i)
        {
            var token = _tokens[i];
            var context = _contexts.Peek();
            switch (token.Kind)
            {
                case SqlTokenKind.LineComment:
                    WriteLineComment(token);
                    return i;
                case SqlTokenKind.Word:
                    return StepWord(i, token, context);
                case SqlTokenKind.Punctuation:
                    StepPunctuation(i, token, context);
                    return i;
                default:
                    Append(token, token.Text, keyword: false, Hold(i, string.Empty, keyword: false));
                    if (token.Kind is SqlTokenKind.Number or SqlTokenKind.Parameter && _head is { TopArg: true } && _contexts.Peek() == _head)
                    {
                        _head.TopArg = false;
                    }

                    return i;
            }
        }

        private int StepWord(int i, SqlToken token, Context context)
        {
            var upper = token.Text.ToUpperInvariant();
            if (!IsKeyword(i, upper))
            {
                Append(token, token.Text, keyword: false, Hold(i, upper, keyword: false));
                return i;
            }

            if (context.IsQuery && context.CaseDepth == 0)
            {
                var used = TryClause(i, upper, context);
                if (used >= 0)
                {
                    return i + used;
                }
            }

            switch (upper)
            {
                case "CASE":
                    context.CaseDepth++;
                    break;
                case "END" when context.CaseDepth > 0:
                    context.CaseDepth--;
                    break;
                case "BETWEEN":
                    context.BetweenOpen = true;
                    break;
            }

            if (upper == "AND" && context.BetweenOpen)
            {
                context.BetweenOpen = false;
            }
            else if ((upper is "AND" or "OR" && context.IsQuery && context.CaseDepth == 0 && SplitsOnAndOr(context.Clause))
                || StartsJoin(i, upper, context))
            {
                // A condition or a join starts its own line under the clause.
                ResolveBreak();
                NewLine(context.Base + 1);
            }

            var hold = Hold(i, upper, keyword: true);
            Append(token, upper, keyword: true, hold);
            if (upper is "TOP" or "AT" && hold && _head is not null)
            {
                _head.TopArg = true;
            }

            return i;
        }

        // The clause the keyword at i starts, given the keyword after it and the clause it's in; null if none.
        private string? ClauseAt(int i, string upper, string? next, Context context) => upper switch
        {
            "SELECT" or "WHERE" or "HAVING" or "QUALIFY" or "LIMIT" or "OFFSET" or "FETCH" or "VALUES" => upper,
            "FROM" when PrevUpper(i) != "DISTINCT" => upper,
            "GROUP" or "ORDER" when next == "BY" => upper + " BY",
            "UNION" or "EXCEPT" or "INTERSECT" or "MINUS" => upper,
            "WITH" when context.Clause is null => upper,
            "SET" when context.Clause == "UPDATE" => upper,
            "INSERT" or "UPDATE" or "DELETE" or "MERGE" when context.Clause is null or "WITH" => upper,
            _ => null,
        };

        /// <summary>
        /// Starts a clause if the keyword at <paramref name="i"/> is one, and returns how many tokens
        /// after it the clause's keyword used (BY, ALL); -1 if it isn't a clause.
        /// </summary>
        private int TryClause(int i, string upper, Context context)
        {
            var next = NextUpper(i);
            var clause = ClauseAt(i, upper, next, context);
            if (clause is null)
            {
                return -1;
            }

            _pendingBreak = null;
            _head = null;
            NewLine(context.Base);
            Append(_tokens[i], upper, keyword: true, hold: true);

            var used = 0;
            if (clause.EndsWith(" BY", StringComparison.Ordinal) || IsSetOperator(upper) && next is "ALL" or "DISTINCT")
            {
                Append(_tokens[i + 1], next!, keyword: true, hold: true);
                used = 1;
            }

            context.Clause = clause;
            context.BetweenOpen = false;
            if (IsBlockClause(clause))
            {
                _pendingBreak = context.Base + 1;
                if (clause is "SELECT" or "WITH")
                {
                    _head = context;
                }
            }
            else if (IsSetOperator(upper))
            {
                _pendingBreak = context.Base;
            }

            return used;
        }

        private void StepPunctuation(int i, SqlToken token, Context context)
        {
            switch (token.Text)
            {
                case "(":
                    {
                        var holdsHead = _head is { TopArg: true } && context == _head;
                        Append(token, "(", keyword: false, Hold(i, "(", keyword: false));
                        _contexts.Push(NextUpper(i) is "SELECT" or "WITH"
                            ? new Context { IsQuery = true, OpenLevel = _level, Base = _level + 1 }
                            : new Context { Base = context.Base, HoldsHead = holdsHead });
                        break;
                    }
                case ")":
                    CloseParenthesis(i, token);
                    break;
                case ",":
                    Append(token, ",", keyword: false, Hold(i, ",", keyword: false));
                    if (context.IsQuery && context.CaseDepth == 0 && SplitsOnComma(context.Clause))
                    {
                        _pendingBreak = context.Base + 1;
                    }

                    break;
                case ";":
                    EndStatement(token);
                    break;
                default:
                    Append(token, token.Text, keyword: false, Hold(i, token.Text, keyword: false));
                    break;
            }
        }

        private void CloseParenthesis(int i, SqlToken token)
        {
            if (_contexts.Count == 1)
            {
                Append(token, ")", keyword: false, hold: false);
                return;
            }

            var closing = _contexts.Pop();
            if (closing.IsQuery)
            {
                _pendingBreak = null;
                _head = null;
                NewLine(closing.OpenLevel);
                Append(token, ")", keyword: false, hold: true);
            }
            else
            {
                Append(token, ")", keyword: false, Hold(i, ")", keyword: false));
            }

            if (closing.HoldsHead && _head is not null)
            {
                _head.TopArg = false;
            }
        }

        // A semicolon ends the statement: back to the outermost context, with a blank line after.
        private void EndStatement(SqlToken token)
        {
            Append(token, ";", keyword: false, hold: true);
            while (_contexts.Count > 1)
            {
                _contexts.Pop();
            }

            var root = _contexts.Peek();
            root.Clause = null;
            root.CaseDepth = 0;
            root.BetweenOpen = false;
            _pendingBreak = null;
            _head = null;
            Flush();
            if (_lines.Count > 0 && _lines[^1].Length > 0)
            {
                _lines.Add(string.Empty);
            }

            _level = 0;
        }

        private void WriteLineComment(SqlToken token)
        {
            if (token.LineBefore || _line.Length == 0)
            {
                ResolveBreak();
                Flush();
            }
            else
            {
                _line.Append(' ');
            }

            _line.Append(token.Text);
            Flush();
        }

        private bool StartsJoin(int i, string upper, Context context)
        {
            if (!context.IsQuery || context.CaseDepth > 0 || context.Clause != "FROM" || !IsJoinWord(upper))
            {
                return false;
            }

            if (upper == "OUTER" && NextUpper(i) != "APPLY")
            {
                return false;
            }

            return !IsJoinWord(PrevUpper(i));
        }

        /// <summary>Whether the token stays on SELECT's line: DISTINCT, TOP and its count, WITH TIES.</summary>
        private bool Hold(int i, string upper, bool keyword) =>
            _head is not null
            && (_head.TopArg
                || keyword && (upper is "DISTINCT" or "ALL" or "TOP" or "PERCENT" or "TIES" or "RECURSIVE" or "START" or "AT"
                               || upper == "WITH" && NextUpper(i) == "TIES"));

        private bool IsKeyword(int i, string upper)
        {
            var previous = i > 0 ? _tokens[i - 1] : (SqlToken?)null;
            var following = i + 1 < _tokens.Count ? _tokens[i + 1] : (SqlToken?)null;

            // A name after a dot or a path's colon, or before a dot, is never a keyword: o.Order, Order.Id.
            if (previous is { Kind: SqlTokenKind.Punctuation, Text: "." } or { Kind: SqlTokenKind.Operator, Text: ":" }
                || following is { Kind: SqlTokenKind.Punctuation, Text: "." })
            {
                return false;
            }

            // LEFT( and RIGHT( are the functions.
            if (upper is "LEFT" or "RIGHT" && following is { Text: "(" })
            {
                return false;
            }

            return AlwaysKeywords.Contains(upper) || IsContextualKeyword(i, upper, previous);
        }

        // Words that are keywords only beside certain others: FETCH NEXT, NULLS LAST, ROWS BETWEEN, WITH TIES, and
        // SQL Anywhere's KEY JOIN and TOP n START AT m.
        private bool IsContextualKeyword(int i, string upper, SqlToken? previous)
        {
            var prev = PrevUpper(i);
            var next = NextUpper(i);
            var prevIsCount = previous is { Kind: SqlTokenKind.Number or SqlTokenKind.Parameter };
            return upper switch
            {
                "NEXT" => prev == "FETCH",
                "FIRST" => prev is "FETCH" or "NULLS",
                "LAST" => prev == "NULLS",
                "ROW" or "ROWS" => prevIsCount || prev is "NEXT" or "FIRST" or "CURRENT" || next is "BETWEEN" or "UNBOUNDED" or "CURRENT" or "ONLY",
                "RANGE" => next is "BETWEEN" or "UNBOUNDED" or "CURRENT",
                "ONLY" => prev is "ROW" or "ROWS",
                "NULLS" => next is "FIRST" or "LAST",
                "UNBOUNDED" => next is "PRECEDING" or "FOLLOWING",
                "PRECEDING" or "FOLLOWING" => prev == "UNBOUNDED" || prevIsCount,
                "CURRENT" => next == "ROW",
                "TIES" => prev == "WITH",
                "KEY" => next == "JOIN",
                "START" => next == "AT",
                "AT" => prev == "START",
                _ => false,
            };
        }

        private string? PrevUpper(int i) => i > 0 ? _tokens[i - 1].Text.ToUpperInvariant() : null;

        private string? NextUpper(int i) => i + 1 < _tokens.Count ? _tokens[i + 1].Text.ToUpperInvariant() : null;

        private void ResolveBreak()
        {
            if (_pendingBreak is { } level)
            {
                _pendingBreak = null;
                _head = null;
                NewLine(level);
            }
        }

        private void NewLine(int level)
        {
            Flush();
            _level = level;
        }

        private void Flush()
        {
            if (_line.Length == 0)
            {
                return;
            }

            var text = _line.ToString().TrimEnd();
            _line.Clear();
            var lead = new StringBuilder();
            for (var n = 0; n < _level; n++)
            {
                lead.Append(_indent);
            }

            _lines.Add(lead.Append(text).ToString());
        }

        private void Append(SqlToken token, string text, bool keyword, bool hold)
        {
            if (!hold)
            {
                ResolveBreak();
            }

            var unary = token.Kind == SqlTokenKind.Operator && text is "-" or "+" && IsUnaryPosition();
            if (_line.Length > 0 && NeedsSpace(token, text))
            {
                _line.Append(' ');
            }

            _line.Append(text);
            _last = new Written(token.Kind, text, keyword, unary);
        }

        private bool IsUnaryPosition() =>
            _last is not { } last
            || last.Kind == SqlTokenKind.Operator
            || last is { Kind: SqlTokenKind.Punctuation, Text: "(" or "," }
            || last.IsKeyword && last.Text is not ("END" or "NULL" or "TRUE" or "FALSE");

        private bool NeedsSpace(SqlToken token, string text)
        {
            if (_last is not { } last || last.IsUnary)
            {
                return false;
            }

            if (last is { Kind: SqlTokenKind.Punctuation, Text: "(" or "." or "[" } or { Kind: SqlTokenKind.Operator, Text: "::" or ":" })
            {
                return false;
            }

            if (token.Kind == SqlTokenKind.Punctuation && text is ")" or "," or ";" or "." or "]" or "["
                || token.Kind == SqlTokenKind.Operator && text is "::" or ":")
            {
                return false;
            }

            return token.Kind != SqlTokenKind.Punctuation || text != "(" || SpaceBeforeParenthesis(last, token);
        }

        // IN (, AS (, OVER (: a space. COUNT(, GETDATE(): as written, which is usually none.
        private static bool SpaceBeforeParenthesis(Written last, SqlToken token)
        {
            if (last.IsKeyword)
            {
                return true;
            }

            var afterName = last.Kind is SqlTokenKind.Word or SqlTokenKind.Name || last.Text is ")" or "]";
            return !afterName || token.SpaceBefore;
        }
    }
}

/// <summary>A kind of <see cref="SqlToken"/>.</summary>
internal enum SqlTokenKind
{
    Word,
    Name,
    Text,
    Number,
    Parameter,
    LineComment,
    BlockComment,
    Punctuation,
    Operator,
}

/// <summary>A piece of SQL, and whether space or a line break came before it.</summary>
internal readonly record struct SqlToken(SqlTokenKind Kind, string Text, bool SpaceBefore, bool LineBefore);

/// <summary>Splits SQL into <see cref="SqlToken"/>s for <see cref="SqlFormatter"/>; whitespace is dropped.</summary>
internal static class SqlFormatterTokenizer
{
    private static readonly string[] Operators = ["->>", "#>>", "<>", "!=", ">=", "<=", "||", "=>", "->", "#>", "@>", "<@", "!<", "!>"];

    // Only in MySQL (#214).
    private static readonly string[] MySqlOperators = ["<=>", ":=", "&&", "<<", ">>"];

    // Only in SQLite (#225).
    private static readonly string[] SqliteOperators = ["==", "<<", ">>"];

    /// <summary>Reads what a dialect has its own way at <paramref name="i"/>, moving past it; null for the rest.</summary>
    public delegate SqlTokenKind? DialectReader(string sql, ref int i);

    public static List<SqlToken> Tokenize(string sql, DialectReader? readOwn = null)
    {
        var tokens = new List<SqlToken>();
        var space = false;
        var line = false;
        var i = 0;
        while (i < sql.Length)
        {
            var c = sql[i];
            if (char.IsWhiteSpace(c))
            {
                space = true;
                line |= c == '\n';
                i++;
                continue;
            }

            var start = i;
            var kind = readOwn?.Invoke(sql, ref i) ?? Read(sql, ref i, tokens, space);
            var text = sql[start..i];
            if (kind == SqlTokenKind.LineComment)
            {
                text = text.TrimEnd();
            }

            tokens.Add(new SqlToken(kind, text, space, line));
            space = false;
            line = false;
        }

        return tokens;
    }

    // Strings in a form of a dialect's own, and what the rules say: # comments and backslashes in strings (#240).
    public static DialectReader ReaderFor(SqlTextRules rules) => (string sql, ref int i) =>
    {
        var end = SqlTextSpans.EndOfDialectText(sql, i, rules);
        if (end > i)
        {
            i = end;
            return SqlTokenKind.Text;
        }

        if (sql[i] == '#' && rules.HasFlag(SqlTextRules.HashComments))
        {
            var lineEnd = sql.IndexOf('\n', i);
            i = lineEnd < 0 ? sql.Length : lineEnd;
            return SqlTokenKind.LineComment;
        }

        if (sql[i] == '\'' && rules.HasFlag(SqlTextRules.BackslashEscapes))
        {
            i = Quoted(sql, i, '\'', backslashes: true);
            return SqlTokenKind.Text;
        }

        return null;
    };

    // What MySQL reads its own way: # comments, strings, a -- that isn't a comment, and its operators; null for the rest.
    public static SqlTokenKind? ReadMySql(string sql, ref int i)
    {
        var c = sql[i];
        if (c == '#')
        {
            var end = sql.IndexOf('\n', i);
            i = end < 0 ? sql.Length : end;
            return SqlTokenKind.LineComment;
        }

        // N'…' and X'…' too: the letter is part of the string.
        var quote = "NnXxBb".Contains(c) && i + 1 < sql.Length && sql[i + 1] == '\'' ? i + 1 : i;
        if (sql[quote] is '\'' or '"')
        {
            i = Quoted(sql, quote, sql[quote], backslashes: true);
            return SqlTokenKind.Text;
        }

        // a--1 takes -1 from a: a comment has white space after its --.
        if (c == '-' && i + 2 < sql.Length && sql[i + 1] == '-' && !char.IsWhiteSpace(sql[i + 2]))
        {
            i++;
            return SqlTokenKind.Operator;
        }

        return ReadOperator(sql, ref i, MySqlOperators);
    }

    // What SQLite reads its own way: its parameters, names in brackets, numbers and operators; null for the rest.
    public static SqlTokenKind? ReadSqlite(string sql, ref int i)
    {
        var c = sql[i];
        if (c == '?' || (c == '$' && i + 1 < sql.Length && IsWordStart(sql[i + 1])))
        {
            i = WordEnd(sql, i + 1);
            return SqlTokenKind.Parameter;
        }

        if (c == '[')
        {
            var close = sql.IndexOf(']', i);
            i = close < 0 ? sql.Length : close + 1;
            return SqlTokenKind.Name;
        }

        if (char.IsDigit(c))
        {
            i = NumberEnd(sql, i);
            while (i + 1 < sql.Length && sql[i] == '_' && char.IsLetterOrDigit(sql[i + 1]))
            {
                i = NumberEnd(sql, i + 1);
            }

            return SqlTokenKind.Number;
        }

        return ReadOperator(sql, ref i, SqliteOperators);
    }

    // The operator of the list that starts at i; null when none does.
    private static SqlTokenKind? ReadOperator(string sql, ref int i, string[] operators)
    {
        var at = i;
        var match = Array.Find(operators, op => string.CompareOrdinal(sql, at, op, 0, op.Length) == 0);
        i += match?.Length ?? 0;
        return match is null ? null : SqlTokenKind.Operator;
    }

    private static SqlTokenKind Read(string sql, ref int i, List<SqlToken> tokens, bool space)
    {
        var c = sql[i];
        var next = i + 1 < sql.Length ? sql[i + 1] : '\0';
        var afterValue = !space && tokens.Count > 0 && IsValue(tokens[^1]);

        if (ReadComment(sql, ref i, c, next) is { } comment)
        {
            return comment;
        }

        if (ReadMarked(sql, ref i, c, next, afterValue) is { } marked)
        {
            return marked;
        }

        if (char.IsDigit(c) || c == '.')
        {
            i = NumberEnd(sql, i);
            return SqlTokenKind.Number;
        }

        if (IsWordStart(c))
        {
            return ReadWord(sql, ref i, c);
        }

        if (ReadOperator(sql, ref i, Operators) is { } known)
        {
            return known;
        }

        i++;
        return SqlTokenKind.Operator;
    }

    // A -- or /* comment starting at i; null when none does.
    private static SqlTokenKind? ReadComment(string sql, ref int i, char c, char next)
    {
        if (c == '-' && next == '-')
        {
            var end = sql.IndexOf('\n', i);
            i = end < 0 ? sql.Length : end;
            return SqlTokenKind.LineComment;
        }

        if (c == '/' && next == '*')
        {
            var end = sql.IndexOf("*/", i + 2, StringComparison.Ordinal);
            i = end < 0 ? sql.Length : end + 2;
            return SqlTokenKind.BlockComment;
        }

        return null;
    }

    // A token its first character marks: a quoted name or string, a parameter or punctuation; null for any other.
    private static SqlTokenKind? ReadMarked(string sql, ref int i, char c, char next, bool afterValue)
    {
        switch (c)
        {
            case '\'':
                i = Quoted(sql, i, '\'');
                return SqlTokenKind.Text;
            case '"':
                i = Quoted(sql, i, '"');
                return SqlTokenKind.Name;
            case '`':
                i = Quoted(sql, i, '`');
                return SqlTokenKind.Name;
            case '[' when !afterValue:
                i = Quoted(sql, i, ']');
                return SqlTokenKind.Name;
            case ':' when next == ':':
                i += 2;
                return SqlTokenKind.Operator;
            case ':' when IsWordStart(next) && !afterValue:
                i = WordEnd(sql, i + 1);
                return SqlTokenKind.Parameter;
            case '@' or '#':
                return ReadPrefixed(sql, ref i, c);
            case '$' when char.IsDigit(next):
                i = WordEnd(sql, i + 1);
                return SqlTokenKind.Parameter;
            case '?':
                i++;
                return SqlTokenKind.Parameter;
            case '(' or ')' or ',' or ';' or '.' or '[' or ']' when !(c == '.' && char.IsDigit(next) && !afterValue):
                i++;
                return SqlTokenKind.Punctuation;
        }

        return null;
    }

    // @name or #name (any number of @ or #): a parameter, or a word such as a temp table; null when no word follows.
    private static SqlTokenKind? ReadPrefixed(string sql, ref int i, char c)
    {
        var j = i + 1;
        while (j < sql.Length && sql[j] == c)
        {
            j++;
        }

        if (j < sql.Length && IsWordStart(sql[j]))
        {
            i = WordEnd(sql, j);
            return c == '@' ? SqlTokenKind.Parameter : SqlTokenKind.Word;
        }

        return null;
    }

    // A word starting at i, or a string with a one-letter prefix.
    private static SqlTokenKind ReadWord(string sql, ref int i, char c)
    {
        var start = i;
        i = WordEnd(sql, i);
        // N'…', E'…', X'…', B'…': a one-letter prefix right before a string is part of it.
        if (i - start == 1 && i < sql.Length && sql[i] == '\'' && "NnEeXxBb".Contains(c))
        {
            i = Quoted(sql, i, '\'');
            return SqlTokenKind.Text;
        }

        return SqlTokenKind.Word;
    }

    private static bool IsValue(SqlToken token) =>
        token.Kind is SqlTokenKind.Word or SqlTokenKind.Name or SqlTokenKind.Number or SqlTokenKind.Parameter or SqlTokenKind.Text
        || token is { Kind: SqlTokenKind.Punctuation, Text: ")" or "]" };

    private static bool IsWordStart(char c) => char.IsLetter(c) || c == '_';

    private static bool IsWordPart(char c) => char.IsLetterOrDigit(c) || c is '_' or '$';

    private static int WordEnd(string sql, int i)
    {
        while (i < sql.Length && IsWordPart(sql[i]))
        {
            i++;
        }

        return i;
    }

    private static int NumberEnd(string sql, int i)
    {
        while (i < sql.Length)
        {
            var c = sql[i];
            if (char.IsLetterOrDigit(c) || c == '.')
            {
                i++;
            }
            else if (c is '+' or '-' && sql[i - 1] is 'e' or 'E' && i + 1 < sql.Length && char.IsDigit(sql[i + 1]))
            {
                i++;
            }
            else
            {
                break;
            }
        }

        return i;
    }

    /// <summary>
    /// The index after a quoted run that starts at <paramref name="i"/>; a doubled closing quote is part of it, and
    /// with <paramref name="backslashes"/> so is one after a backslash.
    /// </summary>
    private static int Quoted(string sql, int i, char close, bool backslashes = false)
    {
        var j = i + 1;
        while (j < sql.Length)
        {
            if (backslashes && sql[j] == '\\')
            {
                j += 2;
                continue;
            }

            if (sql[j] == close)
            {
                if (j + 1 < sql.Length && sql[j + 1] == close)
                {
                    j += 2;
                    continue;
                }

                return j + 1;
            }

            j++;
        }

        return sql.Length;
    }
}
