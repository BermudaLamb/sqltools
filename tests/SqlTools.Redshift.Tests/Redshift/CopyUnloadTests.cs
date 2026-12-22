using SqlTools.Breakdowns.Redshift;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.Redshift.Tests.Redshift;

/// <summary>
/// #182: Redshift's COPY and UNLOAD, broken down into their table or query, S3 location, authorization and options.
/// </summary>
[TestFixture]
public class CopyUnloadTests
{
    private static string Written(SqlBreakdownBase breakdown) => breakdown.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n");

    private static IEnumerable<string?> Texts(IEnumerable<SqlClause> clauses) => clauses.Select(clause => clause.Clause);

    [Test]
    public void Copy_Parts_AreEachInTheirPlace()
    {
        var copy = CopyBreakdown.Parse(
            "COPY sales.orders (id, amount) FROM 's3://bucket/orders/2026/' IAM_ROLE 'arn:aws:iam::123456789012:role/Loader' FORMAT AS CSV DELIMITER ',' IGNOREHEADER 1 REGION 'us-east-1' GZIP;");

        Assert.Multiple(() =>
        {
            Assert.That(copy.TableName.Clause, Is.EqualTo("sales.orders"));
            Assert.That(copy.ColumnList.Clause, Is.EqualTo("id, amount"));
            Assert.That(copy.Source.Clause, Is.EqualTo("'s3://bucket/orders/2026/'"));
            Assert.That(copy.SourceLocation, Is.EqualTo("s3://bucket/orders/2026/"));
            Assert.That(copy.Authorization.Clause, Is.EqualTo("IAM_ROLE 'arn:aws:iam::123456789012:role/Loader'"));
            Assert.That(Texts(copy.Options), Is.EqualTo(new[] { "FORMAT AS CSV", "DELIMITER ','", "IGNOREHEADER 1", "REGION 'us-east-1'", "GZIP" }));
            Assert.That(Written(copy), Is.EqualTo(
                "COPY sales.orders (id, amount)\nFROM 's3://bucket/orders/2026/'\nIAM_ROLE 'arn:aws:iam::123456789012:role/Loader'\n"
                + "FORMAT AS CSV\nDELIMITER ','\nIGNOREHEADER 1\nREGION 'us-east-1'\nGZIP\n"));
        });
    }

    [Test]
    public void Copy_KeysAndCommasBetweenOptions_AreRead()
    {
        var copy = CopyBreakdown.Parse(
            "COPY t FROM 's3://b/manifest' ACCESS_KEY_ID 'AKIA' SECRET_ACCESS_KEY 'secret' SESSION_TOKEN 'tok', MANIFEST, JSON 'auto ignorecase', TIMEFORMAT AS 'epochsecs', NULL AS '\\N'");

        Assert.Multiple(() =>
        {
            Assert.That(copy.ColumnList.Clause, Is.Empty);
            Assert.That(copy.Authorization.Clause, Is.EqualTo("ACCESS_KEY_ID 'AKIA' SECRET_ACCESS_KEY 'secret' SESSION_TOKEN 'tok'"));
            Assert.That(Texts(copy.Options), Is.EqualTo(new[] { "MANIFEST", "JSON 'auto ignorecase'", "TIMEFORMAT AS 'epochsecs'", "NULL AS '\\N'" }));
        });
    }

