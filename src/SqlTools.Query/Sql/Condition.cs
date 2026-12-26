namespace SqlTools.Query;

/// <summary>
/// #256: a WHERE or HAVING condition, put in brackets as the dialect packages' CommandVisitors put theirs: an AND
/// brackets an OR or NOT inside it, an OR brackets an AND or NOT, and NOT brackets an AND or OR.
/// </summary>
internal abstract record Condition
{
    public abstract string Sql { get; }

    public static Condition operator &(Condition a, Condition b) => new All(a, b);

    public static Condition operator |(Condition a, Condition b) => new Either(a, b);

    protected static string Inner(Condition condition, Func<Condition, bool> bracket) =>
        bracket(condition) ? $"({condition.Sql})" : condition.Sql;

    internal sealed record Plain(string Text) : Condition
    {
        public override string Sql => Text;
    }

    internal sealed record All(Condition A, Condition B) : Condition
    {
        public override string Sql =>
            $"{Inner(A, c => c is Either or Not)} AND {Inner(B, c => c is Either or Not)}";
    }

    internal sealed record Either(Condition A, Condition B) : Condition
    {
        public override string Sql =>
            $"{Inner(A, c => c is All or Not)} OR \n{Inner(B, c => c is All or Not)}";
    }

    internal sealed record Not(Condition A) : Condition
    {
        public override string Sql => $"NOT {Inner(A, c => c is All or Either)}";
    }
}
