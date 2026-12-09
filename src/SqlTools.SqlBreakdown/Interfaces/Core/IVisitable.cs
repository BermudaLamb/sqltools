namespace SqlTools.SqlBreakdown.Interfaces.Core;

public interface IVisitable
{
    T Accept<T>(IVisitor<T> visitor);
}

