using SqlTools.Breakdowns.SapAse;
using SqlTools.SqlBreakdown.Interfaces;
using Collection = SqlTools.Breakdowns.SapAse.QueryBreakdownCollection;

namespace SqlTools.SapAse.Tests.SapAse;

/// <summary>
/// #328: pins what SAP ASE's lexer, script splitter and clause cutter give today, through the public API only, so the
/// shared core lexer that will replace them can't change their output quietly. Each case is the output as it is, not
/// as it should be: where that looks wrong, a comment says why.
/// </summary>
[TestFixture]
public class LexerCharacterisationTests
{
    private static string Written(ISqlBreakdown breakdown) => breakdown.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n");

    private static IEnumerable<string> Kinds(Collection script) => script.Breakdowns.Select(breakdown => breakdown.GetType().Name);

    [TestCaseSource(nameof(Splits))]
    public void SplitStatements_IsPinned(string script, string[] statements, string[] kinds)
    {
        var collection = new Collection();
        collection.ParseScript(script);

        Assert.Multiple(() =>
        {
            Assert.That(Collection.SplitStatements(script), Is.EqualTo(statements));
            Assert.That(Kinds(collection), Is.EqualTo(kinds));
        });
    }

    [TestCaseSource(nameof(Breakdowns))]
    public void StatementBreakdown_IsPinned(string sql, string kind, string written)
    {
        var breakdown = StatementBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(breakdown.GetType().Name, Is.EqualTo(kind));
            Assert.That(Written(breakdown), Is.EqualTo(written));
        });
    }

    [TestCaseSource(nameof(Scripts))]
    public void GetAseScript_IsPinned(string script, string written)
    {
        var collection = new Collection();
        collection.ParseScript(script);

        Assert.That(collection.GetAseScript().ReplaceLineEndings("\n"), Is.EqualTo(written));
    }

    private static TestCaseData Split(string name, string script, string[] statements, string[] kinds)
        => new TestCaseData(script, statements, kinds).SetArgDisplayNames(name);

    private static TestCaseData Breakdown(string name, string sql, string kind, string written)
        => new TestCaseData(sql, kind, written).SetArgDisplayNames(name);

    private static TestCaseData Script(string name, string script, string written)
        => new TestCaseData(script, written).SetArgDisplayNames(name);

    private static IEnumerable<TestCaseData> Splits() =>
    [
        Split(
            "GoSeparators",
            "SELECT 1\ngo\nSELECT 2\nGO 5\nSELECT 3\n  go  \nselect 4",
            ["SELECT 1", "SELECT 2", "SELECT 3", "select 4"],
            ["QueryBreakdown", "QueryBreakdown", "QueryBreakdown", "QueryBreakdown"]),
        Split(
            "GoNotAlone",
            "SELECT 1 go\nSELECT 2\ngo;\nSELECT 3\ngo x\nSELECT 4",
            ["SELECT 1 go", "SELECT 2\ngo", "SELECT 3\ngo x", "SELECT 4"],
            ["QueryBreakdown", "QueryBreakdown", "QueryBreakdown", "QueryBreakdown"]),
        Split(
            "GoInStringAndComment",
            "SELECT 'a\ngo\nb'\n/*\ngo\n*/\nSELECT 2\n-- go\nSELECT 3",
            ["SELECT 'a\ngo\nb'", "/*\ngo\n*/\nSELECT 2", "-- go\nSELECT 3"],
            ["QueryBreakdown", "QueryBreakdown", "QueryBreakdown"]),
        Split(
            "GoMidStatement",
            "SELECT a\ngo\nFROM t",
            ["SELECT a", "FROM t"],
            ["QueryBreakdown", "RawSqlBreakdown"]),
        Split(
            "EmptyBatches",
            "go\ngo\nSELECT 1\ngo\n\ngo",
            ["SELECT 1"],
            ["QueryBreakdown"]),
        Split(
            "GoWithWindowsLineEndings",
            "SELECT 1\r\ngo\r\nSELECT 2\r\n",
            ["SELECT 1", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "OldOuterJoins",
            "SELECT * FROM a, b WHERE a.id *= b.id AND a.x =* b.x SELECT 2",
            ["SELECT * FROM a, b WHERE a.id *= b.id AND a.x =* b.x", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "NothingBetweenStatements",
            "DECLARE @n int SELECT @n = 1 UPDATE t SET a = @n DELETE t WHERE a = 1 INSERT t VALUES (1) EXEC p PRINT 'x'",
            ["DECLARE @n int", "SELECT @n = 1", "UPDATE t SET a = @n", "DELETE t WHERE a = 1", "INSERT t VALUES (1)", "EXEC p", "PRINT 'x'"],
            ["RawSqlBreakdown", "QueryBreakdown", "UpdateBreakdown", "DeleteBreakdown", "InsertBreakdown", "ProcedureBreakdown", "RawSqlBreakdown"]),
        Split(
            "NestedBlocksWithCase",
            "BEGIN SELECT CASE WHEN a = 1 THEN 'end' ELSE 'x' END BEGIN SELECT 1 END END SELECT 2",
            ["BEGIN SELECT CASE WHEN a = 1 THEN 'end' ELSE 'x' END BEGIN SELECT 1 END END", "SELECT 2"],
            ["BlockBreakdown", "QueryBreakdown"]),
        Split(
            "NestedIfElse",
            "IF @a = 1 IF @b = 2 SELECT 1 ELSE SELECT 2 ELSE SELECT 3 SELECT 4",
            ["IF @a = 1 IF @b = 2 SELECT 1 ELSE SELECT 2 ELSE SELECT 3", "SELECT 4"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "IfWithBlocks",
            "IF EXISTS (SELECT 1 FROM t) BEGIN PRINT 'a' END ELSE BEGIN PRINT 'b' END SELECT 2",
            ["IF EXISTS (SELECT 1 FROM t) BEGIN PRINT 'a' END ELSE BEGIN PRINT 'b' END", "SELECT 2"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "While",
            "WHILE @i < 3 BEGIN SELECT @i = @i + 1 IF @i = 2 BREAK END PRINT 'x'",
            ["WHILE @i < 3 BEGIN SELECT @i = @i + 1 IF @i = 2 BREAK END", "PRINT 'x'"],
            ["RawSqlBreakdown", "RawSqlBreakdown"]),
        Split(
            "TriggerUpdateTest",
            "CREATE TRIGGER tr ON t FOR UPDATE AS IF UPDATE(a) SELECT 1 SELECT 2\ngo\nSELECT 3",
            ["CREATE TRIGGER tr ON t FOR UPDATE AS IF UPDATE(a) SELECT 1 SELECT 2", "SELECT 3"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "CreateProcRunsToBatchEnd",
            "CREATE PROC p AS SELECT 1 SELECT 2\ngo\nEXEC p",
            ["CREATE PROC p AS SELECT 1 SELECT 2", "EXEC p"],
            ["RawSqlBreakdown", "ProcedureBreakdown"]),
        Split(
            "TransactionBegins",
            "BEGIN TRAN SELECT 1 COMMIT TRAN BEGIN TRANSACTION t1 SAVE TRAN s ROLLBACK TRAN s COMMIT",
            ["BEGIN TRAN", "SELECT 1", "COMMIT TRAN", "BEGIN TRANSACTION t1", "SAVE TRAN s", "ROLLBACK TRAN s", "COMMIT"],
            ["TransactionBreakdown", "QueryBreakdown", "TransactionBreakdown", "TransactionBreakdown", "TransactionBreakdown", "TransactionBreakdown", "TransactionBreakdown"]),
        Split(
            "QuotedNames",
            "SELECT [a;b], \"select\", [x]]y] FROM [t] SELECT 2",
            ["SELECT [a;b], \"select\", [x]]y] FROM [t]", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "UnclosedBracketName",
            "SELECT [abc SELECT 2",
            ["SELECT [abc SELECT 2"],
            ["QueryBreakdown"]),
        Split(
            "UnclosedDoubleQuote",
            "SELECT \"abc SELECT 2",
            ["SELECT \"abc SELECT 2"],
            ["QueryBreakdown"]),
        Split(
            "UnclosedString",
            "SELECT 'abc\nSELECT 2",
            ["SELECT 'abc\nSELECT 2"],
            ["QueryBreakdown"]),
        Split(
            "UnclosedBlockComment",
            "SELECT 1 /* x\nSELECT 2",
            ["SELECT 1 /* x\nSELECT 2"],
            ["QueryBreakdown"]),
        Split(
            "BackslashIsNotAnEscape",
            "SELECT 'a\\' SELECT 2",
            ["SELECT 'a\\'", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "MembersThatLookLikeKeywords",
            "SELECT t.select, t.end, t.if, t.begin FROM t SELECT 2",
            ["SELECT t.select, t.end, t.if, t.begin FROM t", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "VariablesAndTempTables",
            "SELECT @@rowcount, @x#y, #temp.a FROM #temp SELECT 2",
            ["SELECT @@rowcount, @x#y, #temp.a FROM #temp", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "SetOperators",
            "SELECT 1 UNION ALL SELECT 2 UNION SELECT 3 SELECT 4",
            ["SELECT 1 UNION ALL SELECT 2 UNION SELECT 3", "SELECT 4"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "InsertSources",
            "INSERT INTO t SELECT 1 SELECT 2 INSERT t EXEC p EXEC q INSERT t VALUES (1) SELECT 3",
            ["INSERT INTO t SELECT 1", "SELECT 2", "INSERT t EXEC p", "EXEC q", "INSERT t VALUES (1)", "SELECT 3"],
            ["InsertBreakdown", "QueryBreakdown", "InsertBreakdown", "ProcedureBreakdown", "InsertBreakdown", "QueryBreakdown"]),
        Split(
            "UpdateSet",
            "UPDATE t SET a = 1 SET ROWCOUNT 0",
            ["UPDATE t SET a = 1", "SET ROWCOUNT 0"],
            ["UpdateBreakdown", "RawSqlBreakdown"]),
        Split(
            "Grant",
            "GRANT SELECT, UPDATE ON t TO u SELECT 1 REVOKE SELECT ON t FROM u SELECT 2",
            ["GRANT SELECT, UPDATE ON t TO u", "SELECT 1", "REVOKE SELECT ON t FROM u", "SELECT 2"],
            ["RawSqlBreakdown", "QueryBreakdown", "RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "Semicolons",
            "SELECT 1; SELECT 2;; ; SELECT 3;",
            ["SELECT 1", "SELECT 2", "SELECT 3"],
            ["QueryBreakdown", "QueryBreakdown", "QueryBreakdown"]),
        Split(
            "StrayEnd",
            "END SELECT 1",
            ["END", "SELECT 1"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "CursorForSelect",
            "DECLARE c CURSOR FOR SELECT a FROM t FOR UPDATE OPEN c FETCH c CLOSE c DEALLOCATE CURSOR c",
            ["DECLARE c CURSOR FOR SELECT a FROM t FOR UPDATE", "OPEN c", "FETCH c", "CLOSE c", "DEALLOCATE CURSOR c"],
            ["RawSqlBreakdown", "RawSqlBreakdown", "RawSqlBreakdown", "RawSqlBreakdown", "RawSqlBreakdown"]),
        Split(
            "CommentsBeforeAndAfter",
            "-- first\nSELECT 1\n/* second */ SELECT 2 -- trailing",
            ["-- first\nSELECT 1", "/* second */ SELECT 2 -- trailing"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "OnlyComments",
            "-- just\n/* comments */",
            [],
            []),
        Split(
            "Empty",
            "",
            [],
            []),
        Split(
            "AlterDrop",
            "ALTER TABLE t DROP c SELECT 1",
            ["ALTER TABLE t DROP c", "SELECT 1"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "CteAndOffsetFetch",
            "WITH c AS (SELECT 1 a) SELECT a FROM c SELECT a FROM t ORDER BY a OFFSET 1 ROWS FETCH NEXT 2 ROWS ONLY SELECT 3",
            ["WITH c AS (SELECT 1 a) SELECT a FROM c", "SELECT a FROM t ORDER BY a OFFSET 1 ROWS FETCH NEXT 2 ROWS ONLY", "SELECT 3"],
            ["RawSqlBreakdown", "RawSqlBreakdown", "QueryBreakdown"]),
        // Pins current behaviour; looks wrong because the comment before the semicolon is dropped from its statement,
        // where BigQuery and Redshift keep it.
        Split(
            "TrailingComments",
            "SELECT 1 -- c\n; SELECT 2; -- trailing",
            ["SELECT 1", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "UnclosedBlock",
            "BEGIN SELECT 1 SELECT 2",
            ["BEGIN SELECT 1 SELECT 2"],
            ["RawSqlBreakdown"]),
    ];

    private static IEnumerable<TestCaseData> Breakdowns() =>
    [
        Breakdown(
            "OldLeftOuterJoin",
            "SELECT a.x, b.y FROM a, b WHERE a.id *= b.id",
            "QueryBreakdown",
            "SELECT \n     a.x, b.y\nFROM \n     a, b\nWHERE \n     a.id *= b.id\n"),
        Breakdown(
            "OldRightOuterJoin",
            "SELECT a.x FROM a, b WHERE a.id =* b.id AND a.z = 1",
            "QueryBreakdown",
            "SELECT \n     a.x\nFROM \n     a, b\nWHERE \n     a.id =* b.id AND a.z = 1\n"),
        Breakdown(
            "QuotedNames",
            "SELECT [order], \"end\", [a]]b] FROM [my table]",
            "QueryBreakdown",
            "SELECT \n     [order], \"end\", [a]]b]\nFROM \n     [my table]\n"),
        Breakdown(
            "UnclosedString",
            "SELECT 'unclosed",
            "QueryBreakdown",
            "SELECT \n     'unclosed\n"),
        // Pins current behaviour; looks wrong because the comment that's never closed is dropped from the written SQL.
        Breakdown(
            "UnclosedBlockComment",
            "SELECT a FROM t /* unclosed",
            "QueryBreakdown",
            "SELECT \n     a\nFROM \n     t\n"),
        Breakdown(
            "UnclosedBracketName",
            "SELECT a FROM [t",
            "QueryBreakdown",
            "SELECT \n     a\nFROM \n     [t\n"),
        // Pins current behaviour; looks wrong because t.from is cut as the FROM keyword: the columns end with "t."
        // and the FROM clause reads "FROM t".
        Breakdown(
            "MembersThatLookLikeKeywords",
            "SELECT t.end, t.select, t.from FROM t WHERE t.where = 1",
            "QueryBreakdown",
            "SELECT \n     t.end, t.select, t.\nFROM \n     FROM t\nWHERE \n     t.where = 1\n"),
        Breakdown(
            "Variables",
            "SELECT @@rowcount, @x FROM t WHERE a = @y",
            "QueryBreakdown",
            "SELECT \n     @@rowcount, @x\nFROM \n     t\nWHERE \n     a = @y\n"),
        Breakdown(
            "TempTable",
            "SELECT a FROM #temp WHERE #temp.b = 1",
            "QueryBreakdown",
            "SELECT \n     a\nFROM \n     #temp\nWHERE \n     #temp.b = 1\n"),
        Breakdown(
            "Numbers",
            "SELECT 0x1F, .5, 1e3, 1. FROM t",
            "QueryBreakdown",
            "SELECT \n     0x1F, .5, 1e3, 1.\nFROM \n     t\n"),
        Breakdown(
            "Comments",
            "SELECT a -- trailing\nFROM t /* block */\nWHERE b = 'multi\nline'",
            "QueryBreakdown",
            "SELECT \n     -- trailing\n     a\nFROM \n     /* block */\n     t\nWHERE \n     b = 'multi\nline'\n"),
        Breakdown(
            "Top",
            "SELECT TOP 5 a FROM t ORDER BY a",
            "QueryBreakdown",
            "SELECT \n     TOP 5 a\nFROM \n     t\nORDER BY \n     a\n"),
        Breakdown(
            "UpdateFromOldJoin",
            "UPDATE t SET a = 'x' FROM t, u WHERE t.id *= u.id",
            "UpdateBreakdown",
            "UPDATE \n     t\nSET \n     a = 'x'\nFROM \n     t, u\nWHERE \n     t.id *= u.id\n"),
        Breakdown(
            "Insert",
            "INSERT INTO t (a) VALUES ('x;y')",
            "InsertBreakdown",
            "INSERT INTO \n     t (a)\nVALUES \n     ('x;y')\n"),
        Breakdown(
            "Delete",
            "DELETE t FROM t, u WHERE t.id = u.id",
            "DeleteBreakdown",
            "DELETE FROM \n     t\nFROM \n     t, u\nWHERE \n     t.id = u.id\n"),
        Breakdown(
            "Exec",
            "EXEC p @a = 'x', @b = 1",
            "ProcedureBreakdown",
            "EXEC p\n     @a = 'x',\n     @b = 1"),
        // Pins current behaviour; looks wrong because the block's query loses its own indent: its column sits flush with
        // its SELECT instead of under it, as IndentBlock strips the indent the lines after the first share.
        Breakdown(
            "Block",
            "BEGIN SELECT 1 END",
            "BlockBreakdown",
            "BEGIN\n     SELECT\n     1\nEND\n"),
        Breakdown(
            "Transaction",
            "BEGIN TRAN",
            "TransactionBreakdown",
            "BEGIN TRAN"),
        Breakdown(
            "WindowsLineEndings",
            "SELECT\r\n  a\r\nFROM t\r\nWHERE b = 1",
            "QueryBreakdown",
            "SELECT \n     a\nFROM \n     t\nWHERE \n     b = 1\n"),
        Breakdown(
            "KeywordsInBrackets",
            "SELECT (SELECT MAX(x) FROM u WHERE u.id = t.id) AS m FROM t WHERE a IN (SELECT a FROM v GROUP BY a)",
            "QueryBreakdown",
            "SELECT \n     (SELECT MAX(x) FROM u WHERE u.id = t.id) AS m\nFROM \n     t\nWHERE \n     a IN (SELECT a FROM v GROUP BY a)\n"),
    ];

    private static IEnumerable<TestCaseData> Scripts() =>
    [
        Script(
            "GoSeparators",
            "SELECT 1\ngo\nSELECT 2\nGO 5\nSELECT 3\n  go  \nselect 4",
            "SELECT \n     1\ngo\nSELECT \n     2\ngo\nSELECT \n     3\ngo\nSELECT \n     4\ngo"),
        Script(
            "OldOuterJoins",
            "SELECT * FROM a, b WHERE a.id *= b.id AND a.x =* b.x SELECT 2",
            "SELECT \n     *\nFROM \n     a, b\nWHERE \n     a.id *= b.id AND a.x =* b.x\nSELECT \n     2\ngo"),
        Script(
            "NestedIfElse",
            "IF @a = 1 IF @b = 2 SELECT 1 ELSE SELECT 2 ELSE SELECT 3 SELECT 4",
            "IF @a = 1 IF @b = 2 SELECT 1 ELSE SELECT 2 ELSE SELECT 3\nSELECT \n     4\ngo"),
        Script(
            "CommentsBeforeAndAfter",
            "-- first\nSELECT 1\n/* second */ SELECT 2 -- trailing",
            "-- first\nSELECT \n     1\n/* second */\nSELECT \n     -- trailing\n     2\ngo"),
    ];
}
