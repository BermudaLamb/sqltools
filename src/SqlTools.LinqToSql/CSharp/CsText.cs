using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis.CSharp;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>Names and literals written as C# (#68).</summary>
internal static class CsText
{
    /// <summary>A SQL name as a C# identifier: kept as it is when it can be, else made into one.</summary>
    internal static string Id(string name)
    {
        var text = new StringBuilder();
        foreach (var c in name)
        {
            text.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
        }

        if (text.Length == 0 || char.IsDigit(text[0]))
        {
            text.Insert(0, '_');
        }

        var id = text.ToString();
        return SyntaxFacts.GetKeywordKind(id) != SyntaxKind.None || SyntaxFacts.GetContextualKeywordKind(id) is SyntaxKind.FromKeyword
            or SyntaxKind.WhereKeyword or SyntaxKind.SelectKeyword or SyntaxKind.GroupKeyword or SyntaxKind.IntoKeyword
            or SyntaxKind.OrderByKeyword or SyntaxKind.JoinKeyword or SyntaxKind.LetKeyword or SyntaxKind.OnKeyword
            or SyntaxKind.EqualsKeyword or SyntaxKind.ByKeyword or SyntaxKind.AscendingKeyword or SyntaxKind.DescendingKeyword
            ? "@" + id
            : id;
    }

    /// <summary>A name for a variable, such as <c>org</c> for the CTE <c>Org</c>.</summary>
    internal static string Variable(string name)
    {
        var id = Id(name).TrimStart('@');
        var camel = id.Length > 1 && id.All(c => !char.IsLetter(c) || char.IsUpper(c))
            ? id.ToLowerInvariant()
            : char.ToLowerInvariant(id[0]) + id[1..];
        return Id(camel);
    }

    internal static string String(string value)
    {
        var text = new StringBuilder("\"");
        foreach (var c in value)
        {
            text.Append(c switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                _ => c.ToString(),
            });
        }

        return text.Append('"').ToString();
    }

    /// <summary>A parameter's value as a C# literal, or null when it has none C# can write.</summary>
    internal static string? Value(object? value) => value switch
    {
        null => null,
        string s => String(s),
        bool b => b ? "true" : "false",
        int i => i.ToString(CultureInfo.InvariantCulture),
        long l => l.ToString(CultureInfo.InvariantCulture) + "L",
        short s => s.ToString(CultureInfo.InvariantCulture),
        byte b => b.ToString(CultureInfo.InvariantCulture),
        decimal m => m.ToString(CultureInfo.InvariantCulture) + "m",
        double d => d.ToString("R", CultureInfo.InvariantCulture) + (d % 1 == 0 ? ".0" : string.Empty),
        float f => f.ToString("R", CultureInfo.InvariantCulture) + "f",
        DateTime t when t.TimeOfDay == TimeSpan.Zero => string.Create(CultureInfo.InvariantCulture, $"new DateTime({t.Year}, {t.Month}, {t.Day})"),
        DateTime t => string.Create(CultureInfo.InvariantCulture, $"new DateTime({t.Year}, {t.Month}, {t.Day}, {t.Hour}, {t.Minute}, {t.Second})"),
        _ => null,
    };

    // Words in a parameter name that suggest its type (GuessType).
    private static readonly string[] DateWords = ["date", "since", "until", "time", "from", "start", "end", "before", "after", "when", "day"];
    private static readonly string[] IntWords = ["id", "count", "top", "page", "size", "number", "qty", "quantity", "limit", "offset", "skip", "take", "year", "month", "min", "max"];
    private static readonly string[] DecimalWords = ["amount", "price", "total", "cost", "rate"];

    /// <summary>A guess at a parameter's type from its name, for one with no value.</summary>
    internal static string GuessType(string name)
    {
        var lower = name.ToLowerInvariant();
        if (DateWords.Any(lower.Contains))
        {
            return "DateTime";
        }

        if (IntWords.Any(w => lower == w || lower.EndsWith(w, StringComparison.Ordinal) || lower.StartsWith(w, StringComparison.Ordinal)))
        {
            return "int";
        }

        if (DecimalWords.Any(lower.Contains))
        {
            return "decimal";
        }

        if (lower.StartsWith("is", StringComparison.Ordinal) || lower.StartsWith("has", StringComparison.Ordinal))
        {
            return "bool";
        }

        return "string";
    }

    /// <summary>
    /// Text as a C# literal for a clause (#192): in quotes when it's one plain line, <c>@"…"</c> when
    /// that line has a quote or backslash, else a verbatim string that starts on a new line, its lines
    /// indented under the code that holds it. Quotes inside a verbatim string are doubled. Text with a
    /// string or quoted name that spans lines is written exactly as it is, on the same line as the code,
    /// because an indent would change that value (#233).
    /// </summary>
    internal static string Clause(string text, string indent, SqlTextRules rules)
    {
        if (HasTextOverLines(text, rules))
        {
            return Verbatim(text.Trim());
        }

        var lines = Dedent(text);
        if (lines.Count == 1)
        {
            return lines[0].Contains('"', StringComparison.Ordinal) || lines[0].Contains('\\', StringComparison.Ordinal)
                ? Verbatim(lines[0])
                : String(lines[0]);
        }

        var inner = indent + "    ";
        var body = string.Join('\n', lines.Select(line => line.Length == 0 ? string.Empty : inner + line));
        return Verbatim('\n' + body);
    }

    private static string Verbatim(string value) => "@\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    /// <summary>Whether a string or a quoted name in the SQL spans lines, so moving its lines would change it (#233).</summary>
    internal static bool HasTextOverLines(string sql, SqlTextRules rules) =>
        sql.Contains('\n') && SqlTextSpans.Find(sql, rules).Any(span => !span.IsComment && sql.IndexOf('\n', span.Start, span.End - span.Start) >= 0);

    /// <summary>Text's lines, with blank lines at the ends dropped and the indent they share taken off.</summary>
    internal static List<string> Dedent(string text)
    {
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Select(l => l.TrimEnd()).ToList();
        while (lines.Count > 0 && lines[0].Length == 0) lines.RemoveAt(0);
        while (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        if (lines.Count == 0) return [string.Empty];
        var shared = lines.Where(l => l.Length > 0).Min(l => l.Length - l.TrimStart().Length);
        return lines.Select(l => l.Length >= shared ? l[shared..] : l.TrimStart()).ToList();
    }
}
