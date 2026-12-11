using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Exceptions;

namespace SqlTools.SqlBreakdown.Utilities;

/// <summary>
/// Provides comprehensive SQL utility functions for database operations, query building, and SQL data type handling.
/// </summary>
public static partial class SqlUtils
{
    /// <summary>
    /// Maximum length for NVARCHAR data type.
    /// </summary>
    public const int MAX_NVARCHAR_LENGTH = 4000;

    /// <summary>
    /// Default date/time format for SQL insert operations.
    /// </summary>
    public const string DATETIME_INSERT_FORMAT = "yyyyMMdd HH:mm:ss";

    private const string DEFAULT_SCHEMA = "dbo";
    private static readonly char[] separator = new[] { ',' };
    private static readonly char[] spaceSeparator = new[] { ' ' };

    #region SQL String Manipulation

    /// <summary>
    /// Strips table aliases from column names in a SQL string (e.g., "abc.ColumnName" becomes "ColumnName").
    /// </summary>
    /// <param name="sql">The SQL string to process.</param>
    /// <returns>The SQL string with column table aliases removed.</returns>
    public static string StripColumnTableAlias(string sql)
    {
        // Break sql into words and remove "abc." from each column
        string[] commaWords = sql.Split(separator, StringSplitOptions.RemoveEmptyEntries);
        var newParts = new List<string>();

        foreach (string commaWord in commaWords)
        {
            string[] spaceWords = commaWord.Split(spaceSeparator, StringSplitOptions.RemoveEmptyEntries);
            var newSpaceWords = new List<string>();

            foreach (string spaceWord in spaceWords)
            {
                int dotIndex = spaceWord.IndexOf('.');
                if (dotIndex >= 0)
                {
                    newSpaceWords.Add(spaceWord.Substring(dotIndex + 1));
                }
                else
                {
                    newSpaceWords.Add(spaceWord);
                }
            }

            newParts.Add(string.Join(" ", newSpaceWords));
        }

        return string.Join(",", newParts);
    }

    /// <summary>
    /// Escapes single quotes in SQL strings by doubling them.
    /// </summary>
    /// <param name="sql">The SQL string to escape.</param>
    /// <returns>The escaped SQL string.</returns>
    public static string EscapeInvalidCharacter(string sql)
    {
        if (string.IsNullOrEmpty(sql))
        {
            return string.Empty;
        }

        return sql.Replace("'", "''");
    }

    /// <summary>
    /// Adds brackets around a string if not already present.
    /// </summary>
    /// <param name="str">The string to bracket.</param>
    /// <returns>The bracketed string.</returns>
    public static string AddBrackets(string str)
    {
        string newstr = str;

        if (!str.StartsWith('['))
        {
            newstr = "[" + str;
        }

        if (!str.EndsWith(']'))
        {
            newstr = newstr + "]";
        }

        return newstr;
    }

    /// <summary>
    /// Removes brackets from a string.
    /// </summary>
    /// <param name="str">The string to unbracket.</param>
    /// <returns>The string without brackets.</returns>
    public static string RemoveBrackets(string str)
        => str.Trim('[', ']');

    /// <summary>
    /// Removes invalid SQL characters from a string to create a SQL-friendly name.
    /// </summary>
    /// <param name="str">The string to process.</param>
    /// <param name="replacement">The replacement string for invalid characters.</param>
    /// <returns>A SQL-safe string.</returns>
    public static string GetSqlFriendlyName(string str, string replacement = "")
    {
        // Invalid characters --> . , ; ' ` : / \ * | ? " & % $ ! + = ( ) [ ] { } - ~ ^
        return new Regex(@"[\.,;'`:/\\*\|?""&%\$!\+=\(\)\[\]{}\-~\ \^]", RegexOptions.None, RegexDefaults.MatchTimeout).Replace(str, replacement);
    }

    #endregion

    #region SQL Object Name Handling

