using SqlTools.Breakdowns.BigQuery;
using SqlTools.SqlBreakdown.Interfaces;
using Collection = SqlTools.Breakdowns.BigQuery.QueryBreakdownCollection;

namespace SqlTools.BigQuery.Tests.BigQuery;

/// <summary>
/// #328: pins what BigQuery's lexer, script splitter and clause cutter give today, through the public API only, so the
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
    public void GetBigQueryScript_IsPinned(string script, string written)
    {
        var collection = new Collection();
        collection.ParseScript(script);

        Assert.That(collection.GetBigQueryScript().ReplaceLineEndings("\n"), Is.EqualTo(written));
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
            "UnclosedString",
            "SELECT 'abc; SELECT 2",
            ["SELECT 'abc; SELECT 2"],
            ["QueryBreakdown"]),
        Split(
            "UnclosedDoubleQuote",
            "SELECT \"abc; SELECT 2",
            ["SELECT \"abc; SELECT 2"],
            ["QueryBreakdown"]),
        Split(
            "UnclosedTripleQuote",
            "SELECT '''abc; SELECT 2",
            ["SELECT '''abc; SELECT 2"],
            ["QueryBreakdown"]),
        Split(
            "UnclosedBlockComment",
            "SELECT 1; /* never closed; SELECT 2",
            ["SELECT 1", "/* never closed; SELECT 2"],
            ["QueryBreakdown", "RawSqlBreakdown"]),
        Split(
            "UnclosedBacktick",
            "SELECT `a;b FROM t; SELECT 2",
            ["SELECT `a;b FROM t; SELECT 2"],
            ["QueryBreakdown"]),
        Split(
            "TripleQuotedStrings",
            "SELECT '''a;\nb''', \"\"\"c;\"\"\"; SELECT 2",
            ["SELECT '''a;\nb''', \"\"\"c;\"\"\"", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "PrefixedStrings",
            "SELECT r'\\d;', b'x;', rb'y;', br\"z;\", R'''w;'''; SELECT 2",
            ["SELECT r'\\d;', b'x;', rb'y;', br\"z;\", R'''w;'''", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "BackslashEscapedQuote",
            "SELECT 'it\\'s; ok', \"a\\\";b\"; SELECT 2",
            ["SELECT 'it\\'s; ok', \"a\\\";b\"", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "StringEndingInBackslash",
            "SELECT 'abc\\",
            ["SELECT 'abc\\"],
            ["QueryBreakdown"]),
        Split(
            "HashAndDashComments",
            "SELECT 1 # a; b\n; SELECT 2 -- c; d\n; SELECT 3",
            ["SELECT 1 # a; b", "SELECT 2 -- c; d", "SELECT 3"],
            ["QueryBreakdown", "QueryBreakdown", "QueryBreakdown"]),
        Split(
            "OnlyComments",
            "-- only; a comment\n/* and; another */ # and; a hash",
            [],
            []),
        Split(
            "OnlySemicolons",
            " ; ;; ; ",
            [],
            []),
        Split(
            "Empty",
            "",
            [],
            []),
        Split(
            "DashedProjectNames",
            "SELECT * FROM my-project.dataset.table; SELECT a-b FROM t; SELECT 1 FROM my-table; SELECT x FROM d.t WHERE end-t.x > 0",
            ["SELECT * FROM my-project.dataset.table", "SELECT a-b FROM t", "SELECT 1 FROM my-table", "SELECT x FROM d.t WHERE end-t.x > 0"],
            ["QueryBreakdown", "QueryBreakdown", "QueryBreakdown", "QueryBreakdown"]),
        Split(
            "DashedNameWithKeywordParts",
            "SELECT 1 FROM my-begin.if-set.t; INSERT INTO p-1.d.t VALUES (1); SELECT 2",
            ["SELECT 1 FROM my-begin.if-set.t", "INSERT INTO p-1.d.t VALUES (1)", "SELECT 2"],
            ["QueryBreakdown", "InsertBreakdown", "QueryBreakdown"]),
        Split(
            "MembersThatLookLikeKeywords",
            "SELECT t.end, t.if, t.begin, t.loop, t.case FROM t; SELECT 2",
            ["SELECT t.end, t.if, t.begin, t.loop, t.case FROM t", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "NestedBlocks",
            "BEGIN BEGIN SELECT 1; END; IF a THEN BEGIN SELECT 2; END; END IF; END; SELECT 3",
            ["BEGIN BEGIN SELECT 1; END; IF a THEN BEGIN SELECT 2; END; END IF; END", "SELECT 3"],
            ["BlockBreakdown", "QueryBreakdown"]),
        Split(
            "TransactionBegins",
            "BEGIN; SELECT 1; COMMIT; BEGIN TRANSACTION; SELECT 2; COMMIT TRANSACTION",
            ["BEGIN", "SELECT 1", "COMMIT", "BEGIN TRANSACTION", "SELECT 2", "COMMIT TRANSACTION"],
            ["TransactionBreakdown", "QueryBreakdown", "TransactionBreakdown", "TransactionBreakdown", "QueryBreakdown", "TransactionBreakdown"]),
        Split(
            "CaseExpressionAndStatement",
            "SELECT CASE WHEN a THEN ';' ELSE 'x' END FROM t; CASE x WHEN 1 THEN SELECT CASE WHEN y THEN 1 END; END CASE; SELECT 2",
            ["SELECT CASE WHEN a THEN ';' ELSE 'x' END FROM t", "CASE x WHEN 1 THEN SELECT CASE WHEN y THEN 1 END; END CASE", "SELECT 2"],
            ["QueryBreakdown", "RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "IfFunctionAndStatement",
            "SELECT IF(a, ';', 'b') FROM t; IF a THEN SELECT IF(b, 1, 2); END IF; SELECT 3",
            ["SELECT IF(a, ';', 'b') FROM t", "IF a THEN SELECT IF(b, 1, 2); END IF", "SELECT 3"],
            ["QueryBreakdown", "RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "UnclosedBlock",
            "BEGIN SELECT 1; SELECT 2",
            ["BEGIN SELECT 1; SELECT 2"],
            ["RawSqlBreakdown"]),
        Split(
            "StrayEnd",
            "END; SELECT 1",
            ["END", "SELECT 1"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "LabelledBlock",
            "a: BEGIN SELECT 1; END a; SELECT 2",
            ["a: BEGIN SELECT 1; END a", "SELECT 2"],
            ["BlockBreakdown", "QueryBreakdown"]),
        Split(
            "SystemVariablesAndParameters",
            "SET @@dataset_id = 'd;'; SELECT @x, ? FROM t WHERE a = @@time_zone; SELECT 2",
            ["SET @@dataset_id = 'd;'", "SELECT @x, ? FROM t WHERE a = @@time_zone", "SELECT 2"],
            ["RawSqlBreakdown", "QueryBreakdown", "QueryBreakdown"]),
        Split(
            "PipeSyntax",
            "FROM t |> WHERE a = ';' |> SELECT a; SELECT 2",
            ["FROM t |> WHERE a = ';' |> SELECT a", "SELECT 2"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "ProcedureBody",
            "CREATE PROCEDURE d.p() BEGIN SELECT 1; END; CALL d.p()",
            ["CREATE PROCEDURE d.p() BEGIN SELECT 1; END", "CALL d.p()"],
            ["RawSqlBreakdown", "ProcedureBreakdown"]),
        Split(
            "ProcedureBodyAfterOptions",
            "CREATE OR REPLACE PROCEDURE d.p(x INT64) OPTIONS (strict_mode = FALSE) BEGIN IF x THEN SELECT 1; END IF; END; SELECT 2",
            ["CREATE OR REPLACE PROCEDURE d.p(x INT64) OPTIONS (strict_mode = FALSE) BEGIN IF x THEN SELECT 1; END IF; END", "SELECT 2"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        // Pins current behaviour; looks wrong because the splitter ignores bracket depth: a semicolon inside brackets
        // cuts the statement in two.
        Split(
            "SemicolonInsideBrackets",
            "SELECT (SELECT 1; ) AS x; SELECT 2",
            ["SELECT (SELECT 1", ") AS x", "SELECT 2"],
            ["QueryBreakdown", "RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "ArraysAndOffsets",
            "SELECT a[OFFSET(0)], [1, 2] FROM t; SELECT 2",
            ["SELECT a[OFFSET(0)], [1, 2] FROM t", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "WindowsLineEndings",
            "SELECT 1;\r\nSELECT 2\r\n;\r\n",
            ["SELECT 1", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "NumbersAndUnicode",
            "SELECT 1e10, 0x1F, 1.5, caf\u00E9 FROM t; SELECT 2",
            ["SELECT 1e10, 0x1F, 1.5, caf\u00E9 FROM t", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "TrailingComments",
            "SELECT 1 -- c\n; SELECT 2; -- trailing",
            ["SELECT 1 -- c", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "Loops",
            "WHILE a DO SET a = FALSE; END WHILE; REPEAT SET a = TRUE; UNTIL a END REPEAT; FOR r IN (SELECT 1 AS x) DO SELECT r.x; END FOR; SELECT 2",
            ["WHILE a DO SET a = FALSE; END WHILE", "REPEAT SET a = TRUE; UNTIL a END REPEAT", "FOR r IN (SELECT 1 AS x) DO SELECT r.x; END FOR", "SELECT 2"],
            ["RawSqlBreakdown", "RawSqlBreakdown", "RawSqlBreakdown", "QueryBreakdown"]),
    ];

    private static IEnumerable<TestCaseData> Breakdowns() =>
    [
        Breakdown(
            "BacktickTableAndStringWithComment",
            "SELECT a, 'x -- y' AS s FROM `my-project.d.t` WHERE b = 1",
            "QueryBreakdown",
            "SELECT \n     a, 'x -- y' AS s\nFROM \n     `my-project.d.t`\nWHERE \n     b = 1\n"),
        Breakdown(
            "DashedProjectName",
            "SELECT * FROM my-project.dataset.table WHERE x = 1",
            "QueryBreakdown",
            "SELECT \n     *\nFROM \n     my-project.dataset.table\nWHERE \n     x = 1\n"),
        Breakdown(
            "MembersThatLookLikeKeywords",
            "SELECT t.end, t.select, t.from FROM t WHERE t.where = 1",
            "QueryBreakdown",
            "SELECT \n     t.end, t.select, t.from\nFROM \n     t\nWHERE \n     t.where = 1\n"),
        Breakdown(
            "CommentsAndMultilineString",
            "SELECT a -- trailing; comment\nFROM t # hash\nWHERE b = '''multi\nline'''",
            "QueryBreakdown",
            "SELECT \n     -- trailing; comment\n     a\nFROM \n     # hash\n     t\nWHERE \n     b = '''multi\nline'''\n"),
        Breakdown(
            "UnclosedString",
            "SELECT 'unclosed",
            "QueryBreakdown",
            "SELECT \n     'unclosed\n"),
        Breakdown(
            "UnclosedBlockComment",
            "SELECT a FROM t /* unclosed",
            "QueryBreakdown",
            "SELECT \n     a\nFROM \n     t /* unclosed\n"),
        Breakdown(
            "UnclosedBacktick",
            "SELECT a FROM `t",
            "QueryBreakdown",
            "SELECT \n     a\nFROM \n     `t\n"),
        Breakdown(
            "IsDistinctFrom",
            "SELECT a FROM t WHERE a IS DISTINCT FROM b",
            "QueryBreakdown",
            "SELECT \n     a\nFROM \n     t\nWHERE \n     a IS DISTINCT FROM b\n"),
        Breakdown(
            "LimitOffset",
            "SELECT a FROM t LIMIT 10 OFFSET 5",
            "QueryBreakdown",
            "SELECT \n     a\nFROM \n     t\nLIMIT 10 OFFSET 5\n"),
        Breakdown(
            "OffsetAsName",
            "SELECT offset FROM t",
            "QueryBreakdown",
            "SELECT \n     offset\nFROM \n     t\n"),
        Breakdown(
            "UnionAllOrderBy",
            "SELECT a FROM t UNION ALL SELECT b FROM u ORDER BY 1",
            "QueryBreakdown",
            "SELECT \n     a\nFROM \n     t\nUNION ALL SELECT b FROM u\nORDER BY \n     1\n"),
        Breakdown(
            "SelectExcept",
            "SELECT * EXCEPT (a) FROM t",
            "QueryBreakdown",
            "SELECT \n     * EXCEPT (a)\nFROM \n     t\n"),
        Breakdown(
            "Pipe",
            "FROM t |> WHERE a > 1",
            "RawSqlBreakdown",
            "FROM t |> WHERE a > 1"),
        Breakdown(
            "UpdateDashed",
            "UPDATE my-project.d.t SET a = 1 WHERE TRUE",
            "UpdateBreakdown",
            "UPDATE \n     my-project.d.t\nSET \n     a = 1\nWHERE \n     TRUE\n"),
        Breakdown(
            "InsertStringWithSemicolon",
            "INSERT INTO my-project.d.t (a) VALUES ('x;y')",
            "InsertBreakdown",
            "INSERT INTO \n     my-project.d.t (a)\nVALUES \n     ('x;y')\n"),
        Breakdown(
            "DeleteRawString",
            "DELETE FROM `p.d.t` WHERE a = r'\\d'",
            "DeleteBreakdown",
            "DELETE FROM \n     `p.d.t`\nWHERE \n     a = r'\\d'\n"),
        Breakdown(
            "Minus",
            "SELECT a-b, end-t.x FROM t",
            "QueryBreakdown",
            "SELECT \n     a-b, end-t.x\nFROM \n     t\n"),
        Breakdown(
            "Variables",
            "SELECT @@error.message, @p, ? FROM t",
            "QueryBreakdown",
            "SELECT \n     @@error.message, @p, ?\nFROM \n     t\n"),
        Breakdown(
            "BackslashEscape",
            "SELECT a FROM t WHERE b = 'it\\'s'",
            "QueryBreakdown",
            "SELECT \n     a\nFROM \n     t\nWHERE \n     b = 'it\\'s'\n"),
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
        // Pins current behaviour; looks wrong because the block's query loses its own indent: its column sits flush with
        // its SELECT instead of under it, as IndentBlock strips the indent the lines after the first share.
        Breakdown(
            "Block",
            "BEGIN SELECT 1; END",
            "BlockBreakdown",
            "BEGIN\n     SELECT\n     1;\nEND\n"),
        Breakdown(
            "Call",
            "CALL `p.d.proc`('a;b', @x)",
            "ProcedureBreakdown",
            "CALL `p.d.proc`('a;b', @x)"),
    ];

    private static IEnumerable<TestCaseData> Scripts() =>
    [
        Script(
            "TripleQuotedStrings",
            "SELECT '''a;\nb''', \"\"\"c;\"\"\"; SELECT 2",
            "SELECT \n     '''a;\nb''', \"\"\"c;\"\"\";\nSELECT \n     2;"),
        Script(
            "HashAndDashComments",
            "SELECT 1 # a; b\n; SELECT 2 -- c; d\n; SELECT 3",
            "SELECT \n     # a; b\n     1;\nSELECT \n     -- c; d\n     2;\nSELECT \n     3;"),
        Script(
            "DashedProjectNames",
            "SELECT * FROM my-project.dataset.table; SELECT a-b FROM t; SELECT 1 FROM my-table; SELECT x FROM d.t WHERE end-t.x > 0",
            "SELECT \n     *\nFROM \n     my-project.dataset.table;\nSELECT \n     a-b\nFROM \n     t;\nSELECT \n     1\nFROM \n     my-table;\nSELECT \n     x\nFROM \n     d.t\nWHERE \n     end-t.x > 0;"),
        // Pins current behaviour; looks wrong because the block's query loses its own indent: its column sits flush with
        // its SELECT instead of under it, as IndentBlock strips the indent the lines after the first share.
        Script(
            "NestedBlocks",
            "BEGIN BEGIN SELECT 1; END; IF a THEN BEGIN SELECT 2; END; END IF; END; SELECT 3",
            "BEGIN\n     BEGIN\n          SELECT\n          1;\n     END;\n     IF a THEN BEGIN SELECT 2; END; END IF;\nEND;\nSELECT \n     3;"),
    ];
}
