using SqlTools.Breakdowns.SqlAnywhere;
using SqlTools.SqlBreakdown.Lexing;

namespace SqlTools.Statements.SqlAnywhere;

/// <summary>One statement of a script: its text, trimmed and without a closing semicolon, and the batch it's in.</summary>
internal readonly record struct ScriptStatement(string Sql, int Batch);

/// <summary>
/// Splits a SQL Anywhere script into its statements (#184). A <c>go</c> on a line of its own, in any case and with or
/// without a count after it, ends a batch, as it does in dbisql. Within a batch:
/// <list type="bullet">
/// <item>Watcom SQL: a statement ends at a semicolon. The semicolons inside a <c>BEGIN ... END</c> block, an
/// <c>IF ... END IF</c>, a <c>LOOP ... END LOOP</c>, a <c>FOR ... END FOR</c> or a <c>CASE ... END [CASE]</c> end
/// that one's own statements, so it's one statement, as a <c>CREATE PROCEDURE</c> with its body is.</item>
/// <item>Transact-SQL: nothing is needed between statements, so a statement ends where the next one starts, at a word
/// such as SELECT, INSERT, EXEC, DECLARE or IF that isn't part of it, or at a semicolon. A <c>BEGIN ... END</c> block
/// is one statement, an <c>IF</c> or <c>WHILE</c> is one with what it runs, and a <c>CREATE PROCEDURE</c>,
/// <c>TRIGGER</c>, <c>VIEW</c> or <c>FUNCTION</c> runs to the end of its batch, as SAP ASE's splitter has it.</item>
/// </list>
/// Comments before a statement go with it.
/// </summary>
internal static class ScriptSplitter
{
    // The words a Transact-SQL statement starts with.
    private static readonly HashSet<string> StatementWords = new(StringComparer.Ordinal)
    {
        "ALTER", "BEGIN", "BREAK", "CALL", "CHECKPOINT", "CLOSE", "COMMIT", "CONTINUE", "CREATE", "DEALLOCATE",
        "DECLARE", "DELETE", "DROP", "EXEC", "EXECUTE", "FETCH", "GOTO", "GRANT", "IF", "INSERT", "LOAD", "LOCK",
        "MERGE", "MESSAGE", "OPEN", "PRINT", "RAISERROR", "READTEXT", "RETURN", "REVOKE", "ROLLBACK", "SAVE", "SELECT",
        "SET", "TRUNCATE", "UPDATE", "USE", "WAITFOR", "WHILE", "WRITETEXT",
    };

    // The words before IF in a statement such as DROP TABLE IF EXISTS t, where IF opens nothing.
    private static readonly string[] ObjectWords =
    [
        "TABLE", "VIEW", "PROCEDURE", "PROC", "FUNCTION", "INDEX", "TRIGGER", "EVENT", "SEQUENCE", "VARIABLE", "USER",
        "DOMAIN", "DATATYPE", "SERVICE", "MATERIALIZED", "PUBLICATION", "SCHEMA", "SPATIAL",
    ];

    // The words after END that say what it closes, as in END IF or END LOOP.
    private static readonly string[] EndOf = ["IF", "LOOP", "FOR", "CASE", "WHILE"];

    /// <summary>The statements of <paramref name="script"/>, in order.</summary>
    internal static List<ScriptStatement> Split(string script, SqlAnywhereSyntax syntax)
    {
        ArgumentNullException.ThrowIfNull(script);
        var statements = new List<ScriptStatement>();
        var batches = GoBatches.Of(SaText.Lexer, script);
        for (var batch = 0; batch < batches.Count; batch++)
        {
            var (start, end) = batches[batch];
            statements.AddRange(SplitBatch(script, start, end, syntax).Select(sql => new ScriptStatement(sql, batch)));
        }

        return statements;
    }

    /// <summary>The statements of one batch, which has no <c>go</c> in it, such as a block's body.</summary>
    internal static List<string> SplitBatch(string sql, SqlAnywhereSyntax syntax) => SplitBatch(sql, 0, sql.Length, syntax);

    /// <summary>Whether the BEGIN at <paramref name="k"/> starts a block, rather than a transaction.</summary>
    internal static bool IsBlockStart(List<RegexToken> tokens, int k)
        => tokens[k].Is("BEGIN") && !SaText.At(tokens, k + 1).IsAny("TRAN", "TRANSACTION");

    /// <summary>The index of the END that closes the block whose BEGIN is at <paramref name="k"/>, or -1.</summary>
    internal static int ClosingEnd(List<RegexToken> tokens, int k, SqlAnywhereSyntax syntax)
    {
        if (syntax == SqlAnywhereSyntax.Watcom)
        {
            var nest = 0;
            var j = k;
            while (j < tokens.Count)
            {
                var at = j;
                j = Step(tokens, j, ref nest);
                if (tokens[at].Is("END") && nest == 0) return at;
            }

            return -1;
        }

        var open = 0;
        for (var j = k; j < tokens.Count; j++)
        {
            if (tokens[j].Is("CASE") || IsBlockStart(tokens, j)) open++;
            if (tokens[j].Is("END") && --open == 0) return j;
        }

        return -1;
    }

