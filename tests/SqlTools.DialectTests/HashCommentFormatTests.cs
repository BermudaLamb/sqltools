namespace SqlTools.DialectTests;

/// <summary>Formatting in a dialect where # also starts a comment (#240).</summary>
/// <typeparam name="TDialect">The dialect tested.</typeparam>
public abstract class HashCommentFormatTests<TDialect> : FormatAndCloneTests<TDialect>
    where TDialect : Dialect, new()
{
    [Test]
    public void GetFormattedSql_HashComment_StaysOnItsLine()
    {
        var query = Dialect.Parse("SELECT id FROM t WHERE # note, and more\n a = 1");

        Assert.That(Lines(query.GetFormattedSql()), Does.Contain("# note, and more").And.Contain("a = 1"));
    }
}
