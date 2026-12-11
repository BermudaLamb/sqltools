using System.Collections;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.SqlBreakdown.Tests.Utilities;

/// <summary>
/// <see cref="ArrayUtils"/> (#136): CSV parsing and writing, GUID list conversions and the small helpers.
/// </summary>
[TestFixture]
public class ArrayUtilsTests
{
    private const string FirstText = "0f8fad5b-d9cb-469f-a165-70867728950e";
    private const string SecondText = "7c9e6679-7425-40de-944b-e07fc1f90ae7";
    private const string ThirdText = "c56a4180-65aa-42ec-a945-5fd21dec0538";

    private static readonly Guid First = new(FirstText);
    private static readonly Guid Second = new(SecondText);
    private static readonly Guid Third = new(ThirdText);

    #region NewArray

    [Test]
    public void NewArray_Values_ReturnsThemInOrder()
    {
        int[] array = ArrayUtils.NewArray(1, 2, 3);

        Assert.That(array, Is.EqualTo(new[] { 1, 2, 3 }));
    }

    #endregion

    #region CSV parsing

    [Test]
    public void GetGuidArrayFromCsv_ValidAndInvalidItems_InvalidBecomesEmptyGuid()
    {
        Guid[] guids = ArrayUtils.GetGuidArrayFromCsv($"{FirstText},not-a-guid");

        Assert.That(guids, Is.EqualTo(new[] { First, Guid.Empty }));
    }

    [Test]
    public void GetArrayListFromCsv_CommaSeparatedText_SplitsAndTrimsLeadingSpaces()
    {
        ArrayList list = ArrayUtils.GetArrayListFromCsv("a, b,c");

        Assert.That(list, Is.EqualTo(new[] { "a", "b", "c" }));
    }

    [Test]
    public void GetArrayListFromCsv_TrailingComma_DropsTheEmptyItem()
    {
        ArrayList list = ArrayUtils.GetArrayListFromCsv("a,");

        Assert.That(list, Is.EqualTo(new[] { "a" }));
    }

    [Test]
    public void GetArrayListFromCsv_EmptyText_ReturnsEmptyList()
    {
        ArrayList list = ArrayUtils.GetArrayListFromCsv(string.Empty);

        Assert.That(list, Is.Empty);
    }

    [Test]
    public void GetGuidListFromCsv_EmptyText_ReturnsEmptyList()
    {
        List<Guid> list = ArrayUtils.GetGuidListFromCsv(string.Empty);

        Assert.That(list, Is.Empty);
    }

    [Test]
    public void GetGuidListFromCsv_PaddedAndInvalidItems_KeepsOnlyTheGuids()
    {
        List<Guid> list = ArrayUtils.GetGuidListFromCsv($" {FirstText} ,bad, {SecondText}");

        Assert.That(list, Is.EqualTo(new[] { First, Second }));
    }

    [Test]
    public void GetGenericListFromCsv_PaddedItems_TrimsEachItem()
    {
        List<string> list = ArrayUtils.GetGenericListFromCsv("a, b ,c");

        Assert.That(list, Is.EqualTo(new[] { "a", "b", "c" }));
    }

    [Test]
    public void GetGenericListFromCsv_EmptyText_ReturnsEmptyList()
    {
        List<string> list = ArrayUtils.GetGenericListFromCsv(string.Empty);

        Assert.That(list, Is.Empty);
    }

    [Test]
    public void GetIntegerListFromCsv_MixedItems_KeepsOnlyTheIntegers()
    {
        List<int> list = ArrayUtils.GetIntegerListFromCsv("1,x,3");

        Assert.That(list, Is.EqualTo(new[] { 1, 3 }));
    }

    #endregion

    #region CSV writing

    [Test]
    public void GetCsvFromArrayList_Items_JoinsWithCommas()
    {
        var list = new ArrayList { "a", "b", "c" };

        Assert.That(ArrayUtils.GetCsvFromArrayList(list), Is.EqualTo("a,b,c"));
    }

    [Test]
    public void GetCsvFromArrayList_NullItem_WritesNothingForIt()
    {
        var list = new ArrayList { "a", null, "c" };

        Assert.That(ArrayUtils.GetCsvFromArrayList(list), Is.EqualTo("a,,c"));
    }

    [Test]
    public void GetCsvFromArrayList_EmptyList_ReturnsEmptyString()
    {
        Assert.That(ArrayUtils.GetCsvFromArrayList(new ArrayList()), Is.Empty);
    }

    [Test]
    public void GetCsvFromGenericList_Items_JoinsWithCommas()
    {
        var list = new List<string> { "a", "b" };

        Assert.That(ArrayUtils.GetCsvFromGenericList(list), Is.EqualTo("a,b"));
    }

    [Test]
    public void GetCsvFromGenericList_EachQuoteType_QuotesEachItem()
    {
        var list = new List<string> { "a", "b" };

        Assert.Multiple(() =>
        {
            Assert.That(ArrayUtils.GetCsvFromGenericList(list, ArrayUtils.QuoteType.None), Is.EqualTo("a,b"));
            Assert.That(ArrayUtils.GetCsvFromGenericList(list, ArrayUtils.QuoteType.Single), Is.EqualTo("'a','b'"));
            Assert.That(ArrayUtils.GetCsvFromGenericList(list, ArrayUtils.QuoteType.Double), Is.EqualTo("\"a\",\"b\""));
        });
    }

    [Test]
    public void GetCsvFromGenericList_EmptyListWithQuotes_ReturnsEmptyString()
    {
        Assert.That(ArrayUtils.GetCsvFromGenericList(new List<string>(), ArrayUtils.QuoteType.Single), Is.Empty);
    }