    private static List<string> SplitBatch(string script, int start, int end, SqlAnywhereSyntax syntax)
    {
        var statements = new List<string>();
        var text = script[start..end];
        var tokens = SaText.Tokenize(text);
        var from = 0;
        var k = 0;
        while (k < tokens.Count)
        {
            if (tokens[k].Kind == RegexTokenKind.Semicolon)
            {
                from = tokens[k].End;
                k++;
                continue;
            }

            var next = syntax == SqlAnywhereSyntax.Watcom ? WatcomEnd(tokens, k) : TransactSqlEnd(tokens, k);
            var last = tokens[next - 1].Kind == RegexTokenKind.Semicolon ? next - 2 : next - 1;

            // The comments after a batch's last statement stay with it.
            var to = next == tokens.Count && last == next - 1 ? text.Length : tokens[last].End;
            statements.Add(text[from..to].Trim());
            from = tokens[next - 1].End;
            k = next;
        }

        return statements;
    }

    // Watcom SQL: the index just past the semicolon that ends the statement at k, outside its blocks and brackets.
    private static int WatcomEnd(List<RegexToken> tokens, int k)
    {
        var nest = 0;
        var j = k;
        while (j < tokens.Count)
        {
            if (tokens[j].Kind == RegexTokenKind.Semicolon && tokens[j].Depth == 0 && nest == 0) return j + 1;
            j = Step(tokens, j, ref nest);
        }

        return tokens.Count;
    }

    // Reads the token at j into how many blocks are open, and gives the index of the next one to read: END IF, END
    // LOOP, END FOR and END CASE are read as one.
    private static int Step(List<RegexToken> tokens, int j, ref int nest)
    {
        var token = tokens[j];
        if (token.Is("END"))
        {
            nest = Math.Max(nest - 1, 0);
            return SaText.At(tokens, j + 1).IsAny(EndOf) ? j + 2 : j + 1;
        }

        if (token.Is("ENDIF")) nest = Math.Max(nest - 1, 0);
        else if (OpensInWatcom(tokens, j)) nest++;
        return j + 1;
    }

    // BEGIN, CASE, IF (an IF expression closes with ENDIF), LOOP, and a FOR that starts a statement.
    private static bool OpensInWatcom(List<RegexToken> tokens, int j)
    {
        var token = tokens[j];
        var previous = SaText.At(tokens, j - 1);
        if (IsBlockStart(tokens, j) || token.Is("CASE") || token.Is("LOOP")) return true;
        if (token.Is("IF")) return !(previous.IsAny(ObjectWords) && SaText.At(tokens, j + 1).IsAny("EXISTS", "NOT"));
        return token.Is("FOR") && IsStatementStart(previous);
    }

    private static bool IsStatementStart(RegexToken previous)
        => previous.Kind is RegexTokenKind.None or RegexTokenKind.Semicolon
            || previous.IsAny("BEGIN", "THEN", "ELSE", "LOOP", "DO", "ATOMIC")
            || previous.Text == ":";

    // Transact-SQL: the index just past the statement that starts at k, its semicolon included.
    private static int TransactSqlEnd(List<RegexToken> tokens, int k)
    {
        var token = tokens[k];
        if (IsBlockStart(tokens, k)) return BlockEnd(tokens, k);
        if (token.IsAny("IF", "WHILE")) return ConditionalEnd(tokens, k);
        if (token.Is("CREATE") && SaText.At(tokens, k + 1).IsAny("PROC", "PROCEDURE", "TRIGGER", "VIEW", "FUNCTION", "OR")) return tokens.Count;

        return SimpleEnd(tokens, k);
    }

    private static int BlockEnd(List<RegexToken> tokens, int k)
    {
        var end = ClosingEnd(tokens, k, SqlAnywhereSyntax.TransactSql);
        if (end < 0) return tokens.Count;
        return SaText.At(tokens, end + 1).Kind == RegexTokenKind.Semicolon ? end + 2 : end + 1;
    }

    // IF condition statement [ELSE statement], or WHILE condition statement.
    private static int ConditionalEnd(List<RegexToken> tokens, int k)
    {
        var body = k + 1;
        while (body < tokens.Count && !(tokens[body].Depth == 0 && StartsBody(tokens, body))) body++;
        if (body >= tokens.Count) return tokens.Count;

        var end = TransactSqlEnd(tokens, body);
        if (tokens[k].Is("IF") && SaText.At(tokens, end).Is("ELSE") && end + 1 < tokens.Count) end = TransactSqlEnd(tokens, end + 1);
        return end;
    }