    /// <summary>
    /// Constructs a fully qualified SQL object expression from schema and object names.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="objectName">The object name.</param>
    /// <returns>A fully qualified SQL object expression in format [schema].[object].</returns>
    public static string GetSqlObjectExpression(string schemaName, string objectName)
    {
        schemaName = schemaName.Trim('[', ']');
        objectName = objectName.Trim('[', ']');
        return $"[{schemaName}].[{objectName}]";
    }

    /// <summary>
    /// Extracts the object name from a fully qualified SQL object expression.
    /// </summary>
    /// <param name="objectExpression">The SQL object expression (e.g., "[schema].[object]").</param>
    /// <returns>The object name without brackets.</returns>
    /// <exception cref="NotSupportedException">Thrown when the expression contains multiple dots.</exception>
    public static string GetSqlObjectName(string objectExpression)
    {
        int dotIndex = objectExpression.IndexOf('.');
        if (dotIndex == -1)
        {
            return objectExpression;
        }

        if (objectExpression.Count(x => x == '.') > 1)
        {
            if (Debugger.IsAttached)
            {
                Debugger.Break();
            }
            throw new NotSupportedException("Indeterminable Object Name");
        }

        string oName = objectExpression.Substring(dotIndex + 1);
        return oName.Replace("[", string.Empty).Replace("]", string.Empty);
    }

    /// <summary>
    /// Returns the schema name from a table expression. For instance, data.DimClient or [data].[DimClient] will both return 'data'.
    /// WARNING: Does not support table expressions containing multiple decimal points.
    /// </summary>
    /// <param name="objectExpression">The SQL object expression.</param>
    /// <returns>The schema name, or "dbo" if no schema is specified.</returns>
    /// <exception cref="NotSupportedException">Thrown when the expression contains multiple dots.</exception>
    public static string GetSqlSchemaName(string objectExpression)
    {
        int dotIndex = objectExpression.IndexOf('.');
        if (dotIndex == -1)
        {
            return "dbo"; // Assume dbo if no dot is present
        }

        if (objectExpression.Count(x => x == '.') > 1)
        {
            if (Debugger.IsAttached)
            {
                Debugger.Break();
            }
            throw new NotSupportedException("Indeterminable Schema Name");
        }

        string schema = objectExpression.Substring(0, dotIndex);
        return schema.Replace("[", string.Empty).Replace("]", string.Empty);
    }

    /// <summary>
    /// Determines if the specified schema name is the default schema.
    /// </summary>
    /// <param name="schemaName">The schema name to check.</param>
    /// <returns><c>true</c> if the schema is the default schema; otherwise, <c>false</c>.</returns>
    public static bool IsDefaultSchema(string schemaName)
        => string.Equals(DEFAULT_SCHEMA, schemaName, StringComparison.OrdinalIgnoreCase);

    #endregion

    #region SQL Data Type Conversions

    /// <summary>
    /// Gets the string conversion length for a given SQL data type.
    /// </summary>
    /// <param name="dataType">The SQL data type.</param>
    /// <returns>The maximum length needed to represent the data type as a string.</returns>
    public static int GetStringConversionLength(SqlDataType dataType)
        => dataType switch
        {
            SqlDataType.BigInt => long.MaxValue.ToString().Length,
            SqlDataType.Bit => 1,
            SqlDataType.Decimal or SqlDataType.Money or SqlDataType.SmallMoney => decimal.MaxValue.ToString().Length,
            SqlDataType.Float or SqlDataType.Real => double.MaxValue.ToString().Length,
            SqlDataType.Int => int.MaxValue.ToString().Length,
            SqlDataType.SmallInt => short.MaxValue.ToString().Length,
            SqlDataType.TinyInt => byte.MaxValue.ToString().Length,
            SqlDataType.UniqueIdentifier => Guid.Empty.ToString().Length,
            SqlDataType.Date => DateTime.Today.ToString().Length,
            _ => MAX_NVARCHAR_LENGTH
        };

