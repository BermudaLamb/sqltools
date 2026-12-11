using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.SqlBreakdown.Tests.Utilities;

/// <summary>
/// <see cref="GuidUtils"/> (#136): translating, validating, finding and parsing GUIDs.
/// </summary>
[TestFixture]
public class GuidUtilsTests
{
    private const string KnownText = "0f8fad5b-d9cb-469f-a165-70867728950e";
    private const string OtherText = "7c9e6679-7425-40de-944b-e07fc1f90ae7";
    private const string KnownTranslated = "g0f8fad5bd9cb469fa16570867728950e";
    private const string KnownColumnName = "G0F8FAD5B_D9CB_469F_A165_70867728950E";

    private static readonly Guid Known = new(KnownText);
    private static readonly Guid Other = new(OtherText);

    #region TranslateGuid / UnTranslateGuid

    [Test]
    public void TranslateGuid_Guid_DropsHyphensAndPrefixesG()
    {
        Assert.That(GuidUtils.TranslateGuid(Known), Is.EqualTo(KnownTranslated));
    }

    [Test]
    public void UnTranslateGuid_TranslatedText_ReturnsTheGuid()
    {
        Assert.That(GuidUtils.UnTranslateGuid(KnownTranslated), Is.EqualTo(Known));
    }

    [Test]
    public void UnTranslateGuid_UpperCasePrefix_ReturnsTheGuid()
    {
        Assert.That(GuidUtils.UnTranslateGuid("G" + KnownTranslated.Substring(1)), Is.EqualTo(Known));
    }

    [Test]
    public void UnTranslateGuid_AlreadyHyphenated_ReturnsTheGuid()
    {
        Assert.That(GuidUtils.UnTranslateGuid(KnownText), Is.EqualTo(Known));
    }

    [Test]
    public void UnTranslateGuid_EmptyText_ReturnsEmptyGuid()
    {
        Assert.That(GuidUtils.UnTranslateGuid(string.Empty), Is.EqualTo(Guid.Empty));
    }

    [Test]
    public void UnTranslateGuid_WrongPrefix_ReturnsEmptyGuid()
    {
        Assert.That(GuidUtils.UnTranslateGuid("x" + KnownTranslated.Substring(1)), Is.EqualTo(Guid.Empty));
    }

    [Test]
    public void UnTranslateGuid_WrongLength_ReturnsEmptyGuid()
    {
        Assert.That(GuidUtils.UnTranslateGuid("g0f8fad5b"), Is.EqualTo(Guid.Empty));
    }

    #endregion

    #region TranslateTextToGuid

    [Test]
    public void TranslateTextToGuid_EmptyText_ReturnsEmptyGuid()
    {
        Assert.That(GuidUtils.TranslateTextToGuid(string.Empty), Is.EqualTo(Guid.Empty));
    }

    [Test]
    public void TranslateTextToGuid_LongHexText_KeepsTheLast32Characters()
    {
        Guid guid = GuidUtils.TranslateTextToGuid("XXXX0123456789ABCDEF0123456789ABCDEF");

        Assert.That(guid, Is.EqualTo(new Guid("01234567-89AB-CDEF-0123-456789ABCDEF")));
    }

    [Test]
    public void TranslateTextToGuid_LowerCaseText_MatchesUpperCaseText()
    {
        Guid lower = GuidUtils.TranslateTextToGuid("xxxx0123456789abcdef0123456789abcdef");
        Guid upper = GuidUtils.TranslateTextToGuid("XXXX0123456789ABCDEF0123456789ABCDEF");

        Assert.That(lower, Is.EqualTo(upper));
    }

    [Test]
    public void TranslateTextToGuid_NonHexCharacter_IsMappedToAHexDigit()
    {
        // 'Z' hashes to -842352698; 842352698 % 16 = 10, so it becomes 'A'.
        Guid guid = GuidUtils.TranslateTextToGuid("XXXXZ123456789ABCDEF0123456789ABCDEF");

        Assert.That(guid, Is.EqualTo(new Guid("A1234567-89AB-CDEF-0123-456789ABCDEF")));
    }

