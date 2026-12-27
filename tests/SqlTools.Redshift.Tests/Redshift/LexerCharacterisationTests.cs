using SqlTools.Breakdowns.Redshift;
using SqlTools.SqlBreakdown.Interfaces;
using Collection = SqlTools.Breakdowns.Redshift.QueryBreakdownCollection;

namespace SqlTools.Redshift.Tests.Redshift;

/// <summary>
/// #328: pins what Redshift's lexer, script splitter and clause cutter give today, through the public API only, so the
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
    public void GetRedshiftScript_IsPinned(string script, string written)
    {
        var collection = new Collection();
        collection.ParseScript(script);

        Assert.That(collection.GetRedshiftScript().ReplaceLineEndings("\n"), Is.EqualTo(written));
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
            "DollarBody",
            "CREATE PROCEDURE p() AS $$ BEGIN SELECT 1; END; $$ LANGUAGE plpgsql; SELECT 2",
            ["CREATE PROCEDURE p() AS $$ BEGIN SELECT 1; END; $$ LANGUAGE plpgsql", "SELECT 2"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "TaggedDollarBody",
            "CREATE FUNCTION f() RETURNS int AS $f$ SELECT '$$;'; $f$ LANGUAGE sql; SELECT 2",
            ["CREATE FUNCTION f() RETURNS int AS $f$ SELECT '$$;'; $f$ LANGUAGE sql", "SELECT 2"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "UnclosedDollarBody",
            "CREATE PROCEDURE p() AS $$ BEGIN; SELECT 1",
            ["CREATE PROCEDURE p() AS $$ BEGIN; SELECT 1"],
            ["RawSqlBreakdown"]),
        Split(
            "PositionalParameters",
            "PREPARE s (int) AS SELECT $1; EXECUTE s (1); SELECT $2",
            ["PREPARE s (int) AS SELECT $1", "EXECUTE s (1)", "SELECT $2"],
            ["RawSqlBreakdown", "RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "QuoteEscapes",
            "SELECT 'it''s; a', 'it\\'s; b'; SELECT 2",
            ["SELECT 'it''s; a', 'it\\'s; b'", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "UnclosedString",
            "SELECT 'abc; SELECT 2",
            ["SELECT 'abc; SELECT 2"],
            ["QueryBreakdown"]),
        Split(
            "StringEndingInBackslash",
            "SELECT 'abc\\",
            ["SELECT 'abc\\"],
            ["QueryBreakdown"]),
        Split(
            "QuotedNames",
            "SELECT \"a;b\", \"x\"\"y;\" FROM \"end\"; SELECT 2",
            ["SELECT \"a;b\", \"x\"\"y;\" FROM \"end\"", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "UnclosedQuotedName",
            "SELECT \"a; SELECT 2",
            ["SELECT \"a; SELECT 2"],
            ["QueryBreakdown"]),
        Split(
            "Comments",
            "SELECT 1 -- a; b\n; /* c; d */ SELECT 2; # not a comment\nSELECT 3",
            ["SELECT 1 -- a; b", "/* c; d */ SELECT 2", "# not a comment\nSELECT 3"],
            ["QueryBreakdown", "QueryBreakdown", "RawSqlBreakdown"]),
        Split(
            "UnclosedBlockComment",
            "SELECT 1; /* x; SELECT 2",
            ["SELECT 1", "/* x; SELECT 2"],
            ["QueryBreakdown", "RawSqlBreakdown"]),
        Split(
            "OnlyComments",
            "-- one; two\n/* three; */",
            [],
            []),
        Split(
            "OnlySemicolons",
            ";; ; ",
            [],
            []),
        Split(
            "Empty",
            "",
            [],
            []),
        Split(
            "MembersThatLookLikeKeywords",
            "SELECT t.end, t.begin, t.loop, t.case, t.if FROM t; SELECT 2",
            ["SELECT t.end, t.begin, t.loop, t.case, t.if FROM t", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "TransactionBegins",
            "BEGIN; SELECT 1; END; BEGIN TRANSACTION; SELECT 2; COMMIT; BEGIN WORK; ABORT; BEGIN ISOLATION LEVEL SERIALIZABLE; END TRANSACTION; BEGIN READ WRITE; COMMIT",
            ["BEGIN", "SELECT 1", "END", "BEGIN TRANSACTION", "SELECT 2", "COMMIT", "BEGIN WORK", "ABORT", "BEGIN ISOLATION LEVEL SERIALIZABLE", "END TRANSACTION", "BEGIN READ WRITE", "COMMIT"],
            ["TransactionBreakdown", "QueryBreakdown", "TransactionBreakdown", "TransactionBreakdown", "QueryBreakdown", "TransactionBreakdown", "TransactionBreakdown", "TransactionBreakdown", "TransactionBreakdown", "TransactionBreakdown", "TransactionBreakdown", "TransactionBreakdown"]),
        Split(
            "BlockOutsideDollars",
            "DECLARE a INT; BEGIN IF a THEN a := 1; ELSE LOOP EXIT; END LOOP; END IF; END; SELECT 2",
            ["DECLARE a INT; BEGIN IF a THEN a := 1; ELSE LOOP EXIT; END LOOP; END IF; END", "SELECT 2"],
            ["BlockBreakdown", "QueryBreakdown"]),
        Split(
            "DeclareCursor",
            "DECLARE c CURSOR FOR SELECT 1; FETCH NEXT FROM c; CLOSE c",
            ["DECLARE c CURSOR FOR SELECT 1", "FETCH NEXT FROM c", "CLOSE c"],
            ["RawSqlBreakdown", "RawSqlBreakdown", "RawSqlBreakdown"]),
        Split(
            "DeclareNoScrollCursor",
            "DECLARE c NO SCROLL CURSOR FOR SELECT 1; SELECT 2",
            ["DECLARE c NO SCROLL CURSOR FOR SELECT 1", "SELECT 2"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "Label",
            "<<outer>> BEGIN SELECT 1; END; SELECT 2",
            ["<<outer>> BEGIN SELECT 1; END", "SELECT 2"],
            ["BlockBreakdown", "QueryBreakdown"]),
        Split(
            "CaseExpression",
            "SELECT CASE WHEN a THEN ';' END FROM t; SELECT 2",
            ["SELECT CASE WHEN a THEN ';' END FROM t", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "CastsAndOperators",
            "SELECT a::int, b || c, d <> e FROM t; SELECT 2",
            ["SELECT a::int, b || c, d <> e FROM t", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "WhileLoop",
            "WHILE a < 3 LOOP a := a + 1; END LOOP; SELECT 2",
            ["WHILE a < 3 LOOP a := a + 1; END LOOP", "SELECT 2"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "IfFunctionMidStatement",
            "SELECT IF(1, 2); SELECT 2",
            ["SELECT IF(1, 2)", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "MissingEndIf",
            "BEGIN IF a THEN SELECT 1; END; SELECT 2",
            ["BEGIN IF a THEN SELECT 1; END; SELECT 2"],
            ["RawSqlBreakdown"]),
        Split(
            "StrayEnd",
            "END IF; SELECT 1",
            ["END IF", "SELECT 1"],
            ["RawSqlBreakdown", "QueryBreakdown"]),
        // Pins current behaviour; looks wrong because the splitter ignores bracket depth: a semicolon inside brackets
        // cuts the statement in two.
        Split(
            "SemicolonInsideBrackets",
            "SELECT (SELECT 1; ) AS x; SELECT 2",
            ["SELECT (SELECT 1", ") AS x", "SELECT 2"],
            ["QueryBreakdown", "RawSqlBreakdown", "QueryBreakdown"]),
        Split(
            "WindowsLineEndings",
            "SELECT 1;\r\nSELECT 2\r\n;\r\n",
            ["SELECT 1", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "DollarInWord",
            "SELECT a$b, $1x FROM t$1; SELECT 2",
            ["SELECT a$b, $1x FROM t$1", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "TrailingComments",
            "SELECT 1 -- c\n; SELECT 2; -- trailing",
            ["SELECT 1 -- c", "SELECT 2"],
            ["QueryBreakdown", "QueryBreakdown"]),
        Split(
            "CopyAndUnload",
            "COPY t FROM 's3://b/k;x' IAM_ROLE 'arn' DELIMITER ';'; UNLOAD ('SELECT * FROM t WHERE a = ''x;''') TO 's3://b/p' IAM_ROLE 'arn'; SELECT 2",
            ["COPY t FROM 's3://b/k;x' IAM_ROLE 'arn' DELIMITER ';'", "UNLOAD ('SELECT * FROM t WHERE a = ''x;''') TO 's3://b/p' IAM_ROLE 'arn'", "SELECT 2"],
            ["CopyBreakdown", "UnloadBreakdown", "QueryBreakdown"]),
    ];

    private static IEnumerable<TestCaseData> Breakdowns() =>
    [
        Breakdown(
            "QuotedNames",
            "SELECT \"select\", \"a\"\"b\" FROM \"my table\" WHERE \"end\" = 1",
            "QueryBreakdown",
            "SELECT \n     \"select\", \"a\"\"b\"\nFROM \n     \"my table\"\nWHERE \n     \"end\" = 1\n"),
        // Pins current behaviour; looks wrong because t.from is cut as the FROM keyword: the columns end with "t."
        // and the FROM clause reads "FROM t".
        Breakdown(
            "MembersThatLookLikeKeywords",
            "SELECT t.end, t.select, t.from FROM t WHERE t.where = 1",
            "QueryBreakdown",
            "SELECT \n     t.end, t.select, t.\nFROM \n     FROM t\nWHERE \n     t.where = 1\n"),
        Breakdown(
            "PositionalParameters",
            "SELECT a FROM t WHERE b = $1 AND c = $2",
            "QueryBreakdown",
            "SELECT \n     a\nFROM \n     t\nWHERE \n     b = $1 AND c = $2\n"),
        Breakdown(
            "CastsAndConcat",
            "SELECT a::varchar(10) || 'x' AS y FROM t",
            "QueryBreakdown",
            "SELECT \n     a::varchar(10) || 'x' AS y\nFROM \n     t\n"),
        Breakdown(
            "QuoteEscapes",
            "SELECT 'it''s', 'it\\'s', E'\\n' FROM t",
            "QueryBreakdown",
            "SELECT \n     'it''s', 'it\\'s', E'\\n'\nFROM \n     t\n"),
        Breakdown(
            "CommentsAndMultilineString",
            "SELECT a -- trailing; comment\nFROM t /* block */\nWHERE b = 'multi\nline'",
            "QueryBreakdown",
            "SELECT \n     -- trailing; comment\n     a\nFROM \n     /* block */\n     t\nWHERE \n     b = 'multi\nline'\n"),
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
            "UnclosedQuotedName",
            "SELECT a FROM \"t",
            "QueryBreakdown",
            "SELECT \n     a\nFROM \n     \"t\n"),
        Breakdown(
            "Limit",
            "SELECT a FROM t ORDER BY a LIMIT 10 OFFSET 5",
            "QueryBreakdown",
            "SELECT \n     a\nFROM \n     t\nORDER BY \n     a\nLIMIT 10 OFFSET 5\n"),
        Breakdown(
            "Update",
            "UPDATE t SET a = 'x;y' FROM u WHERE t.id = u.id",
            "UpdateBreakdown",
            "UPDATE \n     t\nSET \n     a = 'x;y'\nFROM \n     u\nWHERE \n     t.id = u.id\n"),
        Breakdown(
            "InsertDollar",
            "INSERT INTO t (a) VALUES ($$x;y$$)",
            "InsertBreakdown",
            "INSERT INTO \n     t (a)\nVALUES \n     ($$x;y$$)\n"),
        Breakdown(
            "Delete",
            "DELETE FROM t USING u WHERE t.id = u.id",
            "DeleteBreakdown",
            "DELETE FROM \n     t\nUSING \n     u\nWHERE \n     t.id = u.id\n"),
        Breakdown(
            "Copy",
            "COPY t FROM 's3://b/k' IAM_ROLE 'arn' DELIMITER ';'",
            "CopyBreakdown",
            "COPY t\nFROM 's3://b/k'\nIAM_ROLE 'arn'\nDELIMITER ';'\n"),
        Breakdown(
            "Unload",
            "UNLOAD ('SELECT * FROM t WHERE a = ''x;''') TO 's3://b/p' IAM_ROLE 'arn'",
            "UnloadBreakdown",
            "UNLOAD ('SELECT * FROM t WHERE a = ''x;''')\nTO 's3://b/p'\nIAM_ROLE 'arn'\n"),
        // Pins current behaviour; looks wrong because the block's query loses its own indent: its column sits flush with
        // its SELECT instead of under it, as IndentBlock strips the indent the lines after the first share.
        Breakdown(
            "Block",
            "BEGIN SELECT 1; END",
            "BlockBreakdown",
            "BEGIN\n     SELECT\n     1;\nEND\n"),
        Breakdown(
            "Call",
            "CALL p('a;b', $1)",
            "ProcedureBreakdown",
            "CALL p('a;b', $1)"),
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
            "DollarBody",
            "CREATE PROCEDURE p() AS $$ BEGIN SELECT 1; END; $$ LANGUAGE plpgsql; SELECT 2",
            "CREATE PROCEDURE p() AS $$ BEGIN SELECT 1; END; $$ LANGUAGE plpgsql;\nSELECT \n     2;"),
        Script(
            "QuotedNames",
            "SELECT \"a;b\", \"x\"\"y;\" FROM \"end\"; SELECT 2",
            "SELECT \n     \"a;b\", \"x\"\"y;\"\nFROM \n     \"end\";\nSELECT \n     2;"),
        Script(
            "Comments",
            "SELECT 1 -- a; b\n; /* c; d */ SELECT 2; # not a comment\nSELECT 3",
            "SELECT \n     -- a; b\n     1;\n/* c; d */\nSELECT \n     2;\n# not a comment\nSELECT 3;"),
        Script(
            "TransactionBegins",
            "BEGIN; SELECT 1; END; BEGIN TRANSACTION; SELECT 2; COMMIT; BEGIN WORK; ABORT; BEGIN ISOLATION LEVEL SERIALIZABLE; END TRANSACTION; BEGIN READ WRITE; COMMIT",
            "BEGIN;\nSELECT \n     1;\nEND;\nBEGIN TRANSACTION;\nSELECT \n     2;\nCOMMIT;\nBEGIN WORK;\nABORT;\nBEGIN ISOLATION LEVEL SERIALIZABLE;\nEND TRANSACTION;\nBEGIN READ WRITE;\nCOMMIT;"),
    ];
}