    /// <summary>
    /// Converts a GUID to a SQL-safe alias string.
    /// </summary>
    /// <param name="guid">The GUID to convert.</param>
    /// <param name="prefix">The prefix for the alias.</param>
    /// <returns>A SQL-safe alias string.</returns>
    public static string ConvertGuidToAlias(Guid guid, string prefix)
        => $"{prefix}{guid.ToString().Replace("-", string.Empty).ToUpperInvariant()}";

    /// <summary>
    /// Determines if the SQL data type has a fixed precision.
    /// </summary>
    /// <param name="dataType">The SQL data type.</param>
    /// <returns><c>true</c> if the data type has fixed precision; otherwise, <c>false</c>.</returns>
    public static bool IsFixedPrecision(SqlDataType dataType)
        => dataType != SqlDataType.Decimal;

    /// <summary>
    /// Determines if the SQL data type has a fixed scale.
    /// </summary>
    /// <param name="dataType">The SQL data type.</param>
    /// <returns><c>true</c> if the data type has fixed scale; otherwise, <c>false</c>.</returns>
    public static bool IsFixedScale(SqlDataType dataType)
        => IsFixedPrecision(dataType);

    /// <summary>
    /// Determines if the SQL data type has a fixed maximum length.
    /// </summary>
    /// <param name="dataType">The SQL data type.</param>
    /// <returns><c>true</c> if the data type has fixed maximum length; otherwise, <c>false</c>.</returns>
    public static bool IsFixedMaxLength(SqlDataType dataType)
        => dataType switch
        {
            SqlDataType.TinyInt or SqlDataType.Bit => true,
            SqlDataType.SmallInt => true,
            SqlDataType.Int or SqlDataType.Real or SqlDataType.SmallDateTime or SqlDataType.SmallMoney or SqlDataType.Decimal or SqlDataType.Money => true,
            SqlDataType.BigInt or SqlDataType.DateTime or SqlDataType.Float or SqlDataType.Timestamp or SqlDataType.Date => true,
            SqlDataType.UniqueIdentifier or SqlDataType.XML => true,
            _ => false
        };

    /// <summary>
    /// Gets the fixed scale for a SQL data type.
    /// </summary>
    /// <param name="dataType">The SQL data type.</param>
    /// <returns>The fixed scale value.</returns>
    /// <exception cref="NotImplementedException">Thrown for Decimal types which don't have a fixed scale.</exception>
    public static byte GetFixedScale(SqlDataType dataType)
        => dataType switch
        {
            SqlDataType.DateTime => 3,
            SqlDataType.Money => 4,
            SqlDataType.SmallMoney => 4,
            SqlDataType.Decimal => throw new NotImplementedException(),
            _ => 0
        };

    /// <summary>
    /// Gets the fixed precision for a SQL data type.
    /// </summary>
    /// <param name="dataType">The SQL data type.</param>
    /// <returns>The fixed precision value.</returns>
    public static byte GetFixedPrecision(SqlDataType dataType)
        => dataType switch
        {
            SqlDataType.BigInt => 19,
            SqlDataType.Binary => 0,
            SqlDataType.Bit => 1,
            SqlDataType.Char => 0,
            SqlDataType.DateTime => 23,
            SqlDataType.Date => 10,
            SqlDataType.Float => 53,
            SqlDataType.Image => 0,
            SqlDataType.Int => 10,
            SqlDataType.Money => 19,
            SqlDataType.NChar => 19,
            SqlDataType.NText => 0,
            SqlDataType.NVarChar => 0,
            SqlDataType.Real => 24,
            SqlDataType.SmallDateTime => 16,
            SqlDataType.SmallInt => 5,
            SqlDataType.SmallMoney => 10,
            SqlDataType.Text => 0,
            SqlDataType.Timestamp => 0,
            SqlDataType.TinyInt => 3,
            SqlDataType.UniqueIdentifier => 0,
            SqlDataType.XML => 0,
            SqlDataType.VarBinary => 0,
            SqlDataType.VarChar => 0,
            _ => 0
        };