    [TestCase("COPY t FROM 's3://b/p' WITH CREDENTIALS 'aws_iam_role=arn:aws:iam::1:role/r' FORMAT PARQUET", "WITH CREDENTIALS 'aws_iam_role=arn:aws:iam::1:role/r'", "FORMAT PARQUET")]
    [TestCase("COPY t FROM 's3://b/p' IAM_ROLE default FORMAT AS JSON 's3://b/paths.json'", "IAM_ROLE default", "FORMAT AS JSON 's3://b/paths.json'")]
    [TestCase("COPY t FROM 's3://b/p' CSV QUOTE AS '\"' IAM_ROLE default", "IAM_ROLE default", "CSV")]
    public void Copy_Authorization_IsReadWhereverItIs(string sql, string authorization, string firstOption)
    {
        var copy = CopyBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(copy.Authorization.Clause, Is.EqualTo(authorization));
            Assert.That(copy.Options[0].Clause, Is.EqualTo(firstOption));
        });
    }

    [Test]
    public void Copy_Comments_GoWithTheirParts()
    {
        var copy = CopyBreakdown.Parse("-- daily load\nCOPY t\nFROM 's3://b/p'\n-- the loader's role\nIAM_ROLE default\n/* skip the header */ IGNOREHEADER 1");

        Assert.Multiple(() =>
        {
            Assert.That(copy.TableName.Comment, Is.EqualTo("-- daily load"));
            Assert.That(copy.Authorization.Comment, Is.EqualTo("-- the loader's role"));
            Assert.That(copy.Options[0].Comment, Is.EqualTo("/* skip the header */"));
            Assert.That(CopyBreakdown.Parse(copy.GetSql()).GetSql(), Is.EqualTo(copy.GetSql()));
        });
    }

    [TestCase("COPY t 's3://b/p' IAM_ROLE default")]
    [TestCase("COPY t FROM s3_path IAM_ROLE default")]
    [TestCase("COPY t FROM 's3://b/p' something IAM_ROLE default")]
    [TestCase("COPY t (a FROM 's3://b/p'")]
    public void Copy_NotOneThatCanBeRead_IsRefused(string sql)
    {
        Assert.Multiple(() =>
        {
            Assert.That(CopyBreakdown.TryParse(sql, out _), Is.False);
            Assert.That(StatementBreakdown.Parse(sql), Is.InstanceOf<RawSqlBreakdown>());
        });
    }

    [Test]
    public void Copy_Built_IsWritten()
    {
        var copy = new CopyBreakdown("events", "'s3://b/events/'", "IAM_ROLE default");
        copy.AddOption("FORMAT AS PARQUET -- columnar");

        Assert.Multiple(() =>
        {
            Assert.That(copy.Options[0].Comment, Is.EqualTo("-- columnar"));
            Assert.That(Written(copy), Is.EqualTo("COPY events\nFROM 's3://b/events/'\nIAM_ROLE default\n-- columnar\nFORMAT AS PARQUET\n"));
        });
    }

    [Test]
    public void Unload_Parts_AreEachInTheirPlace()
    {
        var unload = UnloadBreakdown.Parse(
            "UNLOAD ('SELECT id, name FROM users WHERE name <> ''bob''') TO 's3://bucket/users_' IAM_ROLE 'arn:aws:iam::1:role/u' FORMAT AS PARQUET PARTITION BY (region) INCLUDE MAXFILESIZE 100 MB ALLOWOVERWRITE");

        Assert.Multiple(() =>
        {
            Assert.That(unload.Query.Clause, Is.EqualTo("SELECT id, name FROM users WHERE name <> 'bob'"));
            Assert.That(unload.GetQueryBreakdown().WhereClause.Clause, Is.EqualTo("name <> 'bob'"));
            Assert.That(unload.Destination.Clause, Is.EqualTo("'s3://bucket/users_'"));
            Assert.That(unload.DestinationLocation, Is.EqualTo("s3://bucket/users_"));
            Assert.That(unload.Authorization.Clause, Is.EqualTo("IAM_ROLE 'arn:aws:iam::1:role/u'"));
            Assert.That(Texts(unload.Options), Is.EqualTo(new[] { "FORMAT AS PARQUET", "PARTITION BY (region) INCLUDE", "MAXFILESIZE 100 MB", "ALLOWOVERWRITE" }));
            Assert.That(Written(unload), Is.EqualTo(
                "UNLOAD ('SELECT id, name FROM users WHERE name <> ''bob''')\nTO 's3://bucket/users_'\nIAM_ROLE 'arn:aws:iam::1:role/u'\n"
                + "FORMAT AS PARQUET\nPARTITION BY (region) INCLUDE\nMAXFILESIZE 100 MB\nALLOWOVERWRITE\n"));
        });
    }

    [Test]
    public void Unload_CsvOptions_AreRead()
    {
        var unload = UnloadBreakdown.Parse("-- export\nUNLOAD ('SELECT * FROM t') TO 's3://b/t_' IAM_ROLE default CSV DELIMITER AS '|' HEADER NULL AS 'none' PARALLEL OFF GZIP");

        Assert.Multiple(() =>
        {
            Assert.That(unload.Query.Comment, Is.EqualTo("-- export"));
            Assert.That(Texts(unload.Options), Is.EqualTo(new[] { "CSV", "DELIMITER AS '|'", "HEADER", "NULL AS 'none'", "PARALLEL OFF", "GZIP" }));
        });
    }

    [Test]
    public void Unload_Built_QuotesItsQuery()
    {
        var unload = new UnloadBreakdown("SELECT 'it''s' AS x", "'s3://b/x_'", "IAM_ROLE default");

        Assert.That(Written(unload), Is.EqualTo("UNLOAD ('SELECT ''it''''s'' AS x')\nTO 's3://b/x_'\nIAM_ROLE default\n"));
    }

    [TestCase("UNLOAD (SELECT 1) TO 's3://b/x_' IAM_ROLE default")]
    [TestCase("UNLOAD ('SELECT 1') 's3://b/x_' IAM_ROLE default")]
    public void Unload_NotOneThatCanBeRead_IsRefused(string sql)
    {
        Assert.That(UnloadBreakdown.TryParse(sql, out _), Is.False);
    }

    [Test]
    public void Clone_CopyAndUnload_AreDeepCopies()
    {
        var copy = CopyBreakdown.Parse("COPY t FROM 's3://b/p' IAM_ROLE default CSV");
        var unload = UnloadBreakdown.Parse("UNLOAD ('SELECT 1') TO 's3://b/x_' IAM_ROLE default CSV");

        var copyClone = (CopyBreakdown)copy.Clone();
        var unloadClone = (UnloadBreakdown)unload.Clone();
        copyClone.Options[0].Clause = "JSON 'auto'";
        unloadClone.Query.Clause = "SELECT 2";

        Assert.Multiple(() =>
        {
            Assert.That(copy.Options[0].Clause, Is.EqualTo("CSV"));
            Assert.That(unload.Query.Clause, Is.EqualTo("SELECT 1"));
        });
    }
}
