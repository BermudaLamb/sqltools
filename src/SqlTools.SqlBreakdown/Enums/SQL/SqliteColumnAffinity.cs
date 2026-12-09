namespace SqlTools.SqlBreakdown.Enums.SQL;

/// <summary>
/// SQLite column affinity types. Determines how data is stored and converted.
/// </summary>
public enum SqliteColumnAffinity
{
    /// <summary>
    /// A column with TEXT affinity stores all data using storage classes NULL, TEXT or BLOB.
    /// If numerical data is inserted into a column with TEXT affinity it is converted into text form before being stored.
    /// </summary>
    Text = 0,

    /// <summary>
    /// A column with NUMERIC affinity may contain values using all five storage classes.
    /// When text data is inserted into a NUMERIC column, the storage class of the text is converted to INTEGER or REAL
    /// (in order of preference) if such conversion is lossless and reversible.
    /// </summary>
    Numeric = 1,

    /// <summary>
    /// A column that uses INTEGER affinity behaves the same as a column with NUMERIC affinity.
    /// The difference between INTEGER and NUMERIC affinity is only evident in a CAST expression.
    /// </summary>
    Integer = 2,

    /// <summary>
    /// A column with REAL affinity behaves like a column with NUMERIC affinity except that
    /// it forces integer values into floating point representation.
    /// </summary>
    Real = 3,

    /// <summary>
    /// Represents a date value. For all intents and purposes, a TEXT Field. Used by biz logic to help determine what values are going to look like.
    /// Note this is not a true SQLite Column Affinity but rather a SqlTools-specific extension.
    /// </summary>
    Date = 4
}

