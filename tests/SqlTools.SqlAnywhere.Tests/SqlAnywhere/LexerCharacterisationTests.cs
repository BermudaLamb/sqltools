using SqlTools.Breakdowns.SqlAnywhere;
using SqlTools.SqlBreakdown.Interfaces;
using Collection = SqlTools.Breakdowns.SqlAnywhere.QueryBreakdownCollection;

namespace SqlTools.SqlAnywhere.Tests.SqlAnywhere;

/// <summary>
/// #328: pins what SQL Anywhere's lexer, script splitter and clause cutter give today, in Watcom SQL and in
/// Transact-SQL, through the public API only, so the shared core lexer that will replace them can't change their
/// output quietly. Each case is the output as it is, not as it should be: where that looks wrong, a comment says why.
/// </summary>
[TestFixture]
public class LexerCharacterisationTests
{
    private static string Written(ISqlBreakdown breakdown) => breakdown.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n");

    private static IEnumerable<string> Kinds(Collection script) => script.Breakdowns.Select(breakdown => breakdown.GetType().Name);

    [TestCaseSource(nameof(Splits))]
    public void SplitStatements_IsPinned(SqlAnywhereSyntax syntax, string script, string[] statements, string[] kinds)
    {
        var collection = new Collection(syntax);
        collection.ParseScript(script);

        Assert.Multiple(() =>
        {
            Assert.That(Collection.SplitStatements(script, syntax), Is.EqualTo(statements));
            Assert.That(Kinds(collection), Is.EqualTo(kinds));
        });
    }

    [TestCaseSource(nameof(Breakdowns))]
    public void StatementBreakdown_IsPinned(SqlAnywhereSyntax syntax, string sql, string kind, string written)
    {
        var breakdown = StatementBreakdown.Parse(sql, syntax);

        Assert.Multiple(() =>
        {
            Assert.That(breakdown.GetType().Name, Is.EqualTo(kind));
            Assert.That(Written(breakdown), Is.EqualTo(written));
        });
    }

    [TestCaseSource(nameof(Scripts))]
    public void GetScript_IsPinned(SqlAnywhereSyntax syntax, string script, string written)
    {
        var collection = new Collection(syntax);
        collection.ParseScript(script);

        Assert.That(collection.GetScript().ReplaceLineEndings("\n"), Is.EqualTo(written));
    }

    private static TestCaseData Split(string name, SqlAnywhereSyntax syntax, string script, string[] statements, string[] kinds)
        => new TestCaseData(syntax, script, statements, kinds).SetArgDisplayNames(syntax.ToString(), name);

    private static TestCaseData Breakdown(string name, SqlAnywhereSyntax syntax, string sql, string kind, string written)
        => new TestCaseData(syntax, sql, kind, written).SetArgDisplayNames(syntax.ToString(), name);

    private static TestCaseData Script(string name, SqlAnywhereSyntax syntax, string script, string written)
        => new TestCaseData(syntax, script, written).SetArgDisplayNames(syntax.ToString(), name);