    [Test]
    public void GetCsvFromGenericListOfGuids_EachQuoteType_QuotesEachGuid()
    {
        var list = new List<Guid> { First, Second };

        Assert.Multiple(() =>
        {
            Assert.That(ArrayUtils.GetCsvFromGenericListOfGuids(list), Is.EqualTo($"{FirstText},{SecondText}"));
            Assert.That(ArrayUtils.GetCsvFromGenericListOfGuids(list, ArrayUtils.QuoteType.Single), Is.EqualTo($"'{FirstText}','{SecondText}'"));
            Assert.That(ArrayUtils.GetCsvFromGenericListOfGuids(list, ArrayUtils.QuoteType.Double), Is.EqualTo($"\"{FirstText}\",\"{SecondText}\""));
        });
    }

    [Test]
    public void GetCsvFromGenericListOfGuids_NullList_ReturnsEmptyString()
    {
        Assert.That(ArrayUtils.GetCsvFromGenericListOfGuids(null!), Is.Empty);
    }

    #endregion

    #region Encode

    [Test]
    public void Encode_ItemWithComma_ReplacesTheCommaInsideTheItem()
    {
        var list = new List<string> { "a,b", "c" };

        Assert.That(ArrayUtils.Encode(list), Is.EqualTo($"a{(char)8}b,c"));
    }

    [Test]
    public void Encode_SingleItem_ReturnsItWithoutDelimiter()
    {
        var list = new List<string> { "a" };

        Assert.That(ArrayUtils.Encode(list), Is.EqualTo("a"));
    }

    [Test]
    public void Encode_EmptyList_ReturnsEmptyString()
    {
        Assert.That(ArrayUtils.Encode(new List<string>()), Is.Empty);
    }

    #endregion

    #region GUID conversions

    [Test]
    public void ConvertToGuidArray_GuidStrings_ReturnsTheGuids()
    {
        Guid[] guids = ArrayUtils.ConvertToGuidArray(new[] { FirstText, SecondText });

        Assert.That(guids, Is.EqualTo(new[] { First, Second }));
    }

    [Test]
    public void ConvertToGuidList_GuidStrings_ReturnsTheGuids()
    {
        List<Guid> guids = ArrayUtils.ConvertToGuidList(new List<string> { FirstText, SecondText });

        Assert.That(guids, Is.EqualTo(new[] { First, Second }));
    }

    [Test]
    public void ConvertGuidStringToList_CommaSeparatedGuids_ReturnsTheGuids()
    {
        List<Guid> guids = ArrayUtils.ConvertGuidStringToList($"{FirstText},{SecondText}");

        Assert.That(guids, Is.EqualTo(new[] { First, Second }));
    }

    [Test]
    public void ConvertGuidStringToList_EmptyText_ReturnsEmptyList()
    {
        Assert.That(ArrayUtils.ConvertGuidStringToList(string.Empty), Is.Empty);
    }

    [Test]
    public void ConvertGuidStringToList_InvalidItem_ThrowsFormatException()
    {
        Assert.That(() => ArrayUtils.ConvertGuidStringToList("not-a-guid"), Throws.TypeOf<FormatException>());
    }

    [Test]
    public void ConvertGuidListToString_Guids_JoinsWithCommas()
    {
        var guids = new List<Guid> { First, Second };

        Assert.That(ArrayUtils.ConvertGuidListToString(guids), Is.EqualTo($"{FirstText},{SecondText}"));
    }

    [Test]
    public void ConvertGuidListToString_SurroundCharacter_WrapsEachGuid()
    {
        var guids = new List<Guid> { First, Second };

        Assert.That(ArrayUtils.ConvertGuidListToString(guids, "'"), Is.EqualTo($"'{FirstText}','{SecondText}'"));
    }

    [Test]
    public void ConvertGuidListToString_NullList_ReturnsEmptyString()
    {
        Assert.That(ArrayUtils.ConvertGuidListToString(null!), Is.Empty);
    }

    [Test]
    public void ConvertGuidListToStringList_Guids_ReturnsTheirStrings()
    {
        var guids = new List<Guid> { First, Second };

        Assert.That(ArrayUtils.ConvertGuidListToStringList(guids), Is.EqualTo(new[] { FirstText, SecondText }));
    }

    [Test]
    public void GetGuidListsIntersection_OverlappingLists_ReturnsSecondListItemsFoundInFirst()
    {
        var firstList = new List<Guid> { First, Second, First };
        var secondList = new List<Guid> { Second, Third, Second };

        List<Guid> intersection = ArrayUtils.GetGuidListsIntersection(firstList, secondList);

        Assert.That(intersection, Is.EqualTo(new[] { Second, Second }));
    }

    [Test]
    public void GetGuidListsIntersection_EitherListNull_ReturnsEmptyList()
    {
        var list = new List<Guid> { First };

        Assert.Multiple(() =>
        {
            Assert.That(ArrayUtils.GetGuidListsIntersection(null!, list), Is.Empty);
            Assert.That(ArrayUtils.GetGuidListsIntersection(list, null!), Is.Empty);
        });
    }

    #endregion

    #region Coalesce

    [Test]
    public void Coalesce_LeadingNull_ReturnsFirstNonNullValue()
    {
        Assert.That(ArrayUtils.Coalesce(null!, "a", "b"), Is.EqualTo("a"));
    }

    [Test]
    public void Coalesce_AllNull_ReturnsNull()
    {
        Assert.That(ArrayUtils.Coalesce(null!, null!), Is.Null);
    }

    #endregion
}
