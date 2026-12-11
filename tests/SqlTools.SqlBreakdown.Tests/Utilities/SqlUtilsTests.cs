using System.Data;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.SqlBreakdown.Tests.Utilities;

/// <summary>
/// The pure (no database) members of SqlUtils.cs (#136): name handling, data type mapping and default values.
/// </summary>
[TestFixture]
public class SqlUtilsTests
{
    private const string KnownText = "0f8fad5b-d9cb-469f-a165-70867728950e";

    #region SQL string manipulation

    [Test]
    public void StripColumnTableAlias_AliasedColumns_DropsTheAliases()
    {
        Assert.That(SqlUtils.StripColumnTableAlias("a.Id, b.Name AS N"), Is.EqualTo("Id,Name AS N"));
    }

    [Test]
    public void EscapeInvalidCharacter_SingleQuote_DoublesIt()
    {
        Assert.That(SqlUtils.EscapeInvalidCharacter("O'Brien"), Is.EqualTo("O''Brien"));
    }

    [Test]
    public void EscapeInvalidCharacter_EmptyText_ReturnsEmptyString()
    {
        Assert.That(SqlUtils.EscapeInvalidCharacter(string.Empty), Is.Empty);
    }

    [TestCase("Name", "[Name]")]
    [TestCase("[Name]", "[Name]")]
    [TestCase("[Name", "[Name]")]
    [TestCase("Name]", "[Name]")]
    public void AddBrackets_Name_WrapsItOnce(string name, string expected)
    {
        Assert.That(SqlUtils.AddBrackets(name), Is.EqualTo(expected));
    }

    [Test]
    public void RemoveBrackets_BracketedName_ReturnsTheBareName()
    {
        Assert.That(SqlUtils.RemoveBrackets("[Name]"), Is.EqualTo("Name"));
    }

    [Test]
    public void GetSqlFriendlyName_InvalidCharacters_RemovesThem()
    {
        Assert.That(SqlUtils.GetSqlFriendlyName("a.b-c d(e)"), Is.EqualTo("abcde"));
    }

    [Test]
    public void GetSqlFriendlyName_Replacement_ReplacesEachInvalidCharacter()
    {
        Assert.That(SqlUtils.GetSqlFriendlyName("a.b-c d", "_"), Is.EqualTo("a_b_c_d"));
    }

    #endregion

    #region SQL object names

    [Test]
    public void GetSqlObjectExpression_BracketedOrBareParts_BracketsEachPartOnce()
    {
        Assert.That(SqlUtils.GetSqlObjectExpression("[dbo]", "Orders"), Is.EqualTo("[dbo].[Orders]"));
    }

    [TestCase("[sales].[Orders]", "Orders")]
    [TestCase("sales.Orders", "Orders")]
    [TestCase("Orders", "Orders")]
    public void GetSqlObjectName_Expression_ReturnsTheObjectName(string expression, string expected)
    {
        Assert.That(SqlUtils.GetSqlObjectName(expression), Is.EqualTo(expected));
    }

    [TestCase("[sales].[Orders]", "sales")]
    [TestCase("sales.Orders", "sales")]
    [TestCase("Orders", "dbo")]
    public void GetSqlSchemaName_Expression_ReturnsTheSchemaName(string expression, string expected)
    {
        Assert.That(SqlUtils.GetSqlSchemaName(expression), Is.EqualTo(expected));
    }

    [Test]
    public void GetSqlObjectName_ThreePartName_ThrowsNotSupportedException()
    {
        Assert.That(() => SqlUtils.GetSqlObjectName("db.sales.Orders"), Throws.TypeOf<NotSupportedException>());
    }

    [Test]
    public void GetSqlSchemaName_ThreePartName_ThrowsNotSupportedException()
    {
        Assert.That(() => SqlUtils.GetSqlSchemaName("db.sales.Orders"), Throws.TypeOf<NotSupportedException>());
    }

    [TestCase("dbo", true)]
    [TestCase("DBO", true)]
    [TestCase("sales", false)]
    public void IsDefaultSchema_SchemaName_IsTrueOnlyForDbo(string schemaName, bool expected)
    {
        Assert.That(SqlUtils.IsDefaultSchema(schemaName), Is.EqualTo(expected));
    }

    #endregion

    #region Data type conversions

