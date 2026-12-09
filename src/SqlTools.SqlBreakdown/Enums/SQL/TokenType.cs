namespace SqlTools.SqlBreakdown.Enums.SQL;

public enum TokenType
{
    None,
    Plus,
    Minus,
    Multiply,
    Divide,
    Number,
    String,
    LeftParenthesis,
    RightParenthesis,
    FunctionStart,
    FunctionEnd,
    ColumnIdentifier,
    Parameter,
    Operator
}

