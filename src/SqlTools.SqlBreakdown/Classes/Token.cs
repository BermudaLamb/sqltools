using SqlTools.SqlBreakdown.Enums.SQL;

namespace SqlTools.SqlBreakdown.Classes;

public class Token
{
    public TokenType Type { get; }
    public string Value { get; }

    public Token(TokenType type, string value)
    {
        Type = type;
        Value = value;
    }

    public static Token None()
    {
        return new Token(TokenType.None, "");
    }

    public override string ToString()
    {
        return Value;
    }
}