    private static IEnumerable<TestCaseData> Splits() =>
    [
        // Pins current behaviour; looks wrong because the comment before the semicolon is dropped from its statement,
        // where BigQuery and Redshift keep it.
        Split(
            "SlashComments",
            SqlAnywhereSyntax.Watcom,
            "// comment; x\nSELECT 1; SELECT 2 // trailing; y\n; SELECT 3",
            ["// comment; x\nSELECT 1", "SELECT 2", "SELECT 3"],
            ["RawSqlBreakdown", "QueryBreakdown", "QueryBreakdown"]),
        Split(
            "HostVariables",
            SqlAnywhereSyntax.Watcom,
            "SELECT * FROM t WHERE a = ? AND b = :name; SELECT :x; SELECT a FROM t WHERE b = ':no;'",
            ["SELECT * FROM t WHERE a = ? AND b = :name", "SELECT :x", "SELECT a FROM t WHERE b = ':no;'"],
            ["QueryBreakdown", "QueryBreakdown", "QueryBreakdown"]),
        Split(
            "NestedBlocks",
            SqlAnywhereSyntax.Watcom,
            "BEGIN DECLARE i INT; IF i = 1 THEN SELECT 1; ELSEIF i = 2 THEN SELECT 2; ELSE SELECT CASE WHEN i > 2 THEN 3 END; END IF; lbl: LOOP SET i = i + 1; IF i > 9 THEN LEAVE lbl; END IF; END LOOP lbl; FOR f AS c CURSOR FOR SELECT a FROM t DO SELECT f; END FOR; CASE i WHEN 1 THEN SELECT 1; END CASE; END; SELECT 2",
            ["BEGIN DECLARE i INT; IF i = 1 THEN SELECT 1; ELSEIF i = 2 THEN SELECT 2; ELSE SELECT CASE WHEN i > 2 THEN 3 END; END IF; lbl: LOOP SET i = i + 1; IF i > 9 THEN LEAVE lbl; END IF; END LOOP lbl; FOR f AS c CURSOR FOR SELECT a FROM t DO SELECT f; END FOR; CASE i WHEN 1 THEN SELECT 1; END CASE; END", "SELECT 2"],
            ["BlockBreakdown", "QueryBreakdown"]),
        Split(
            "IfExpressionWithEndif",
            SqlAnywhereSyntax.Watcom,
            "SELECT IF a = 1 THEN 'x' ELSE 'y' ENDIF FROM t; SELECT 2",
            ["SELECT IF a = 1 THEN 'x' ELSE 'y' ENDIF FROM t", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "IfExists",
            SqlAnywhereSyntax.Watcom,
            "DROP TABLE IF EXISTS t; CREATE TABLE IF NOT EXISTS t (a INT); SELECT 2",
            ["DROP TABLE IF EXISTS t", "CREATE TABLE IF NOT EXISTS t (a INT)", "SELECT 2"],
            ["RawSqlBreakdown", "RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "ProcedureBody",
            SqlAnywhereSyntax.Watcom,
            "CREATE PROCEDURE p() BEGIN SELECT 1; END; CALL p()",
            ["CREATE PROCEDURE p() BEGIN SELECT 1; END", "CALL p()"],
            ["RawSqlBreakdown", "ProcedureBreakdown"]),
        Split(
            "TransactionBegins",
            SqlAnywhereSyntax.Watcom,
            "BEGIN TRANSACTION; SELECT 1; COMMIT; BEGIN TRAN; ROLLBACK",
            ["BEGIN TRANSACTION", "SELECT 1", "COMMIT", "BEGIN TRAN", "ROLLBACK"],
            ["TransactionBreakdown", "QueryBreakdown", "TransactionBreakdown", "TransactionBreakdown", "TransactionBreakdown"]),
        Split(
            "BeginAtomic",
            SqlAnywhereSyntax.Watcom,
            "BEGIN ATOMIC SELECT 1; END; SELECT 2",
            ["BEGIN ATOMIC SELECT 1; END", "SELECT 2"],
            ["BlockBreakdown", "QueryBreakdown"]),
        Split(
            "UnclosedBlock",
            SqlAnywhereSyntax.Watcom,
            "BEGIN SELECT 1; SELECT 2",
            ["BEGIN SELECT 1; SELECT 2"],
            ["RawSqlBreakdown"]),
        Split(
            "StrayEnd",
            SqlAnywhereSyntax.Watcom,
            "END; SELECT 1",
            ["END", "SELECT 1"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "WhileLoop",
            SqlAnywhereSyntax.Watcom,
            "WHILE i < 3 LOOP SET i = i + 1; END LOOP; SELECT 2",
            ["WHILE i < 3 LOOP SET i = i + 1; END LOOP", "SELECT 2"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "MembersThatLookLikeKeywords",
            SqlAnywhereSyntax.Watcom,
            "SELECT t.end, t.if, t.begin, t.loop, t.case FROM t; SELECT 2",
            ["SELECT t.end, t.if, t.begin, t.loop, t.case FROM t", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "ForUpdateAndReadOnly",
            SqlAnywhereSyntax.Watcom,
            "SELECT a FROM t FOR UPDATE; SELECT b FROM t FOR READ ONLY; SELECT 2",
            ["SELECT a FROM t FOR UPDATE", "SELECT b FROM t FOR READ ONLY", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown", "QueryBreakdown"]),
        Split(
            "GoSeparators",
            SqlAnywhereSyntax.Watcom,
            "SELECT 1\ngo\nSELECT 2\nGO 3\nSELECT 3",
            ["SELECT 1", "SELECT 2", "SELECT 3"],
            ["QueryBreakdown", "QueryBreakdown", "QueryBreakdown"]),
        Split(
            "SemicolonInsideBrackets",
            SqlAnywhereSyntax.Watcom,
            "SELECT (1; 2); SELECT 3",
            ["SELECT (1; 2)", "SELECT 3"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "NoSemicolons",
            SqlAnywhereSyntax.Watcom,
            "SELECT 1\nSELECT 2",
            ["SELECT 1\nSELECT 2"],
            ["QueryBreakdown"]),
        Split(
            "StatementEndif",
            SqlAnywhereSyntax.Watcom,
            "IF a = 1 THEN SELECT 1; ENDIF; SELECT 2",
            ["IF a = 1 THEN SELECT 1; ENDIF", "SELECT 2"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "UnclosedString",
            SqlAnywhereSyntax.Watcom,
            "SELECT 'abc; SELECT 2",
            ["SELECT 'abc; SELECT 2"],
            ["QueryBreakdown"]),
        // Pins current behaviour; looks wrong because the comment that's never closed, and the SELECT 2 it swallows,
        // vanish from the script: BigQuery and Redshift keep such a comment as a statement.
        Split(
            "UnclosedBlockComment",
            SqlAnywhereSyntax.Watcom,
            "SELECT 1; /* x; SELECT 2",
            ["SELECT 1"],
            ["QueryBreakdown"]),
        Split(
            "QuotedNames",
            SqlAnywhereSyntax.Watcom,
            "SELECT \"a;b\", [c;d], [e]]f] FROM \"end\"; SELECT 2",
            ["SELECT \"a;b\", [c;d], [e]]f] FROM \"end\"", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "UnclosedQuotedName",
            SqlAnywhereSyntax.Watcom,
            "SELECT [a; SELECT 2",
            ["SELECT [a; SELECT 2"],
            ["QueryBreakdown"]),
        Split(
            "BackslashIsNotAnEscape",
            SqlAnywhereSyntax.Watcom,
            "SELECT 'a\\'; SELECT 2",
            ["SELECT 'a\\'", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "Semicolons",
            SqlAnywhereSyntax.Watcom,
            ";; SELECT 1;; ;",
            ["SELECT 1"],
            ["QueryBreakdown"]),
        Split(
            "OnlyComments",
            SqlAnywhereSyntax.Watcom,
            "// one\n-- two\n/* three */",
            [],
            []),
        Split(
            "Empty",
            SqlAnywhereSyntax.Watcom,
            "",
            [],
            []),
        Split(
            "CommentsBeforeAndAfter",
            SqlAnywhereSyntax.Watcom,
            "-- first\nSELECT 1;\n/* second */ SELECT 2; // trailing",
            ["-- first\nSELECT 1", "/* second */ SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "WindowsLineEndings",
            SqlAnywhereSyntax.Watcom,
            "SELECT 1;\r\nSELECT 2\r\n;\r\n",
            ["SELECT 1", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        // Pins current behaviour; looks wrong because the comment before the semicolon is dropped from its statement,
        // where BigQuery and Redshift keep it.
        Split(
            "TrailingComments",
            SqlAnywhereSyntax.Watcom,
            "SELECT 1 -- c\n; SELECT 2; -- trailing",
            ["SELECT 1", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "CaseEndCase",
            SqlAnywhereSyntax.Watcom,
            "CASE WHEN a THEN SELECT 1; ELSE SELECT 2; END CASE; SELECT 3",
            ["CASE WHEN a THEN SELECT 1; ELSE SELECT 2; END CASE", "SELECT 3"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "NothingBetweenStatements",
            SqlAnywhereSyntax.TransactSql,
            "DECLARE @n int SELECT @n = 1 UPDATE t SET a = @n DELETE t WHERE a = 1 INSERT t VALUES (1) EXEC p PRINT 'x'",
            ["DECLARE @n int", "SELECT @n = 1", "UPDATE t SET a = @n", "DELETE t WHERE a = 1", "INSERT t VALUES (1)", "EXEC p", "PRINT 'x'"],
            ["RawSqlBreakdown", "QueryBreakdown", "UpdateBreakdown", "DeleteBreakdown", "InsertBreakdown", "ProcedureBreakdown", "RawSqlBreakdown"]),
        Split(
            "NestedIfElse",
            SqlAnywhereSyntax.TransactSql,
            "IF @a = 1 IF @b = 2 SELECT 1 ELSE SELECT 2 ELSE SELECT 3 SELECT 4",
            ["IF @a = 1 IF @b = 2 SELECT 1 ELSE SELECT 2 ELSE SELECT 3", "SELECT 4"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "NestedBlocksWithCase",
            SqlAnywhereSyntax.TransactSql,
            "BEGIN SELECT CASE WHEN a = 1 THEN 'end' ELSE 'x' END BEGIN SELECT 1 END END SELECT 2",
            ["BEGIN SELECT CASE WHEN a = 1 THEN 'end' ELSE 'x' END BEGIN SELECT 1 END END", "SELECT 2"],
            ["BlockBreakdown", "QueryBreakdown"]),
        Split(
            "While",
            SqlAnywhereSyntax.TransactSql,
            "WHILE @i < 3 BEGIN SELECT @i = @i + 1 END PRINT 'x'",
            ["WHILE @i < 3 BEGIN SELECT @i = @i + 1 END", "PRINT 'x'"],
            ["RawSqlBreakdown", "RawSqlBreakdown"]),
        Split(
            "CreateProcRunsToBatchEnd",
            SqlAnywhereSyntax.TransactSql,
            "CREATE PROC p AS SELECT 1 SELECT 2\ngo\nEXEC p",
            ["CREATE PROC p AS SELECT 1 SELECT 2", "EXEC p"],
            ["RawSqlBreakdown", "ProcedureBreakdown"]),
        Split(
            "SlashComments",
            SqlAnywhereSyntax.TransactSql,
            "SELECT 1 // a SELECT\nSELECT 2",
            ["SELECT 1", "// a SELECT\nSELECT 2"],
            ["QueryBreakdown", "RawSqlBreakdown"]),
        Split(
            "HostVariables",
            SqlAnywhereSyntax.TransactSql,
            "SELECT a FROM t WHERE b = ? SELECT :x",
            ["SELECT a FROM t WHERE b = ?", "SELECT :x"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "InsertOnExistingUpdate",
            SqlAnywhereSyntax.TransactSql,
            "INSERT INTO t ON EXISTING UPDATE VALUES (1) SELECT 2",
            ["INSERT INTO t ON EXISTING UPDATE VALUES (1)", "SELECT 2"],
            ["InsertBreakdown", "QueryBreakdown"]),
        Split(
            "InsertWithCte",
            SqlAnywhereSyntax.TransactSql,
            "INSERT INTO t WITH c AS (SELECT 1 a) SELECT a FROM c SELECT 2",
            ["INSERT INTO t WITH c AS (SELECT 1 a) SELECT a FROM c", "SELECT 2"],
            ["InsertBreakdown", "QueryBreakdown"]),
        Split(
            "CteStartsStatement",
            SqlAnywhereSyntax.TransactSql,
            "SELECT 1 WITH c AS (SELECT 1 a) SELECT a FROM c",
            ["SELECT 1", "WITH c AS (SELECT 1 a) SELECT a FROM c"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "SelectDistinctSelect",
            SqlAnywhereSyntax.TransactSql,
            "SELECT DISTINCT a FROM t SELECT 2",
            ["SELECT DISTINCT a FROM t", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "GoSeparators",
            SqlAnywhereSyntax.TransactSql,
            "SELECT 1\ngo\nSELECT 2\ngo 2\nSELECT 3",
            ["SELECT 1", "SELECT 2", "SELECT 3"],
            ["QueryBreakdown", "QueryBreakdown", "QueryBreakdown"]),
        Split(
            "TransactionBegins",
            SqlAnywhereSyntax.TransactSql,
            "BEGIN TRAN SELECT 1 COMMIT TRAN",
            ["BEGIN TRAN", "SELECT 1", "COMMIT TRAN"],
            ["TransactionBreakdown", "QueryBreakdown", "TransactionBreakdown"]),
        Split(
            "MembersThatLookLikeKeywords",
            SqlAnywhereSyntax.TransactSql,
            "SELECT t.select, t.end, t.if FROM t SELECT 2",
            ["SELECT t.select, t.end, t.if FROM t", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "OldOuterJoins",
            SqlAnywhereSyntax.TransactSql,
            "SELECT * FROM a, b WHERE a.id *= b.id SELECT 2",
            ["SELECT * FROM a, b WHERE a.id *= b.id", "SELECT 2"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "TriggerUpdateTest",
            SqlAnywhereSyntax.TransactSql,
            "IF UPDATE(a) SELECT 1 SELECT 2",
            ["IF UPDATE(a) SELECT 1", "SELECT 2"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "StrayEnd",
            SqlAnywhereSyntax.TransactSql,
            "END SELECT 1",
            ["END", "SELECT 1"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        // Pins current behaviour; looks wrong because the comment before the semicolon is dropped from its statement,
        // where BigQuery and Redshift keep it.
        Split(
            "TrailingComments",
            SqlAnywhereSyntax.TransactSql,
            "SELECT 1 -- c\n; SELECT 2; -- trailing",
            ["SELECT 1", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "UnclosedString",
            SqlAnywhereSyntax.TransactSql,
            "SELECT 'abc\nSELECT 2",
            ["SELECT 'abc\nSELECT 2"],
            ["QueryBreakdown"]),
    ];

    private static IEnumerable<TestCaseData> Breakdowns() =>
    [
        Breakdown(
            "HostVariables",
            SqlAnywhereSyntax.Watcom,
            "SELECT a FROM t WHERE b = ? AND c = :name",
            "QueryBreakdown",
            "SELECT \n     a\nFROM \n     t\nWHERE \n     b = ? AND c = :name\n"),
        Breakdown(
            "SlashComment",
            SqlAnywhereSyntax.Watcom,
            "SELECT a // trailing\nFROM t",
            "RawSqlBreakdown",
            "SELECT a // trailing\nFROM t"),
        Breakdown(
            "QuotedNames",
            SqlAnywhereSyntax.Watcom,
            "SELECT [order], \"end\", [a]]b] FROM [my table]",
            "QueryBreakdown",
            "SELECT \n     [order], \"end\", [a]]b]\nFROM \n     [my table]\n"),
        Breakdown(
            "MembersThatLookLikeKeywords",
            SqlAnywhereSyntax.Watcom,
            "SELECT t.end, t.select, t.from FROM t WHERE t.where = 1",
            "QueryBreakdown",
            "SELECT \n     t.end, t.select, t.from\nFROM \n     t\nWHERE \n     t.where = 1\n"),
        Breakdown(
            "UnclosedString",
            SqlAnywhereSyntax.Watcom,
            "SELECT 'unclosed",
            "QueryBreakdown",
            "SELECT \n     'unclosed\n"),
        // Pins current behaviour; looks wrong because the comment that's never closed is dropped from the written SQL.
        Breakdown(
            "UnclosedBlockComment",
            SqlAnywhereSyntax.Watcom,
            "SELECT a FROM t /* unclosed",
            "QueryBreakdown",
            "SELECT \n     a\nFROM \n     t\n"),
        Breakdown(
            "TopStartAt",
            SqlAnywhereSyntax.Watcom,
            "SELECT TOP 5 START AT 2 a FROM t ORDER BY a",
            "QueryBreakdown",
            "SELECT \n     TOP 5 START AT 2 a\nFROM \n     t\nORDER BY \n     a\n"),
        Breakdown(
            "IfExpression",
            SqlAnywhereSyntax.Watcom,
            "SELECT IF a = 1 THEN 'x' ELSE 'y' ENDIF AS b FROM t",
            "QueryBreakdown",
            "SELECT \n     IF a = 1 THEN 'x' ELSE 'y' ENDIF AS b\nFROM \n     t\n"),
        Breakdown(
            "Comments",
            SqlAnywhereSyntax.Watcom,
            "SELECT a -- trailing\nFROM t /* block */\nWHERE b = 'multi\nline'",
            "QueryBreakdown",
            "SELECT \n     -- trailing\n     a\nFROM \n     /* block */\n     t\nWHERE \n     b = 'multi\nline'\n"),
        // Pins current behaviour; looks wrong because the block's query loses its own indent: its column sits flush with
        // its SELECT instead of under it, as IndentBlock strips the indent the lines after the first share.
        Breakdown(
            "Block",
            SqlAnywhereSyntax.Watcom,
            "BEGIN SELECT 1; END",
            "BlockBreakdown",
            "BEGIN\n     SELECT\n     1;\nEND\n"),
        Breakdown(
            "Call",
            SqlAnywhereSyntax.Watcom,
            "CALL p('a;b', ?)",
            "ProcedureBreakdown",
            "CALL p('a;b', ?)"),
        Breakdown(
            "Insert",
            SqlAnywhereSyntax.Watcom,
            "INSERT INTO t (a) VALUES ('x;y')",
            "InsertBreakdown",
            "INSERT INTO \n     t (a)\nVALUES \n     ('x;y')\n"),
        Breakdown(
            "Update",
            SqlAnywhereSyntax.Watcom,
            "UPDATE t SET a = :v WHERE b = 1",
            "UpdateBreakdown",
            "UPDATE \n     t\nSET \n     a = :v\nWHERE \n     b = 1\n"),
        Breakdown(
            "WindowsLineEndings",
            SqlAnywhereSyntax.Watcom,
            "SELECT\r\n  a\r\nFROM t\r\nWHERE b = 1",
            "QueryBreakdown",
            "SELECT \n     a\nFROM \n     t\nWHERE \n     b = 1\n"),
        Breakdown(
            "TsqlVariables",
            SqlAnywhereSyntax.TransactSql,
            "SELECT @@rowcount, @x FROM t WHERE a = @y",
            "QueryBreakdown",
            "SELECT \n     @@rowcount, @x\nFROM \n     t\nWHERE \n     a = @y\n"),
        Breakdown(
            "TsqlOldJoin",
            SqlAnywhereSyntax.TransactSql,
            "SELECT a.x FROM a, b WHERE a.id *= b.id",
            "RawSqlBreakdown",
            "SELECT a.x FROM a, b WHERE a.id *= b.id"),
        // Pins current behaviour; looks wrong because the block's query loses its own indent: its column sits flush with
        // its SELECT instead of under it, as IndentBlock strips the indent the lines after the first share.
        Breakdown(
            "TsqlBlock",
            SqlAnywhereSyntax.TransactSql,
            "BEGIN SELECT 1 END",
            "BlockBreakdown",
            "BEGIN\n     SELECT\n     1\nEND\n"),
        Breakdown(
            "TsqlExec",
            SqlAnywhereSyntax.TransactSql,
            "EXEC p @a = 'x'",
            "ProcedureBreakdown",
            "EXEC p\n     @a = 'x'"),
        Breakdown(
            "TsqlSlashComment",
            SqlAnywhereSyntax.TransactSql,
            "SELECT a // trailing\nFROM t",
            "RawSqlBreakdown",
            "SELECT a // trailing\nFROM t"),
    ];

    private static IEnumerable<TestCaseData> Scripts() =>
    [
        // Pins current behaviour; looks wrong because the comment before the semicolon is dropped from its statement,
        // where BigQuery and Redshift keep it.
        Script(
            "SlashComments",
            SqlAnywhereSyntax.Watcom,
            "// comment; x\nSELECT 1; SELECT 2 // trailing; y\n; SELECT 3",
            "// comment; x\nSELECT 1;\nSELECT \n     2;\nSELECT \n     3;"),
        Script(
            "NestedBlocks",
            SqlAnywhereSyntax.Watcom,
            "BEGIN DECLARE i INT; IF i = 1 THEN SELECT 1; ELSEIF i = 2 THEN SELECT 2; ELSE SELECT CASE WHEN i > 2 THEN 3 END; END IF; lbl: LOOP SET i = i + 1; IF i > 9 THEN LEAVE lbl; END IF; END LOOP lbl; FOR f AS c CURSOR FOR SELECT a FROM t DO SELECT f; END FOR; CASE i WHEN 1 THEN SELECT 1; END CASE; END; SELECT 2",
            "BEGIN\n     DECLARE i INT;\n     IF i = 1 THEN SELECT 1; ELSEIF i = 2 THEN SELECT 2; ELSE SELECT CASE WHEN i > 2 THEN 3 END; END IF;\n     lbl: LOOP SET i = i + 1; IF i > 9 THEN LEAVE lbl; END IF; END LOOP lbl;\n     FOR f AS c CURSOR FOR SELECT a FROM t DO SELECT f; END FOR;\n     CASE i WHEN 1 THEN SELECT 1; END CASE;\nEND;\nSELECT \n     2;"),
        Script(
            "GoSeparators",
            SqlAnywhereSyntax.Watcom,
            "SELECT 1\ngo\nSELECT 2\nGO 3\nSELECT 3",
            "SELECT \n     1;\ngo\nSELECT \n     2;\ngo\nSELECT \n     3;"),
        Script(
            "CommentsBeforeAndAfter",
            SqlAnywhereSyntax.Watcom,
            "-- first\nSELECT 1;\n/* second */ SELECT 2; // trailing",
            "-- first\nSELECT \n     1;\n/* second */\nSELECT \n     2;"),
        Script(
            "NestedIfElse",
            SqlAnywhereSyntax.TransactSql,
            "IF @a = 1 IF @b = 2 SELECT 1 ELSE SELECT 2 ELSE SELECT 3 SELECT 4",
            "IF @a = 1 IF @b = 2 SELECT 1 ELSE SELECT 2 ELSE SELECT 3\nSELECT \n     4\ngo"),
        Script(
            "SlashComments",
            SqlAnywhereSyntax.TransactSql,
            "SELECT 1 // a SELECT\nSELECT 2",
            "SELECT \n     1\n// a SELECT\nSELECT 2\ngo"),
        Script(
            "GoSeparators",
            SqlAnywhereSyntax.TransactSql,
            "SELECT 1\ngo\nSELECT 2\ngo 2\nSELECT 3",
            "SELECT \n     1\ngo\nSELECT \n     2\ngo\nSELECT \n     3\ngo"),
    ];
}
