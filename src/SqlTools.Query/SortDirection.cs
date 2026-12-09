namespace SqlTools.Query;

public enum SortDirection
{
    Asc = 0,
    Desc = 1
}

public static class SortDirectionExtensions
{
    public static string ToSql(this SortDirection sortDirection)
    {
        return sortDirection.ToString().ToUpper();
    }
}
