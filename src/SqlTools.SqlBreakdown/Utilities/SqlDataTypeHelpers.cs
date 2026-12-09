using SqlTools.SqlBreakdown.Enums.SQL;

namespace SqlTools.SqlBreakdown.Utilities;

/// <summary>
/// SQL data type checking helper methods.
/// </summary>
public static partial class SqlUtils
{
    /// <summary>
    /// Determines if a SQL data type is a character type.
    /// </summary>
    /// <param name="dataType">The SQL data type.</param>
    /// <returns><c>true</c> if the data type is a character type; otherwise, <c>false</c>.</returns>
    public static bool IsCharacterType(SqlDataType dataType)
        => dataType switch
        {
            SqlDataType.Char or SqlDataType.NChar or SqlDataType.Text or SqlDataType.NText or SqlDataType.VarChar or SqlDataType.NVarChar => true,
            _ => false
        };

    /// <summary>
    /// Determines if a SQL data type is a date/time type.
    /// </summary>
    /// <param name="dataType">The SQL data type.</param>
    /// <returns><c>true</c> if the data type is a date/time type; otherwise, <c>false</c>.</returns>
    public static bool IsDateTimeType(SqlDataType dataType)
        => dataType switch
        {
            SqlDataType.DateTime or SqlDataType.SmallDateTime or SqlDataType.Date => true,
            _ => false
        };

    /// <summary>
    /// Determines if a SQL data type is a numeric type.
    /// </summary>
    /// <param name="dataType">The SQL data type.</param>
    /// <returns><c>true</c> if the data type is a numeric type; otherwise, <c>false</c>.</returns>
    public static bool IsNumericType(SqlDataType dataType)
        => dataType switch
        {
            SqlDataType.TinyInt or SqlDataType.SmallInt or SqlDataType.Int or SqlDataType.BigInt or SqlDataType.Decimal or SqlDataType.Money or SqlDataType.SmallMoney or SqlDataType.Float or SqlDataType.Real or SqlDataType.Numeric => true,
            _ => false
        };

    /// <summary>
    /// Test if the specified type can be cast to a string for SQL-side comparisons.
    /// E.g. this is safe for Integers, but not for Doubles since "3.0" != "3".
    /// </summary>
    /// <param name="dataType">The .NET data type.</param>
    /// <returns><c>true</c> if the type can be safely compared as a string; otherwise, <c>false</c>.</returns>
    public static bool IsStringComparableType(Type dataType)
    {
        if (dataType == typeof(float) || dataType == typeof(double) || dataType == typeof(decimal))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Gets the full SQL column type name including precision, scale, and max length.
    /// </summary>
    /// <param name="columnType">The SQL data type.</param>
    /// <param name="precision">The precision for decimal types.</param>
    /// <param name="scale">The scale for decimal types.</param>
    /// <param name="maxLength">The maximum length for variable-length types.</param>
    /// <returns>The full SQL type name.</returns>
    public static string GetColumnTypeFullName(SqlDataType columnType, int precision, int scale, int maxLength)
        => columnType switch
        {
            SqlDataType.BigInt => "bigint",
            SqlDataType.Binary => "binary",
            SqlDataType.Bit => "bit",
            SqlDataType.Char => $"char({(maxLength == -1 ? "max" : maxLength.ToString())})",
            SqlDataType.Date => "date",
            SqlDataType.DateTime => "datetime",
            SqlDataType.Decimal => $"decimal({precision},{scale})",
            SqlDataType.Float => "float",
            SqlDataType.Image => "image",
            SqlDataType.Int => "int",
            SqlDataType.Money => "money",
            SqlDataType.NChar => $"nchar({(maxLength == -1 ? "max" : (maxLength / 2).ToString())})",
            SqlDataType.NText => "ntext",
            SqlDataType.NVarChar => $"nvarchar({(maxLength == -1 ? "max" : (maxLength / 2).ToString())})",
            SqlDataType.Numeric => "numeric",
            SqlDataType.Real => "real",
            SqlDataType.SmallDateTime => "smalldatetime",
            SqlDataType.SmallInt => "smallint",
            SqlDataType.SmallMoney => "smallmoney",
            SqlDataType.Text => "text",
            SqlDataType.Timestamp => "timestamp",
            SqlDataType.TinyInt => "tinyint",
            SqlDataType.UniqueIdentifier => "uniqueidentifier",
            SqlDataType.VarBinary => "varbinary",
            SqlDataType.VarChar => $"varchar({(maxLength == -1 ? "max" : maxLength.ToString())})",
            SqlDataType.XML => "xml",
            _ => throw new NotImplementedException()
        };
}

