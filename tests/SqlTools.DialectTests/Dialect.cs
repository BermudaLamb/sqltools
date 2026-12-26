using SqlTools.Breakdowns.SqlServer;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.DialectTests;

/// <summary>
/// What the shared tests need to know about a dialect (#248): how to make its query, and the SQL that differs from one
/// dialect to the next.
/// </summary>
public abstract class Dialect
{
    /// <summary>A new, empty query.</summary>
    public abstract QueryBreakdown Create();

    /// <summary>Parses a query.</summary>
    public abstract QueryBreakdown Parse(string sql);

    /// <summary>The column id of table t, as the dialect writes it.</summary>
    public abstract string Column { get; }

    /// <summary>The parameter since, as the dialect writes it in SQL.</summary>
    public abstract string Parameter { get; }

    /// <summary>The parameter's key, when it isn't what the SQL has.</summary>
    public virtual string Key => Parameter;

    /// <summary>A page of five rows, as the dialect writes it.</summary>
    public virtual string FiveRows => "LIMIT 5";

    /// <summary>Ten rows after the first twenty, as the dialect writes it.</summary>
    public virtual string TenRowsAfterTwenty => "LIMIT 10 OFFSET 20";

    /// <summary>Strings and quoted names on one line, with spaces that formatting has to keep.</summary>
    public abstract IEnumerable<string> Strings { get; }

    /// <summary>
    /// Strings in forms that only some dialects have, where an apostrophe, a bracket, a comma or a clause's name is
    /// text (#234). None for a dialect without them.
    /// </summary>
    public virtual IEnumerable<string> PrefixedStrings => [];

    /// <summary>Whether a backslash in a string takes the next character with it, as in <c>'it\'s'</c> (#271).</summary>
    public virtual bool BackslashEscapes => false;

    /// <summary>Strings in the dialect's own forms over several lines. Every dialect is also tested with plain ones.</summary>
    public abstract IEnumerable<string> LongStrings { get; }

    /// <summary>A new, empty collection of the dialect's statements (#239).</summary>
    public abstract SqlBreakdownCollection CreateCollection();

    /// <summary>A collection of a script's statements, split the way the dialect's collection splits one (#239).</summary>
    public abstract SqlBreakdownCollection ParseScript(string script);

    /// <summary>What the dialect's collection writes between statements: GO, or the ; that ends one (#239).</summary>
    public virtual string StatementSeparator => ";";

    /// <summary>
    /// Whether a key of GetMergedParameters is the parameter Status, as the recursive CTE tests look for it (#319). Each
    /// dialect's test had its own search; the one with neither @ nor $ is SqlServer's.
    /// </summary>
    public virtual bool IsMergedStatusKey(string key) => key.Contains("Status") && !key.Contains('@') && !key.Contains('$');
}