    /// <summary>
    /// Gets the fixed maximum length for a SQL data type.
    /// </summary>
    /// <param name="dataType">The SQL data type.</param>
    /// <returns>The fixed maximum length in bytes.</returns>
    /// <exception cref="NotImplementedException">Thrown for data types that don't have a fixed length.</exception>
    public static short GetFixedMaxLength(SqlDataType dataType)
        => dataType switch
        {
            SqlDataType.TinyInt or SqlDataType.Bit => 1,
            SqlDataType.SmallInt => 2,
            SqlDataType.Date => 3,
            SqlDataType.Int or SqlDataType.Real or SqlDataType.SmallDateTime or SqlDataType.SmallMoney => 4,
            SqlDataType.BigInt or SqlDataType.DateTime or SqlDataType.Float or SqlDataType.Timestamp or SqlDataType.Money => 8,
            SqlDataType.UniqueIdentifier => 16,
            SqlDataType.Decimal or SqlDataType.XML => 17, // Not a TRUE fixed max length, but can't throw NotImplementedException
            _ => throw new NotImplementedException()
        };

    #endregion

    #region Well-Known SQL Errors

    /// <summary>
    /// Enumeration of well-known SQL errors that can be identified from exception messages.
    /// </summary>
    public enum WellKnownSqlError
    {
        /// <summary>
        /// Unknown error.
        /// </summary>
        Unknown,

        /// <summary>
        /// A unique key constraint was violated. Table has column(s) that must contain unique values.
        /// </summary>
        UniqueKeyViolation,

        /// <summary>
        /// The view cannot be updated because it would update multiple base tables.
        /// </summary>
        UpdateViewMultipleTables,

        /// <summary>
        /// There is already an object named '{ATTEMPTED TO CREATE}' in the database.
        /// </summary>
        ObjectAlreadyExists,

        /// <summary>
        /// Cannot truncate table 'TABLENAME' because it is being referenced by a FOREIGN KEY constraint.
        /// </summary>
        TruncateTableForeignKeyReferenceError,

        /// <summary>
        /// Could not truncate object 'TABLENAME' because it is not a table.
        /// </summary>
        TruncateTableNotATableError
    }

    /// <summary>
    /// Identifies the type of well-known SQL error from an exception.
    /// </summary>
    /// <param name="ex">The exception to analyze.</param>
    /// <returns>The identified well-known SQL error type.</returns>
    public static WellKnownSqlError GetWellKnownSqlError(Exception ex)
    {
        string msg = ex.Message;

        Match match = Regex.Match(msg, @".*?Violation of UNIQUE KEY constraint (.*?) Cannot insert duplicate key in object (.*?)", RegexOptions.None, RegexDefaults.MatchTimeout);
        if (match.Success)
        {
            return WellKnownSqlError.UniqueKeyViolation;
        }

        match = Regex.Match(msg, @".*Cannot insert duplicate key row in object.*", RegexOptions.IgnoreCase, RegexDefaults.MatchTimeout);
        if (match.Success)
        {
            return WellKnownSqlError.UniqueKeyViolation;
        }

        match = Regex.Match(msg, @".*Update or insert of view or function (.*?) failed because it contains a derived or constant field.*", RegexOptions.None, RegexDefaults.MatchTimeout);
        if (match.Success)
        {
            return WellKnownSqlError.UpdateViewMultipleTables;
        }

        match = Regex.Match(msg, @".*There is already an object named (.*?) in the database.*", RegexOptions.None, RegexDefaults.MatchTimeout);
        if (match.Success)
        {
            return WellKnownSqlError.ObjectAlreadyExists;
        }

        match = Regex.Match(msg, @".*Cannot truncate table (.*?) because it is being referenced by a FOREIGN KEY constraint.*", RegexOptions.None, RegexDefaults.MatchTimeout);
        if (match.Success)
        {
            return WellKnownSqlError.TruncateTableForeignKeyReferenceError;
        }

        match = Regex.Match(msg, @".*Could not truncate object (.*?) because it is not a table.*", RegexOptions.None, RegexDefaults.MatchTimeout);
        if (match.Success)
        {
            return WellKnownSqlError.TruncateTableNotATableError;
        }

        return WellKnownSqlError.Unknown;
    }

