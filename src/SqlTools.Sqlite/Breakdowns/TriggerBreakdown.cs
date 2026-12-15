using System.Text;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.Sqlite;

namespace SqlTools.Breakdowns.Sqlite;

/// <summary>
/// Represents a SQLite <c>CREATE TRIGGER</c> statement (#180). Its <c>BEGIN ... END</c> body is SQLite's only
/// block; each statement in it is broken down by <see cref="StatementBreakdown"/>.
/// </summary>
public class TriggerBreakdown : SqlBreakdownBase
{
    /// <summary>The comment written at the start of the trigger's body.</summary>
    public const string BodyNote = "-- SQLite: the trigger's body, run each time it fires; this BEGIN is not a transaction.";

    private const string NamePart = @"(?:""(?:[^""]|"""")*""|[\w$]+)";

    // A name, with its schema if it has one: main.trg, "my trigger".
    private const string NamePattern = NamePart + @"(?:\s*\.\s*" + NamePart + ")?";

    private static readonly StatementParser Parser = new();

    private static readonly Regex Header = new(
        @"^CREATE\s+(?<temporary>TEMP\s+|TEMPORARY\s+)?TRIGGER\s+(?<ifNotExists>IF\s+NOT\s+EXISTS\s+)?"
        + "(?<name>" + NamePattern + ")"
        + @"\s+(?:(?<timing>BEFORE|AFTER|INSTEAD\s+OF)\s+)?(?<event>DELETE|INSERT|UPDATE)(?:\s+OF\s+(?<columns>.+?))?"
        + @"\s+ON\s+(?<table>" + NamePattern + ")"
        + @"(?<forEachRow>\s+FOR\s+EACH\s+ROW)?(?:\s+WHEN\b\s*(?<when>.+))?$",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant,
        RegexDefaults.MatchTimeout);

    /// <summary>Gets or sets the trigger's name, with its schema if it has one.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether it's a TEMP trigger.</summary>
    public bool IsTemporary { get; set; }

    /// <summary>Gets or sets a value indicating whether it has IF NOT EXISTS.</summary>
    public bool IfNotExists { get; set; }

    /// <summary>Gets or sets when it runs: BEFORE, AFTER or INSTEAD OF; null when that isn't given, which is BEFORE.</summary>
    public string? Timing { get; set; }

    /// <summary>Gets or sets what fires it: INSERT, UPDATE or DELETE.</summary>
    public string Event { get; set; } = string.Empty;

    /// <summary>Gets or sets the columns of UPDATE OF; null when there are none.</summary>
    public string? UpdateColumns { get; set; }

    /// <summary>Gets or sets the table or view it's on.</summary>
    public string TableName { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether it has FOR EACH ROW. SQLite runs it for each row either way.</summary>
    public bool ForEachRow { get; set; }

    /// <summary>Gets or sets the WHEN condition; null when there's none.</summary>
    public string? WhenCondition { get; set; }

    /// <summary>Gets or sets the comments before the body; null when there are none.</summary>
    public string? Comment { get; set; }

    /// <summary>Gets or sets the statements of the body, in order, without the semicolons that end them.</summary>
    public List<ISqlBreakdown> Statements { get; set; } = [];

    /// <summary>
    /// Gets the CREATE TRIGGER statement, with <see cref="BodyNote"/> at the start of its body.
    /// </summary>
    /// <returns>The statement, ending with END.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(Comment)) sb.AppendLine(Comment);
        sb.AppendLine($"CREATE {(IsTemporary ? "TEMP " : "")}TRIGGER {(IfNotExists ? "IF NOT EXISTS " : "")}{Name}");

        var timing = Timing is null ? string.Empty : $"{Timing} ";
        var columns = string.IsNullOrWhiteSpace(UpdateColumns) ? string.Empty : $" OF {UpdateColumns}";
        sb.AppendLine($"{SqliteParsing.Indent}{timing}{Event}{columns} ON {TableName}");
        if (ForEachRow) sb.AppendLine($"{SqliteParsing.Indent}FOR EACH ROW");
        if (!string.IsNullOrWhiteSpace(WhenCondition)) sb.AppendLine($"{SqliteParsing.Indent}WHEN {WhenCondition}");

        sb.AppendLine("BEGIN");
        foreach (var line in Statements.Select(BodyText).Prepend(BodyNote))
        {
            sb.AppendLine(SqlUtils.IndentBlock(line, SqliteParsing.Indent));
        }

        sb.AppendLine("END");
        return sb.ToString();
    }

    /// <summary>
    /// Creates a deep clone of this trigger, its statements cloned too.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (TriggerBreakdown)base.Clone();
        clone.Statements = Statements.ConvertAll(statement => (ISqlBreakdown)statement.Clone());
        return clone;
    }

    /// <summary>
    /// Parses a CREATE TRIGGER statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The parsed trigger.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static TriggerBreakdown Parse(string sql) => SqliteParsing.Parse<TriggerBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a CREATE TRIGGER statement. A semicolon after its END is left out.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The parsed trigger if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">Why parsing failed, or empty.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out TriggerBreakdown result, out string errorMessage)
        => SqliteParsing.TryParse<TriggerBreakdown>(
            sql,
            "CREATE TRIGGER name [BEFORE|AFTER|INSTEAD OF] event ON table [WHEN condition] BEGIN statements; END",
            Read,
            out result,
            out errorMessage);

    private static TriggerBreakdown? Read(string statement)
    {
        var tokens = SqliteText.Tokenize(statement);
        var begin = tokens.FindIndex(token => token.Is("BEGIN"));

        // The last word is the END that closes the body: a CASE's own END would leave BEGIN open.
        if (begin < 0 || !tokens[^1].Is("END") || tokens.Skip(begin).Aggregate(0, SqliteText.Nest) != 0) return null;

        var head = Parser.ExtractSqlComments(statement[..tokens[begin].Start], out var comments).Trim();
        var header = Header.Match(head);
        if (!header.Success) return null;

        return new TriggerBreakdown
        {
            Name = header.Groups["name"].Value.Trim(),
            IsTemporary = header.Groups["temporary"].Success,
            IfNotExists = header.Groups["ifNotExists"].Success,
            Timing = Keyword(header.Groups["timing"]),
            Event = header.Groups["event"].Value.ToUpperInvariant(),
            UpdateColumns = header.Groups["columns"].Success ? header.Groups["columns"].Value : null,
            TableName = header.Groups["table"].Value.Trim(),
            ForEachRow = header.Groups["forEachRow"].Success,
            WhenCondition = header.Groups["when"].Success ? header.Groups["when"].Value : null,
            Comment = comments.Count > 0 ? string.Join(' ', comments) : null,
            Statements = ReadBody(statement, tokens, begin)
        };
    }

    // The statements between BEGIN and END. A semicolon always ends one: SQLite has no block inside a trigger's.
    private static List<ISqlBreakdown> ReadBody(string statement, List<SqliteToken> tokens, int begin)
    {
        var statements = new List<ISqlBreakdown>();
        var start = tokens[begin].End;
        foreach (var token in tokens.Skip(begin + 1).Where(next => next.Kind == SqliteTokenKind.Semicolon).Append(tokens[^1]))
        {
            var text = statement[start..token.Start].Trim();

            // The note is written anyway, so one written before isn't kept too.
            if (text.StartsWith(BodyNote, StringComparison.Ordinal)) text = text[BodyNote.Length..].Trim();
            if (text.Length > 0) statements.Add(StatementBreakdown.Parse(text));
            start = token.End;
        }

        return statements;
    }

    // INSTEAD OF may have more than one space in it.
    private static string? Keyword(Group group)
    {
        if (!group.Success) return null;
        var timing = group.Value.ToUpperInvariant();
        return timing.StartsWith("INSTEAD", StringComparison.Ordinal) ? "INSTEAD OF" : timing;
    }

    // A statement as the body holds it. A comment on its own gets no semicolon.
    private static string BodyText(ISqlBreakdown statement)
    {
        var text = statement.GetSql(includeSetupFinish: false).Trim();
        return SqliteText.HasCode(text) ? SqliteParsing.Terminated(text) : text;
    }
}
