namespace SqlTools.SqlBreakdown.Enums.SQL;

/// <summary>
/// SQL Server data types. Values match the xtype column from syscolumns.
/// </summary>
public enum SqlDataType
{
    /// <summary>
    /// Unknown data type.
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// IMAGE data type (xtype = 34).
    /// </summary>
    Image = 34,

    /// <summary>
    /// TEXT data type (xtype = 35).
    /// </summary>
    Text = 35,

    /// <summary>
    /// UNIQUEIDENTIFIER data type (xtype = 36).
    /// </summary>
    UniqueIdentifier = 36,

    /// <summary>
    /// TINYINT data type (xtype = 48).
    /// </summary>
    TinyInt = 48,

    /// <summary>
    /// SMALLINT data type (xtype = 52).
    /// </summary>
    SmallInt = 52,

    /// <summary>
    /// INT data type (xtype = 56).
    /// </summary>
    Int = 56,

    /// <summary>
    /// SMALLDATETIME data type (xtype = 58).
    /// </summary>
    SmallDateTime = 58,

    /// <summary>
    /// REAL data type (xtype = 59).
    /// </summary>
    Real = 59,

    /// <summary>
    /// MONEY data type (xtype = 60).
    /// </summary>
    Money = 60,

    /// <summary>
    /// DATETIME data type (xtype = 61).
    /// </summary>
    DateTime = 61,

    /// <summary>
    /// FLOAT data type (xtype = 62).
    /// </summary>
    Float = 62,

    /// <summary>
    /// NTEXT data type (xtype = 99).
    /// </summary>
    NText = 99,

    /// <summary>
    /// BIT data type (xtype = 104).
    /// </summary>
    Bit = 104,

    /// <summary>
    /// DECIMAL data type (xtype = 106).
    /// </summary>
    Decimal = 106,

    /// <summary>
    /// NUMERIC data type (xtype = 108).
    /// </summary>
    Numeric = 108,

    /// <summary>
    /// SMALLMONEY data type (xtype = 122).
    /// </summary>
    SmallMoney = 122,

    /// <summary>
    /// BIGINT data type (xtype = 127).
    /// </summary>
    BigInt = 127,

    /// <summary>
    /// VARBINARY data type (xtype = 165).
    /// </summary>
    VarBinary = 165,

    /// <summary>
    /// VARCHAR data type (xtype = 167).
    /// </summary>
    VarChar = 167,

    /// <summary>
    /// BINARY data type (xtype = 173).
    /// </summary>
    Binary = 173,

    /// <summary>
    /// CHAR data type (xtype = 175).
    /// </summary>
    Char = 175,

    /// <summary>
    /// TIMESTAMP data type (xtype = 189).
    /// </summary>
    Timestamp = 189,

    /// <summary>
    /// NVARCHAR data type (xtype = 231).
    /// </summary>
    NVarChar = 231,

    /// <summary>
    /// NCHAR data type (xtype = 239).
    /// </summary>
    NChar = 239,

    /// <summary>
    /// XML data type (xtype = 241).
    /// </summary>
    XML = 241,

    /// <summary>
    /// DATE data type (xtype = 40).
    /// </summary>
    Date = 40
}