    [TestCase(SqlDataType.BigInt, 19)]
    [TestCase(SqlDataType.Bit, 1)]
    [TestCase(SqlDataType.Int, 10)]
    [TestCase(SqlDataType.SmallInt, 5)]
    [TestCase(SqlDataType.TinyInt, 3)]
    [TestCase(SqlDataType.UniqueIdentifier, 36)]
    [TestCase(SqlDataType.NVarChar, SqlUtils.MAX_NVARCHAR_LENGTH)]
    public void GetStringConversionLength_DataType_ReturnsTheLongestTextLength(SqlDataType dataType, int expected)
    {
        Assert.That(SqlUtils.GetStringConversionLength(dataType), Is.EqualTo(expected));
    }

    [Test]
    public void ConvertGuidToAlias_GuidAndPrefix_UpperCasesWithoutHyphens()
    {
        Assert.That(SqlUtils.ConvertGuidToAlias(new Guid(KnownText), "t_"), Is.EqualTo("t_0F8FAD5BD9CB469FA16570867728950E"));
    }

    [Test]
    public void IsFixedPrecisionAndScale_Decimal_ReturnsFalse()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SqlUtils.IsFixedPrecision(SqlDataType.Decimal), Is.False);
            Assert.That(SqlUtils.IsFixedScale(SqlDataType.Decimal), Is.False);
        });
    }

    [Test]
    public void IsFixedPrecisionAndScale_Int_ReturnsTrue()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SqlUtils.IsFixedPrecision(SqlDataType.Int), Is.True);
            Assert.That(SqlUtils.IsFixedScale(SqlDataType.Int), Is.True);
        });
    }

    [TestCase(SqlDataType.Int, true)]
    [TestCase(SqlDataType.Decimal, true)]
    [TestCase(SqlDataType.UniqueIdentifier, true)]
    [TestCase(SqlDataType.NVarChar, false)]
    [TestCase(SqlDataType.VarBinary, false)]
    public void IsFixedMaxLength_DataType_ReturnsWhetherTheLengthIsFixed(SqlDataType dataType, bool expected)
    {
        Assert.That(SqlUtils.IsFixedMaxLength(dataType), Is.EqualTo(expected));
    }

    [TestCase(SqlDataType.DateTime, 3)]
    [TestCase(SqlDataType.Money, 4)]
    [TestCase(SqlDataType.SmallMoney, 4)]
    [TestCase(SqlDataType.Int, 0)]
    public void GetFixedScale_DataType_ReturnsTheScale(SqlDataType dataType, int expected)
    {
        Assert.That((int)SqlUtils.GetFixedScale(dataType), Is.EqualTo(expected));
    }

    [Test]
    public void GetFixedScale_Decimal_ThrowsNotImplementedException()
    {
        Assert.That(() => SqlUtils.GetFixedScale(SqlDataType.Decimal), Throws.TypeOf<NotImplementedException>());
    }

    [TestCase(SqlDataType.BigInt, 19)]
    [TestCase(SqlDataType.DateTime, 23)]
    [TestCase(SqlDataType.Float, 53)]
    [TestCase(SqlDataType.Int, 10)]
    [TestCase(SqlDataType.TinyInt, 3)]
    [TestCase(SqlDataType.NVarChar, 0)]
    [TestCase(SqlDataType.Unknown, 0)]
    public void GetFixedPrecision_DataType_ReturnsThePrecision(SqlDataType dataType, int expected)
    {
        Assert.That((int)SqlUtils.GetFixedPrecision(dataType), Is.EqualTo(expected));
    }

    [TestCase(SqlDataType.TinyInt, 1)]
    [TestCase(SqlDataType.SmallInt, 2)]
    [TestCase(SqlDataType.Date, 3)]
    [TestCase(SqlDataType.Int, 4)]
    [TestCase(SqlDataType.BigInt, 8)]
    [TestCase(SqlDataType.UniqueIdentifier, 16)]
    [TestCase(SqlDataType.Decimal, 17)]
    public void GetFixedMaxLength_FixedType_ReturnsTheLength(SqlDataType dataType, int expected)
    {
        Assert.That((int)SqlUtils.GetFixedMaxLength(dataType), Is.EqualTo(expected));
    }

    [Test]
    public void GetFixedMaxLength_VariableType_ThrowsNotImplementedException()
    {
        Assert.That(() => SqlUtils.GetFixedMaxLength(SqlDataType.NVarChar), Throws.TypeOf<NotImplementedException>());
    }

    #endregion

    #region Well-known SQL errors

    [TestCase("Violation of UNIQUE KEY constraint 'UQ_Orders'. Cannot insert duplicate key in object 'dbo.Orders'.", SqlUtils.WellKnownSqlError.UniqueKeyViolation)]
    [TestCase("Cannot insert duplicate key row in object 'dbo.Orders' with unique index 'IX_Orders'.", SqlUtils.WellKnownSqlError.UniqueKeyViolation)]
    [TestCase("Update or insert of view or function 'dbo.V' failed because it contains a derived or constant field.", SqlUtils.WellKnownSqlError.UpdateViewMultipleTables)]
    [TestCase("There is already an object named 'Orders' in the database.", SqlUtils.WellKnownSqlError.ObjectAlreadyExists)]
    [TestCase("Cannot truncate table 'dbo.Orders' because it is being referenced by a FOREIGN KEY constraint.", SqlUtils.WellKnownSqlError.TruncateTableForeignKeyReferenceError)]
    [TestCase("Could not truncate object 'dbo.V' because it is not a table.", SqlUtils.WellKnownSqlError.TruncateTableNotATableError)]
    [TestCase("Something else went wrong.", SqlUtils.WellKnownSqlError.Unknown)]
    public void GetWellKnownSqlError_Message_ReturnsTheMatchingError(string message, SqlUtils.WellKnownSqlError expected)
    {
        Assert.That(SqlUtils.GetWellKnownSqlError(new InvalidOperationException(message)), Is.EqualTo(expected));
    }

    #endregion

    #region Data type helpers

    [TestCase(SqlDataType.NVarChar, "Text")]
    [TestCase(SqlDataType.Int, "Whole Number")]
    [TestCase(SqlDataType.Float, "Decimal")]
    [TestCase(SqlDataType.VarBinary, "Binary Field")]
    [TestCase(SqlDataType.Image, "Image")]
    [TestCase(SqlDataType.Date, "Date")]
    [TestCase(SqlDataType.Money, "Dollars")]
    [TestCase(SqlDataType.Timestamp, "Version")]
    [TestCase(SqlDataType.Bit, "Bit")]
    [TestCase(SqlDataType.UniqueIdentifier, "UniqueIdentifier")]
    public void GetClientFriendlyDataTypeName_DataType_ReturnsTheFriendlyName(SqlDataType dataType, string expected)
    {
        Assert.That(SqlUtils.GetClientFriendlyDataTypeName(dataType), Is.EqualTo(expected));
    }

    [Test]
    public void IdentityColumnTypes_Always_ReturnsTheIntegerTypes()
    {
        Assert.That(
            SqlUtils.IdentityColumnTypes(),
            Is.EqualTo(new[] { SqlDataType.BigInt, SqlDataType.TinyInt, SqlDataType.Int, SqlDataType.SmallInt }));
    }

    [TestCase(SortDirection.Ascending, "ASC")]
    [TestCase(SortDirection.Descending, "DESC")]
    public void GetOrderBySqlDirectionString_Direction_ReturnsTheKeyword(SortDirection direction, string expected)
    {
        Assert.That(SqlUtils.GetOrderBySqlDirectionString(direction), Is.EqualTo(expected));
    }

    [Test]
    public void GetOrderBySqlDirectionString_UndefinedDirection_ThrowsNotImplementedException()
    {
        Assert.That(() => SqlUtils.GetOrderBySqlDirectionString((SortDirection)99), Throws.TypeOf<NotImplementedException>());
    }

    [TestCase(SqlDataType.Int, SimpleDataType.Numeric)]
    [TestCase(SqlDataType.Money, SimpleDataType.Numeric)]
    [TestCase(SqlDataType.DateTime, SimpleDataType.Date)]
    [TestCase(SqlDataType.Timestamp, SimpleDataType.Date)]
    [TestCase(SqlDataType.Bit, SimpleDataType.Boolean)]
    [TestCase(SqlDataType.UniqueIdentifier, SimpleDataType.GUID)]
    [TestCase(SqlDataType.NVarChar, SimpleDataType.String)]
    public void GetSimpleDataType_DataType_ReturnsTheSimpleType(SqlDataType dataType, SimpleDataType expected)
    {
        Assert.That(SqlUtils.GetSimpleDataType(dataType), Is.EqualTo(expected));
    }

    [TestCase(SimpleDataType.Boolean, "0", true)]
    [TestCase(SimpleDataType.Boolean, "1", true)]
    [TestCase(SimpleDataType.Boolean, "No", true)]
    [TestCase(SimpleDataType.Boolean, "YES", true)]
    [TestCase(SimpleDataType.Boolean, "true", true)]
    [TestCase(SimpleDataType.Boolean, "maybe", false)]
    [TestCase(SimpleDataType.Date, "2024-01-31", true)]
    [TestCase(SimpleDataType.Date, "not a date", false)]
    [TestCase(SimpleDataType.Numeric, "12", true)]
    [TestCase(SimpleDataType.Numeric, "twelve", false)]
    [TestCase(SimpleDataType.GUID, KnownText, true)]
    [TestCase(SimpleDataType.GUID, "not a guid", false)]
    [TestCase(SimpleDataType.String, "anything", true)]
    public void IsStringValueValidForSimpleDataType_Value_ReturnsWhetherItFits(SimpleDataType simpleDataType, string value, bool expected)
    {
        Assert.That(SqlUtils.IsStringValueValidForSimpleDataType(simpleDataType, value), Is.EqualTo(expected));
    }

    [TestCase(SqlDataType.Bit, typeof(bool))]
    [TestCase(SqlDataType.Date, typeof(DateTime))]
    [TestCase(SqlDataType.Int, typeof(double))]
    [TestCase(SqlDataType.UniqueIdentifier, typeof(Guid))]
    [TestCase(SqlDataType.NVarChar, typeof(string))]
    public void GetValueType_DataType_ReturnsTheClrType(SqlDataType dataType, Type expected)
    {
        Assert.That(SqlUtils.GetValueType(dataType), Is.EqualTo(expected));
    }

    [TestCase(SqlDbType.Int, SqlDataType.Int)]
    [TestCase(SqlDbType.DateTime2, SqlDataType.DateTime)]
    [TestCase(SqlDbType.DateTimeOffset, SqlDataType.DateTime)]
    [TestCase(SqlDbType.Time, SqlDataType.Timestamp)]
    [TestCase(SqlDbType.Xml, SqlDataType.XML)]
    [TestCase(SqlDbType.UniqueIdentifier, SqlDataType.UniqueIdentifier)]
    [TestCase(SqlDbType.Variant, SqlDataType.NVarChar)]
    public void GetSqlDataType_SqlDbType_ReturnsTheMatchingType(SqlDbType sqlDbType, SqlDataType expected)
    {
        Assert.That(SqlUtils.GetSqlDataType(sqlDbType), Is.EqualTo(expected));
    }

    #endregion

    #region Default values

    [TestCase(SqlDataType.Int, "(0)")]
    [TestCase(SqlDataType.Bit, "(0)")]
    [TestCase(SqlDataType.NVarChar, "('')")]
    [TestCase(SqlDataType.XML, "('')")]
    [TestCase(SqlDataType.Date, "(getdate())")]
    [TestCase(SqlDataType.UniqueIdentifier, "('00000000-0000-0000-0000-000000000000')")]
    [TestCase(SqlDataType.Image, "")]
    public void GetSqlDefaultValueDefinition_DataType_ReturnsTheDefinition(SqlDataType dataType, string expected)
    {
        Assert.That(SqlUtils.GetSqlDefaultValueDefinition(dataType), Is.EqualTo(expected));
    }

    [Test]
    public void GetSqlZeroValue_EachKindOfType_ReturnsItsZero()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SqlUtils.GetSqlZeroValue(SqlDataType.Int), Is.EqualTo(0));
            Assert.That(SqlUtils.GetSqlZeroValue(SqlDataType.NVarChar), Is.EqualTo(string.Empty));
            Assert.That(SqlUtils.GetSqlZeroValue(SqlDataType.DateTime), Is.EqualTo(new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Unspecified)));
            Assert.That(SqlUtils.GetSqlZeroValue(SqlDataType.Date), Is.EqualTo(new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Unspecified)));
            Assert.That(SqlUtils.GetSqlZeroValue(SqlDataType.UniqueIdentifier), Is.EqualTo(Guid.Empty));
            Assert.That(SqlUtils.GetSqlZeroValue(SqlDataType.Image), Is.EqualTo(string.Empty));
        });
    }

    [Test]
    public void GetSqlDefaultValue_EmptyDefinition_ReturnsNull()
    {
        Assert.That(SqlUtils.GetSqlDefaultValue(SqlDataType.Int, string.Empty), Is.Null);
    }

    [Test]
    public void GetSqlDefaultValue_NumericDefinitions_ParseThroughTheParentheses()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SqlUtils.GetSqlDefaultValue(SqlDataType.Int, "((5))"), Is.EqualTo(5));
            Assert.That(SqlUtils.GetSqlDefaultValue(SqlDataType.BigInt, "(10)"), Is.EqualTo(10L));
            Assert.That(SqlUtils.GetSqlDefaultValue(SqlDataType.SmallInt, "(7)"), Is.EqualTo((short)7));
            Assert.That(SqlUtils.GetSqlDefaultValue(SqlDataType.TinyInt, "(7)"), Is.EqualTo((byte)7));
            Assert.That(SqlUtils.GetSqlDefaultValue(SqlDataType.Decimal, "(2)"), Is.EqualTo(2m));
            Assert.That(SqlUtils.GetSqlDefaultValue(SqlDataType.Money, "(2)"), Is.EqualTo(2m));
        });
    }

    [Test]
    public void GetSqlDefaultValue_BitDefinitions_ReturnTrueOnlyForOne()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SqlUtils.GetSqlDefaultValue(SqlDataType.Bit, "((1))"), Is.EqualTo(true));
            Assert.That(SqlUtils.GetSqlDefaultValue(SqlDataType.Bit, "((0))"), Is.EqualTo(false));
        });
    }

    [Test]
    public void GetSqlDefaultValue_TextDefinitions_StripTheQuotes()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SqlUtils.GetSqlDefaultValue(SqlDataType.NVarChar, "('abc')"), Is.EqualTo("abc"));
            Assert.That(SqlUtils.GetSqlDefaultValue(SqlDataType.VarChar, "('abc')"), Is.EqualTo("abc"));
            Assert.That(SqlUtils.GetSqlDefaultValue(SqlDataType.NText, "('abc')"), Is.EqualTo("abc"));
            Assert.That(SqlUtils.GetSqlDefaultValue(SqlDataType.Char, "('a')"), Is.EqualTo('a'));
        });
    }

    [Test]
    public void GetSqlDefaultValue_SmallDateTimeLiteral_ParsesTheDate()
    {
        Assert.That(SqlUtils.GetSqlDefaultValue(SqlDataType.SmallDateTime, "('2024-01-31')"), Is.EqualTo(new DateTime(2024, 1, 31, 0, 0, 0, DateTimeKind.Unspecified)));
    }

    [TestCase("([dbo].[ZeroGUID]())")]
    [TestCase("(dbo.ZeroGUID())")]
    public void GetSqlDefaultValue_ZeroGuidFunction_ReturnsEmptyGuid(string definition)
    {
        Assert.That(SqlUtils.GetSqlDefaultValue(SqlDataType.UniqueIdentifier, definition), Is.EqualTo(Guid.Empty));
    }

    [Test]
    public void GetSqlDefaultValue_GuidLiteral_ReturnsTheGuid()
    {
        Assert.That(SqlUtils.GetSqlDefaultValue(SqlDataType.UniqueIdentifier, $"('{KnownText}')"), Is.EqualTo(new Guid(KnownText)));
    }

    [Test]
    public void GetSqlDefaultValue_NewId_ReturnsANewGuid()
    {
        object? value = SqlUtils.GetSqlDefaultValue(SqlDataType.UniqueIdentifier, "(newid())");

        Assert.Multiple(() =>
        {
            Assert.That(value, Is.TypeOf<Guid>());
            Assert.That(value, Is.Not.EqualTo(Guid.Empty));
        });
    }

    [TestCase(SqlDataType.UniqueIdentifier, "(newsequentialid())")]
    [TestCase(SqlDataType.Int, "(abc)")]
    [TestCase(SqlDataType.Timestamp, "(1)")]
    [TestCase(SqlDataType.Binary, "(0x00)")]
    [TestCase(SqlDataType.Image, "(0x00)")]
    [TestCase(SqlDataType.VarBinary, "(0x00)")]
    public void GetSqlDefaultValue_UnsupportedDefinition_ReturnsNull(SqlDataType dataType, string definition)
    {
        Assert.That(SqlUtils.GetSqlDefaultValue(dataType, definition), Is.Null);
    }

    #endregion

    #region Join types

    [TestCase(SqlJoinType.Left, "LEFT")]
    [TestCase(SqlJoinType.Right, "RIGHT")]
    [TestCase(SqlJoinType.Inner, "INNER")]
    [TestCase(SqlJoinType.Cross, "CROSS")]
    [TestCase((SqlJoinType)99, "left")]
    public void GetSqlJoinTypeString_JoinType_ReturnsTheKeyword(SqlJoinType joinType, string expected)
    {
        Assert.That(SqlUtils.GetSqlJoinTypeString(joinType), Is.EqualTo(expected));
    }

    #endregion
}