    // The statement an IF or WHILE runs, after its condition: UPDATE(column) in a trigger's is a test.
    private static bool StartsBody(List<RegexToken> tokens, int k)
        => tokens[k].Kind == RegexTokenKind.Word
            && StatementWords.Contains(tokens[k].Text)
            && !(tokens[k].Is("UPDATE") && SaText.At(tokens, k + 1).Kind == RegexTokenKind.Open);

    // A statement that runs to a semicolon, to the start of the next, or to the ELSE or END of what it's in.
    private static int SimpleEnd(List<RegexToken> tokens, int k)
    {
        var state = new StatementState(tokens[k]);
        for (var j = k + 1; j < tokens.Count; j++)
        {
            var token = tokens[j];
            if (token.Depth > 0) continue;
            state.Read(tokens[j - 1]);
            if (token.Kind == RegexTokenKind.Semicolon) return j + 1;
            if (token.Is("CASE")) state.Cases++;
            else if (token.Is("END") && state.Cases > 0) state.Cases--;
            else if (state.Cases == 0 && (token.IsAny("END", "ELSE") || StartsNext(tokens, j, state))) return j;
        }

        return tokens.Count;
    }

    // Whether the word at j starts the statement after the one being read, rather than being part of it.
    private static bool StartsNext(List<RegexToken> tokens, int j, StatementState state)
    {
        var token = tokens[j];
        var previous = tokens[j - 1];

        // WITH name AS (, or WITH name (columns) AS (: a CTE starts a statement.
        if (token.Is("WITH"))
        {
            return !state.IsInsert
                && SaText.At(tokens, j + 1).Kind == RegexTokenKind.Word
                && (SaText.At(tokens, j + 2).Is("AS") || SaText.At(tokens, j + 2).Kind == RegexTokenKind.Open);
        }

        if (token.Kind != RegexTokenKind.Word || !StatementWords.Contains(token.Text)) return false;

        // GRANT SELECT, UPDATE ON t TO u: the permissions are words of the GRANT's.
        if (state.First.IsAny("GRANT", "REVOKE") && !state.HasGrantee) return false;

        // ALTER TABLE t DROP c.
        if (state.First.Is("ALTER") && token.Is("DROP")) return false;

        // FOR UPDATE, FOR READ ONLY, a cursor's FOR SELECT, and MERGE's THEN UPDATE, THEN INSERT and THEN DELETE.
        if (previous.Is("FOR")) return false;

        // INSERT ... ON EXISTING UPDATE.
        if (previous.Is("EXISTING")) return false;
        if (previous.Is("THEN")) return MarkUpdate(state, token);

        return token.Text switch
        {
            "SELECT" => !previous.IsAny("UNION", "ALL", "INTERSECT", "EXCEPT", "DISTINCT") && !state.TakeSource(),
            "EXEC" or "EXECUTE" => !state.TakeSource(),
            "SET" => !state.TakeSet(),
            "UPDATE" => SaText.At(tokens, j + 1).Kind != RegexTokenKind.Open,

            // OFFSET n ROWS FETCH NEXT m ROWS ONLY, which SQL Anywhere refuses, but which is one statement.
            "FETCH" => !previous.IsAny("ROWS", "ROW") && !(SaText.At(tokens, j + 1).IsAny("FIRST", "NEXT") && SaText.At(tokens, j + 3).IsAny("ROWS", "ROW")),
            _ => true,
        };
    }

    private static bool MarkUpdate(StatementState state, RegexToken token)
    {
        if (token.Is("UPDATE")) state.IsSetPending = true;
        return false;
    }

    // What the statement being read has had so far.
    private sealed class StatementState(RegexToken first)
    {
        // An INSERT whose VALUES, SELECT or EXEC hasn't come yet, or a WITH whose query hasn't.
        private bool _isSourcePending = first.IsAny("INSERT", "WITH");

        internal RegexToken First { get; } = first;

        internal bool IsInsert => First.Is("INSERT");

        internal int Cases { get; set; }

        internal bool HasGrantee { get; private set; }

        // An UPDATE whose SET hasn't come yet.
        internal bool IsSetPending { get; set; } = first.Is("UPDATE");

        internal void Read(RegexToken token)
        {
            if (token.Depth > 0) return;
            if ((First.Is("GRANT") && token.Is("TO")) || (First.Is("REVOKE") && token.Is("FROM"))) HasGrantee = true;
            if (token.Is("VALUES")) _isSourcePending = false;
        }

        // Whether the SELECT or EXEC is the INSERT's source.
        internal bool TakeSource()
        {
            var isSource = _isSourcePending;
            _isSourcePending = false;
            return isSource;
        }

        // Whether the SET is the UPDATE's.
        internal bool TakeSet()
        {
            var isSet = IsSetPending;
            IsSetPending = false;
            return isSet;
        }
    }
}