    #endregion

    #region Data Type Helper Methods

    /// <summary>
    /// Gets a client-friendly name for a SQL data type.
    /// </summary>
    /// <param name="dataType">The SQL data type.</param>
    /// <returns>A user-friendly name for the data type.</returns>
    public static string GetClientFriendlyDataTypeName(SqlDataType dataType)
        => dataType switch
        {
            SqlDataType.NChar or SqlDataType.NVarChar or SqlDataType.Char or SqlDataType.VarChar or SqlDataType.Text => "Text",
            SqlDataType.Int or SqlDataType.SmallInt or SqlDataType.TinyInt or SqlDataType.BigInt => "Whole Number",
            SqlDataType.Decimal or SqlDataType.Float or SqlDataType.Real => "Decimal",
            SqlDataType.Binary or SqlDataType.VarBinary => "Binary Field",
            SqlDataType.Image => "Image",
            SqlDataType.DateTime or SqlDataType.SmallDateTime or SqlDataType.Date => "Date",
            SqlDataType.Money or SqlDataType.SmallMoney => "Dollars",
            SqlDataType.Timestamp => "Version",
            _ => dataType.ToString()
        };

    /// <summary>
    /// Returns the SQL data types that can be used as identity columns.
    /// </summary>
    /// <returns>An enumerable collection of SQL data types suitable for identity columns.</returns>
    public static IEnumerable<SqlDataType> IdentityColumnTypes()
        =>
        [
            SqlDataType.BigInt,
            SqlDataType.TinyInt,
            SqlDataType.Int,
            SqlDataType.SmallInt
        ];

    /// <summary>
    /// Gets the SQL sort direction string for a given sort direction enumeration.
    /// </summary>
    /// <param name="sortDirection">The sort direction.</param>
    /// <returns>The SQL direction string ("ASC" or "DESC").</returns>
    /// <exception cref="NotImplementedException">Thrown for unsupported sort directions.</exception>
    public static string GetOrderBySqlDirectionString(SortDirection sortDirection)
        => sortDirection switch
        {
            SortDirection.Ascending => "ASC",
            SortDirection.Descending => "DESC",
            _ => throw new NotImplementedException()
        };

    /// <summary>
    /// Converts a SQL data type to a simple data type category.
    /// </summary>
    /// <param name="dataType">The SQL data type.</param>
    /// <returns>The simple data type category.</returns>
    public static SimpleDataType GetSimpleDataType(SqlDataType dataType)
        => dataType switch
        {
            SqlDataType.Int or SqlDataType.BigInt or SqlDataType.Decimal or SqlDataType.Float or SqlDataType.Money or SqlDataType.Real or SqlDataType.SmallInt or SqlDataType.SmallMoney or SqlDataType.TinyInt => SimpleDataType.Numeric,
            SqlDataType.DateTime or SqlDataType.SmallDateTime or SqlDataType.Timestamp or SqlDataType.Date => SimpleDataType.Date,
            SqlDataType.Bit => SimpleDataType.Boolean,
            SqlDataType.UniqueIdentifier => SimpleDataType.GUID,
            _ => SimpleDataType.String
        };