    [Test]
    public void TranslateTextToGuid_ShortText_IsRepeatableAndNotEmpty()
    {
        Guid first = GuidUtils.TranslateTextToGuid("Customer Name");
        Guid second = GuidUtils.TranslateTextToGuid("Customer Name");

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.EqualTo(second));
            Assert.That(first, Is.Not.EqualTo(Guid.Empty));
        });
    }

    #endregion

    #region SQL column safe names

    [Test]
    public void GetSqlColumnSafeGuid_Guid_UpperCasesAndUsesUnderscores()
    {
        Assert.That(GuidUtils.GetSqlColumnSafeGuid(Known), Is.EqualTo(KnownColumnName));
    }

    [Test]
    public void GetSqlColumnSafeGuid_SameGuidTwice_ReturnsTheSameName()
    {
        string first = GuidUtils.GetSqlColumnSafeGuid(Other);
        string second = GuidUtils.GetSqlColumnSafeGuid(Other);

        Assert.That(second, Is.EqualTo(first));
    }

    [Test]
    public void GetGuidFromSqlColumnSafeGuid_ColumnName_ReturnsTheGuid()
    {
        Assert.That(GuidUtils.GetGuidFromSqlColumnSafeGuid(KnownColumnName), Is.EqualTo(Known));
    }

    #endregion

    #region IsGuid

    [Test]
    public void IsGuid_GuidText_ReturnsTrue()
    {
        Assert.That(GuidUtils.IsGuid(KnownText), Is.True);
    }

    [Test]
    public void IsGuid_NonGuidText_ReturnsFalse()
    {
        Assert.That(GuidUtils.IsGuid("not a guid"), Is.False);
    }

    [Test]
    public void IsGuid_BoxedGuid_ReturnsTrue()
    {
        object value = Known;

        Assert.That(GuidUtils.IsGuid(value), Is.True);
    }

    [Test]
    public void IsGuid_BoxedGuidText_ReturnsTrue()
    {
        object value = KnownText;

        Assert.That(GuidUtils.IsGuid(value), Is.True);
    }

    [Test]
    public void IsGuid_BoxedInteger_ReturnsFalse()
    {
        object value = 42;

        Assert.That(GuidUtils.IsGuid(value), Is.False);
    }

    #endregion

    #region FindFirstGuid / GetGuids

    [Test]
    public void FindFirstGuid_TextWithGuids_ReturnsTheFirst()
    {
        Guid found = GuidUtils.FindFirstGuid($"id: {KnownText.ToUpperInvariant()} then {OtherText}");

        Assert.That(found, Is.EqualTo(Known));
    }

    [Test]
    public void FindFirstGuid_TextWithoutGuid_ReturnsEmptyGuid()
    {
        Assert.That(GuidUtils.FindFirstGuid("nothing here"), Is.EqualTo(Guid.Empty));
    }

    [Test]
    public void GetGuids_TextWithGuids_ReturnsEachAsWritten()
    {
        List<string> guids = GuidUtils.GetGuids($"a {{{KnownText}}} b {OtherText}");

        Assert.That(guids, Is.EqualTo(new[] { "{" + KnownText + "}", OtherText }));
    }

    [Test]
    public void GetGuids_TextWithoutGuid_ReturnsEmptyList()
    {
        Assert.That(GuidUtils.GetGuids("nothing here"), Is.Empty);
    }

    #endregion

    #region GetGuid

    [Test]
    public void GetGuid_GuidText_ReturnsTheGuid()
    {
        Assert.That(GuidUtils.GetGuid(KnownText), Is.EqualTo(Known));
    }

    [Test]
    public void GetGuid_InvalidText_ReturnsEmptyGuid()
    {
        Assert.That(GuidUtils.GetGuid("not a guid"), Is.EqualTo(Guid.Empty));
    }

    [Test]
    public void GetGuid_InvalidTextWithDefault_ReturnsTheDefault()
    {
        Assert.That(GuidUtils.GetGuid("not a guid", Other), Is.EqualTo(Other));
    }

    [Test]
    public void GetGuid_WhitespaceWithDefault_ReturnsTheDefault()
    {
        Assert.That(GuidUtils.GetGuid("   ", Other), Is.EqualTo(Other));
    }

    [Test]
    public void GetGuid_BoxedGuid_ReturnsTheGuid()
    {
        object value = Known;

        Assert.That(GuidUtils.GetGuid(value), Is.EqualTo(Known));
    }

    [Test]
    public void GetGuid_NullObject_ReturnsEmptyGuid()
    {
        object? value = null;

        Assert.That(GuidUtils.GetGuid(value!), Is.EqualTo(Guid.Empty));
    }

    #endregion
}
