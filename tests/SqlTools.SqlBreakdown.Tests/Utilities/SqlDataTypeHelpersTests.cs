using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.SqlBreakdown.Tests.Utilities;

/// <summary>
/// The data type checks in SqlDataTypeHelpers.cs (#136): <see cref="SqlUtils.IsCharacterType"/>,
/// <see cref="SqlUtils.IsDateTimeType"/>, <see cref="SqlUtils.IsNumericType"/>,
/// <see cref="SqlUtils.IsStringComparableType"/> and <see cref="SqlUtils.GetColumnTypeFullName"/>.
/// </summary>
[TestFixture]
public class SqlDataTypeHelpersTests
{
    #region IsCharacterType

    [TestCase(SqlDataType.Char)]
    [TestCase(SqlDataType.NChar)]
    [TestCase(SqlDataType.Text)]
    [TestCase(SqlDataType.NText)]
    [TestCase(SqlDataType.VarChar)]
    [TestCase(SqlDataType.NVarChar)]
    public void IsCharacterType_CharacterType_ReturnsTrue(SqlDataType dataType)
    {
        Assert.That(SqlUtils.IsCharacterType(dataType), Is.True);
    }

    [TestCase(SqlDataType.Int)]
    [TestCase(SqlDataType.XML)]
    [TestCase(SqlDataType.UniqueIdentifier)]
    public void IsCharacterType_OtherType_ReturnsFalse(SqlDataType dataType)
    {
        Assert.That(SqlUtils.IsCharacterType(dataType), Is.False);
    }

    #endregion

    #region IsDateTimeType

    [TestCase(SqlDataType.DateTime)]
    [TestCase(SqlDataType.SmallDateTime)]
    [TestCase(SqlDataType.Date)]
    public void IsDateTimeType_DateType_ReturnsTrue(SqlDataType dataType)
    {
        Assert.That(SqlUtils.IsDateTimeType(dataType), Is.True);
    }

    [TestCase(SqlDataType.Timestamp)]
    [TestCase(SqlDataType.VarChar)]
    public void IsDateTimeType_OtherType_ReturnsFalse(SqlDataType dataType)
    {
        Assert.That(SqlUtils.IsDateTimeType(dataType), Is.False);
    }

    #endregion

    #region IsNumericType

    [TestCase(SqlDataType.TinyInt)]
    [TestCase(SqlDataType.SmallInt)]
    [TestCase(SqlDataType.Int)]
    [TestCase(SqlDataType.BigInt)]
    [TestCase(SqlDataType.Decimal)]
    [TestCase(SqlDataType.Money)]
    [TestCase(SqlDataType.SmallMoney)]
    [TestCase(SqlDataType.Float)]
    [TestCase(SqlDataType.Real)]
    [TestCase(SqlDataType.Numeric)]
    public void IsNumericType_NumericType_ReturnsTrue(SqlDataType dataType)
    {
        Assert.That(SqlUtils.IsNumericType(dataType), Is.True);
    }

    [TestCase(SqlDataType.Bit)]
    [TestCase(SqlDataType.NVarChar)]
    public void IsNumericType_OtherType_ReturnsFalse(SqlDataType dataType)
    {
        Assert.That(SqlUtils.IsNumericType(dataType), Is.False);
    }

    #endregion

    #region IsStringComparableType

    [TestCase(typeof(float))]
    [TestCase(typeof(double))]
    [TestCase(typeof(decimal))]
    public void IsStringComparableType_FloatingType_ReturnsFalse(Type type)
    {
        Assert.That(SqlUtils.IsStringComparableType(type), Is.False);
    }

    [TestCase(typeof(int))]
    [TestCase(typeof(string))]
    [TestCase(typeof(Guid))]
    public void IsStringComparableType_OtherType_ReturnsTrue(Type type)
    {
        Assert.That(SqlUtils.IsStringComparableType(type), Is.True);
    }

    #endregion

    #region GetColumnTypeFullName

    [TestCase(SqlDataType.BigInt, "bigint")]
    [TestCase(SqlDataType.Binary, "binary")]
    [TestCase(SqlDataType.Bit, "bit")]
    [TestCase(SqlDataType.Date, "date")]
    [TestCase(SqlDataType.DateTime, "datetime")]
    [TestCase(SqlDataType.Float, "float")]
    [TestCase(SqlDataType.Image, "image")]
    [TestCase(SqlDataType.Int, "int")]
    [TestCase(SqlDataType.Money, "money")]
    [TestCase(SqlDataType.NText, "ntext")]
    [TestCase(SqlDataType.Numeric, "numeric")]
    [TestCase(SqlDataType.Real, "real")]
    [TestCase(SqlDataType.SmallDateTime, "smalldatetime")]
    [TestCase(SqlDataType.SmallInt, "smallint")]
    [TestCase(SqlDataType.SmallMoney, "smallmoney")]
    [TestCase(SqlDataType.Text, "text")]
    [TestCase(SqlDataType.Timestamp, "timestamp")]
    [TestCase(SqlDataType.TinyInt, "tinyint")]
    [TestCase(SqlDataType.UniqueIdentifier, "uniqueidentifier")]
    [TestCase(SqlDataType.VarBinary, "varbinary")]
    [TestCase(SqlDataType.XML, "xml")]
    public void GetColumnTypeFullName_FixedType_ReturnsItsName(SqlDataType dataType, string expected)
    {
        Assert.That(SqlUtils.GetColumnTypeFullName(dataType, 0, 0, 0), Is.EqualTo(expected));
    }

    [Test]
    public void GetColumnTypeFullName_Decimal_IncludesPrecisionAndScale()
    {
        Assert.That(SqlUtils.GetColumnTypeFullName(SqlDataType.Decimal, 18, 2, 0), Is.EqualTo("decimal(18,2)"));
    }

    [TestCase(SqlDataType.Char, 10, "char(10)")]
    [TestCase(SqlDataType.VarChar, 50, "varchar(50)")]
    [TestCase(SqlDataType.Char, -1, "char(max)")]
    [TestCase(SqlDataType.VarChar, -1, "varchar(max)")]
    public void GetColumnTypeFullName_SingleByteText_UsesTheMaxLength(SqlDataType dataType, int maxLength, string expected)
    {
        Assert.That(SqlUtils.GetColumnTypeFullName(dataType, 0, 0, maxLength), Is.EqualTo(expected));
    }

    [TestCase(SqlDataType.NChar, 20, "nchar(10)")]
    [TestCase(SqlDataType.NVarChar, 100, "nvarchar(50)")]
    [TestCase(SqlDataType.NChar, -1, "nchar(max)")]
    [TestCase(SqlDataType.NVarChar, -1, "nvarchar(max)")]
    public void GetColumnTypeFullName_UnicodeText_HalvesTheByteLength(SqlDataType dataType, int maxLength, string expected)
    {
        Assert.That(SqlUtils.GetColumnTypeFullName(dataType, 0, 0, maxLength), Is.EqualTo(expected));
    }

    [Test]
    public void GetColumnTypeFullName_UnknownType_ThrowsNotImplementedException()
    {
        Assert.That(() => SqlUtils.GetColumnTypeFullName(SqlDataType.Unknown, 0, 0, 0), Throws.TypeOf<NotImplementedException>());
    }

    #endregion
}