    /// <summary>
    /// Validates if a string value is valid for a given simple data type.
    /// </summary>
    /// <param name="simpleDataType">The simple data type.</param>
    /// <param name="value">The string value to validate.</param>
    /// <returns><c>true</c> if the value is valid for the data type; otherwise, <c>false</c>.</returns>
    public static bool IsStringValueValidForSimpleDataType(SimpleDataType simpleDataType, string value)
    {
        switch (simpleDataType)
        {
            case SimpleDataType.Boolean:
                if (value == "0" || value.Equals("no", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
                if (value == "1" || value.Equals("yes", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
                return bool.TryParse(value, out _);

            case SimpleDataType.Date:
                return DateTime.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out _);

            case SimpleDataType.Numeric:
                return IsNumeric(value);

            case SimpleDataType.GUID:
                return GuidUtils.IsGuid(value);

            default:
                return true;
        }
    }

    /// <summary>
    /// Checks if a string represents a numeric value.
    /// </summary>
    /// <param name="value">The string to check.</param>
    /// <returns><c>true</c> if the string is numeric; otherwise, <c>false</c>.</returns>
    private static bool IsNumeric(string value)
        => double.TryParse(value, out _);

    /// <summary>
    /// Gets the .NET Type corresponding to a SQL data type.
    /// </summary>
    /// <param name="dataType">The SQL data type.</param>
    /// <returns>The corresponding .NET Type.</returns>
    public static Type GetValueType(SqlDataType dataType)
    {
        SimpleDataType simpleType = GetSimpleDataType(dataType);
        return simpleType switch
        {
            SimpleDataType.Boolean => typeof(bool),
            SimpleDataType.Date => typeof(DateTime),
            SimpleDataType.Numeric => typeof(double),
            SimpleDataType.GUID => typeof(Guid),
            _ => typeof(string)
        };
    }

    /// <summary>
    /// Converts a System.Data.SqlDbType to the internal SQL data type enumeration.
    /// </summary>
    /// <param name="dataType">The SqlDbType to convert.</param>
    /// <returns>The corresponding SQL data type.</returns>
    public static SqlDataType GetSqlDataType(SqlDbType dataType)
        => dataType switch
        {
            SqlDbType.BigInt => SqlDataType.BigInt,
            SqlDbType.Binary => SqlDataType.Binary,
            SqlDbType.Bit => SqlDataType.Bit,
            SqlDbType.Char => SqlDataType.Char,
            SqlDbType.DateTime2 or SqlDbType.DateTimeOffset or SqlDbType.DateTime => SqlDataType.DateTime,
            SqlDbType.Date => SqlDataType.Date,
            SqlDbType.Decimal => SqlDataType.Decimal,
            SqlDbType.Float => SqlDataType.Float,
            SqlDbType.Image => SqlDataType.Image,
            SqlDbType.Int => SqlDataType.Int,
            SqlDbType.Money => SqlDataType.Money,
            SqlDbType.NChar => SqlDataType.NChar,
            SqlDbType.NText => SqlDataType.NText,
            SqlDbType.NVarChar => SqlDataType.NVarChar,
            SqlDbType.Real => SqlDataType.Real,
            SqlDbType.SmallDateTime => SqlDataType.SmallDateTime,
            SqlDbType.SmallInt => SqlDataType.SmallInt,
            SqlDbType.SmallMoney => SqlDataType.SmallMoney,
            SqlDbType.Text => SqlDataType.Text,
            SqlDbType.Time or SqlDbType.Timestamp => SqlDataType.Timestamp,
            SqlDbType.TinyInt => SqlDataType.TinyInt,
            SqlDbType.UniqueIdentifier => SqlDataType.UniqueIdentifier,
            SqlDbType.VarBinary => SqlDataType.VarBinary,
            SqlDbType.VarChar => SqlDataType.VarChar,
            SqlDbType.Xml => SqlDataType.XML,
            _ => SqlDataType.NVarChar
        };

    #endregion

    #region Default Values

    /// <summary>
    /// Gets the SQL default value definition for a data type.
    /// </summary>
    /// <param name="dataType">The SQL data type.</param>
    /// <returns>A SQL default value definition string.</returns>
    public static string GetSqlDefaultValueDefinition(SqlDataType dataType)
        => dataType switch
        {
            SqlDataType.BigInt or SqlDataType.SmallInt or SqlDataType.Int or SqlDataType.TinyInt or SqlDataType.Bit or SqlDataType.Decimal or SqlDataType.Real or SqlDataType.Float or SqlDataType.Money or SqlDataType.SmallMoney => "(0)",
            SqlDataType.Char or SqlDataType.NChar or SqlDataType.VarChar or SqlDataType.NVarChar or SqlDataType.Text or SqlDataType.XML => "('')",
            SqlDataType.DateTime or SqlDataType.SmallDateTime or SqlDataType.Date => "(getdate())",
            SqlDataType.UniqueIdentifier => $"('{Guid.Empty}')",
            _ => string.Empty
        };

    /// <summary>
    /// Gets a "zero" value for a SQL data type.
    /// </summary>
    /// <param name="dataType">The SQL data type.</param>
    /// <returns>The zero value for the data type.</returns>
    public static object GetSqlZeroValue(SqlDataType dataType)
        => dataType switch
        {
            SqlDataType.BigInt or SqlDataType.SmallInt or SqlDataType.Int or SqlDataType.TinyInt or SqlDataType.Bit or SqlDataType.Decimal or SqlDataType.Real or SqlDataType.Float or SqlDataType.Money or SqlDataType.SmallMoney => 0,
            SqlDataType.Char or SqlDataType.NChar or SqlDataType.VarChar or SqlDataType.NVarChar => string.Empty,
            SqlDataType.DateTime or SqlDataType.SmallDateTime => new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), // SQL minimum date value is 1900/01/01
            SqlDataType.Date => new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), // SQL minimum date value is 1900/01/01
            SqlDataType.UniqueIdentifier => Guid.Empty,
            _ => string.Empty
        };

    /// <summary>
    /// Parses a SQL default value definition and returns the actual value.
    /// </summary>
    /// <param name="dataType">The SQL data type.</param>
    /// <param name="defaultValueDefinition">The default value definition string.</param>
    /// <returns>The parsed default value, or null if parsing fails.</returns>
#pragma warning disable S3776 // Cognitive Complexity of methods should not be too high - Large switch statement for SQL type parsing
    public static object? GetSqlDefaultValue(SqlDataType dataType, string defaultValueDefinition)
#pragma warning restore S3776
    {
        if (string.IsNullOrEmpty(defaultValueDefinition))
        {
            return null;
        }

        string s = defaultValueDefinition;

        // Strip outside parentheses
        while (s.Length > 0 && s[0] == '(' && s[s.Length - 1] == ')')
        {
            s = s.Substring(1, s.Length - 2);
        }

        try
        {
            switch (dataType)
            {
                case SqlDataType.BigInt:
                    return long.Parse(s);

                case SqlDataType.Binary:
                    if (Debugger.IsAttached)
                    {
                        Debugger.Break(); // Not supported yet
                    }
                    return null;

                case SqlDataType.Bit:
                    return s == "1";

                case SqlDataType.Char:
                    return s.Length > 2 ? s.Substring(1, s.Length - 2)[0] : s[0];

                case SqlDataType.DateTime:
                case SqlDataType.Date:
                    if (string.Equals(s, "getdate()", StringComparison.OrdinalIgnoreCase))
                    {
                        return DateTime.Now;
                    }
                    return DateTime.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

                case SqlDataType.Decimal:
                    return decimal.Parse(s);

                case SqlDataType.Float:
                    return float.Parse(s);

                case SqlDataType.Image:
                    if (Debugger.IsAttached)
                    {
                        Debugger.Break();
                    }
                    return null;

                case SqlDataType.Int:
                    return int.Parse(s);

                case SqlDataType.Money:
                    return decimal.Parse(s);

                case SqlDataType.NChar:
                    return s.Length > 2 ? s.Substring(1, s.Length - 2)[0] : s[0];

                case SqlDataType.NText:
                    return s.Trim('\'');

                case SqlDataType.NVarChar:
                    return s.Trim('\'');

                case SqlDataType.Real:
                    return double.Parse(s.Trim('\''));

                case SqlDataType.SmallDateTime:
                    if (string.Equals(s, "getdate()", StringComparison.OrdinalIgnoreCase))
                    {
                        return DateTime.Now;
                    }
                    return DateTime.Parse(s.Trim('\''), System.Globalization.CultureInfo.InvariantCulture);

                case SqlDataType.SmallInt:
                    return short.Parse(s);

                case SqlDataType.SmallMoney:
                    return decimal.Parse(s);

                case SqlDataType.Text:
                    return s;

                case SqlDataType.Timestamp:
                    if (Debugger.IsAttached)
                    {
                        Debugger.Break(); // Timestamps cannot have default values
                    }
                    throw new CatastrophicFailureException();

                case SqlDataType.TinyInt:
                    return byte.Parse(s);

                case SqlDataType.UniqueIdentifier:
                    if (string.Equals(s, "[dbo].[ZeroGUID]()", StringComparison.OrdinalIgnoreCase))
                    {
                        return Guid.Empty;
                    }
                    if (string.Equals(s, "dbo.ZeroGUID()", StringComparison.OrdinalIgnoreCase))
                    {
                        return Guid.Empty;
                    }
                    if (string.Equals(s, "newid()", StringComparison.OrdinalIgnoreCase))
                    {
                        return Guid.NewGuid();
                    }
                    if (string.Equals(s, "newsequentialid()", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new NotImplementedException(); // How to implement this?
                    }
                    return new Guid(s.Trim('\''));

                case SqlDataType.VarBinary:
                    if (Debugger.IsAttached)
                    {
                        Debugger.Break(); // Not supported yet
                    }
                    return null;

                case SqlDataType.VarChar:
                    return s.Trim('\'');
            }
        }
        catch
        {
            // Only want to do this if we absolutely have to, catch any special functions like [dbo].[ZeroGUID]()
            try
            {
                string toTest = s.Trim('\'');
                if (string.IsNullOrEmpty(toTest))
                {
                    return null;
                }

                // Would need to execute SQL here - skipping for this conversion
            }
            catch
            {
                // Swallow exception
            }
        }

        return null;
    }

    #endregion

    #region SQL Join and Connection Strings

    /// <summary>
    /// Gets the SQL JOIN type string for a given join type enumeration.
    /// </summary>
    /// <param name="sqlJoinType">The SQL join type.</param>
    /// <returns>The SQL join type string.</returns>
    public static string GetSqlJoinTypeString(SqlJoinType sqlJoinType)
        => sqlJoinType switch
        {
            SqlJoinType.Left => "LEFT",
            SqlJoinType.Right => "RIGHT",
            SqlJoinType.Inner => "INNER",
            SqlJoinType.Cross => "CROSS",
            _ => "left"
        };

    /// <summary>
    /// Constructs a SQL connection string from server and database names.
    /// </summary>
    /// <param name="databaseServer">The database server name.</param>
    /// <param name="databaseName">The database name.</param>
    /// <returns>A SQL connection string using integrated security.</returns>
    /// <remarks>
    /// #118: built with <see cref="DbConnectionStringBuilder"/>, which quotes each value, so a name
    /// such as <c>x;Password=y</c> stays one value rather than adding a setting.
    /// </remarks>
    public static string GetSqlConnectionString(string databaseServer, string databaseName)
    {
        var builder = new DbConnectionStringBuilder
        {
            ["Data Source"] = databaseServer,
            ["Initial Catalog"] = databaseName,
            ["Integrated Security"] = "SSPI",
        };

        return builder.ConnectionString;
    }

    #endregion

    // Additional helper methods are in SqlUtils.Helpers.cs (partial class)
    // SQL class definitions are in the Classes folder
    // SQL breakdown classes are in the Breakdowns folder
}

