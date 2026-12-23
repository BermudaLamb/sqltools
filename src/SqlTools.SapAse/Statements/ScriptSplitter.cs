namespace SqlTools.Statements.SapAse;

/// <summary>One statement of a script: its text, trimmed and without a closing semicolon, and the batch it's in.</summary>
internal readonly record struct ScriptStatement(string Sql, int Batch);

/// <summary>
/// Splits a SAP ASE script into its statements (#183). A <c>go</c> on a line of its own, in any case and with or
/// without a count after it, ends a batch, as it does in isql. Transact-SQL needs nothing between the statements of
/// a batch, so a statement ends where the next one starts: at a word such as SELECT, INSERT, EXEC, DECLARE or IF that
/// isn't part of it, or at a semicolon. A <c>BEGIN ... END</c> block is one statement, an <c>IF</c> or <c>WHILE</c> is
/// one with the statement or block it runs (and an <c>ELSE</c> and its own), and a <c>CREATE PROCEDURE</c>,
/// <c>TRIGGER</c>, <c>VIEW</c> or <c>FUNCTION</c> runs to the end of its batch. Comments before a statement go with it.
/// </summary>
internal static class ScriptSplitter
{
    // The words a statement starts with.
    private static readonly HashSet<string> StatementWords = new(StringComparer.Ordinal)
    {
        "ALTER", "BEGIN", "BREAK", "CHECKPOINT", "CLOSE", "COMMIT", "CONTINUE", "CREATE", "DBCC", "DEALLOCATE",
        "DECLARE", "DELETE", "DISK", "DROP", "DUMP", "EXEC", "EXECUTE", "FETCH", "GOTO", "GRANT", "IF", "INSERT",
        "KILL", "LOAD", "LOCK", "MERGE", "OPEN", "PRINT", "RAISERROR", "READTEXT", "RECONFIGURE", "RETURN", "REVOKE",
        "ROLLBACK", "SAVE", "SELECT", "SET", "SETUSER", "TRUNCATE", "UPDATE", "USE", "WAITFOR", "WHILE", "WRITETEXT",
    };

    /// <summary>The statements of <paramref name="script"/>, in order.</summary>
    internal static List<ScriptStatement> Split(string script)
    {
        ArgumentNullException.ThrowIfNull(script);
        var statements = new List<ScriptStatement>();
        var batches = Batches(script);
        for (var batch = 0; batch < batches.Count; batch++)
        {
            var (start, end) = batches[batch];
            statements.AddRange(SplitBatch(script, start, end).Select(sql => new ScriptStatement(sql, batch)));
        }

        return statements;
    }

    /// <summary>The statements of one batch, which has no <c>go</c> in it, such as a block's body.</summary>
    internal static List<string> SplitBatch(string sql) => SplitBatch(sql, 0, sql.Length);

    /// <summary>Where each batch starts and ends: a <c>go</c> line ends one.</summary>
    private static List<(int Start, int End)> Batches(string script)
    {
        var batches = new List<(int, int)>();
        var start = 0;
        var tokens = AseText.TokenizeAll(script);
        var k = 0;
        while (k < tokens.Count)
        {
            if (!IsGo(script, tokens, k, out var lineEnd))
            {
                k++;
                continue;
            }

            batches.Add((start, tokens[k].Start));
            start = lineEnd;
            while (k < tokens.Count && tokens[k].Start < lineEnd) k++;
        }

        batches.Add((start, script.Length));
        return batches;
    }

    // A go alone on its line, or with a count after it. Where its line ends is where the next batch starts.
    private static bool IsGo(string script, List<AseToken> tokens, int k, out int lineEnd)
    {
        lineEnd = 0;
        if (!tokens[k].Is("GO")) return false;

        var lineStart = script.LastIndexOf('\n', Math.Max(tokens[k].Start - 1, 0)) + 1;
        if (tokens[k].Start > 0 && !string.IsNullOrWhiteSpace(script[lineStart..tokens[k].Start])) return false;

        var lineBreak = script.IndexOf('\n', tokens[k].End);
        lineEnd = lineBreak < 0 ? script.Length : lineBreak + 1;
        var rest = script[tokens[k].End..lineEnd].Trim();
        return rest.Length == 0 || rest.All(char.IsDigit);
    }

    private static List<string> SplitBatch(string script, int start, int end)
    {
        var statements = new List<string>();
        var tokens = AseText.Tokenize(script[start..end]);
        var text = script[start..end];
        var from = 0;
        var k = 0;
        while (k < tokens.Count)
        {
            if (tokens[k].Kind == AseTokenKind.Semicolon)
            {
                from = tokens[k].End;
                k++;
                continue;
            }

            var next = ReadStatement(tokens, k);
            var last = tokens[next - 1].Kind == AseTokenKind.Semicolon ? next - 2 : next - 1;

            // The comments after a batch's last statement stay with it.
            var to = next == tokens.Count && last == next - 1 ? text.Length : tokens[last].End;
            statements.Add(text[from..to].Trim());
            from = tokens[next - 1].End;
            k = next;
        }

        return statements;
    }

    /// <summary>The index just past the statement that starts at <paramref name="k"/>, its semicolon included.</summary>
    internal static int ReadStatement(List<AseToken> tokens, int k)
    {
        var token = tokens[k];
        if (IsBlockStart(tokens, k)) return BlockEnd(tokens, k);
        if (token.IsAny("IF", "WHILE")) return ConditionalEnd(tokens, k);
        if (token.Is("CREATE") && At(tokens, k + 1).IsAny("PROC", "PROCEDURE", "TRIGGER", "VIEW", "FUNCTION", "OR")) return tokens.Count;

        return SimpleEnd(tokens, k);
    }

    /// <summary>Whether the BEGIN at <paramref name="k"/> starts a block, rather than a transaction.</summary>
    internal static bool IsBlockStart(List<AseToken> tokens, int k)
        => tokens[k].Is("BEGIN") && !At(tokens, k + 1).IsAny("TRAN", "TRANSACTION");

    /// <summary>The index of the END that closes the block whose BEGIN is at <paramref name="k"/>, or -1.</summary>
    internal static int ClosingEnd(List<AseToken> tokens, int k)
    {
        var open = 0;
        for (var j = k; j < tokens.Count; j++)
        {
            if (tokens[j].Is("CASE") || IsBlockStart(tokens, j)) open++;
            if (tokens[j].Is("END") && --open == 0) return j;
        }

        return -1;
    }

    private static int BlockEnd(List<AseToken> tokens, int k)
    {
        var end = ClosingEnd(tokens, k);
        if (end < 0) return tokens.Count;
        return At(tokens, end + 1).Kind == AseTokenKind.Semicolon ? end + 2 : end + 1;
    }

    // IF condition statement [ELSE statement], or WHILE condition statement.
    private static int ConditionalEnd(List<AseToken> tokens, int k)
    {
        var body = k + 1;
        while (body < tokens.Count && !(tokens[body].Depth == 0 && StartsBody(tokens, body))) body++;
        if (body >= tokens.Count) return tokens.Count;

        var end = ReadStatement(tokens, body);
        if (tokens[k].Is("IF") && At(tokens, end).Is("ELSE") && end + 1 < tokens.Count) end = ReadStatement(tokens, end + 1);
        return end;
    }

    // The statement an IF or WHILE runs, after its condition: UPDATE(column) in a trigger's is a test.
    private static bool StartsBody(List<AseToken> tokens, int k)
        => tokens[k].Kind == AseTokenKind.Word
            && StatementWords.Contains(tokens[k].Text)
            && !(tokens[k].Is("UPDATE") && At(tokens, k + 1).Kind == AseTokenKind.Open);

    // A statement that runs to a semicolon, to the start of the next, or to the ELSE or END of what it's in.
    private static int SimpleEnd(List<AseToken> tokens, int k)
    {
        var state = new StatementState(tokens[k]);
        for (var j = k + 1; j < tokens.Count; j++)
        {
            var token = tokens[j];
            if (token.Depth > 0) continue;
            state.Read(tokens[j - 1]);
            if (token.Kind == AseTokenKind.Semicolon) return j + 1;
            if (token.Is("CASE")) state.Cases++;
            else if (token.Is("END") && state.Cases > 0) state.Cases--;
            else if (state.Cases == 0 && (token.IsAny("END", "ELSE") || StartsNext(tokens, j, state))) return j;
        }

        return tokens.Count;
    }

    // Whether the word at j starts the statement after the one being read, rather than being part of it.
    private static bool StartsNext(List<AseToken> tokens, int j, StatementState state)
    {
        var token = tokens[j];
        var previous = tokens[j - 1];

        // WITH name AS (, or WITH name (columns) AS (: a CTE, which ASE refuses, but which starts a statement.
        if (token.Is("WITH"))
        {
            return At(tokens, j + 1).Kind == AseTokenKind.Word
                && (At(tokens, j + 2).Is("AS") || At(tokens, j + 2).Kind == AseTokenKind.Open);
        }

        if (token.Kind != AseTokenKind.Word || !StatementWords.Contains(token.Text)) return false;

        // GRANT SELECT, UPDATE ON t TO u: the permissions are words of the GRANT's.
        if (state.First.IsAny("GRANT", "REVOKE") && !state.HasGrantee) return false;

        // ALTER TABLE t DROP c.
        if (state.First.Is("ALTER") && token.Is("DROP")) return false;

        // FOR UPDATE, FOR READ ONLY, a cursor's FOR SELECT, and MERGE's THEN UPDATE, THEN INSERT and THEN DELETE.
        if (previous.Is("FOR")) return false;
        if (previous.Is("THEN")) return MarkUpdate(state, token);

        return token.Text switch
        {
            "SELECT" => !previous.IsAny("UNION", "ALL", "INTERSECT", "EXCEPT") && !state.TakeSource(),
            "EXEC" or "EXECUTE" => !state.TakeSource(),
            "SET" => !state.TakeSet(),
            "UPDATE" => At(tokens, j + 1).Kind != AseTokenKind.Open,

            // OFFSET n ROWS FETCH NEXT m ROWS ONLY, which SQL Server has: the query is refused, but it's one statement.
            "FETCH" => !previous.IsAny("ROWS", "ROW") && !(At(tokens, j + 1).IsAny("FIRST", "NEXT") && At(tokens, j + 3).IsAny("ROWS", "ROW")),
            _ => true,
        };
    }

    private static bool MarkUpdate(StatementState state, AseToken token)
    {
        if (token.Is("UPDATE")) state.IsSetPending = true;
        return false;
    }

    private static AseToken At(List<AseToken> tokens, int k) => k < tokens.Count ? tokens[k] : default;

    // What the statement being read has had so far.
    private sealed class StatementState(AseToken first)
    {
        internal AseToken First { get; } = first;

        internal int Cases { get; set; }

        internal bool HasGrantee { get; private set; }

        // An UPDATE whose SET hasn't come yet.
        internal bool IsSetPending { get; set; } = first.Is("UPDATE");

        // An INSERT whose VALUES, SELECT or EXEC hasn't come yet, or a WITH whose query hasn't: ASE refuses CTEs, but
        // the statement is one.
        private bool _isSourcePending = first.IsAny("INSERT", "WITH");

        internal void Read(AseToken token)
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
