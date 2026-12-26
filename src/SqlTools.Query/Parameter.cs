using System.Text.Json.Serialization;

namespace SqlTools.Query;

/// <summary>
/// A filter value given when the query runs, rather than written into the SQL, such as @since. In JSON
/// it's <c>{ "parameter": "since" }</c>.
/// </summary>
public sealed class Parameter
{
    /// <summary>A parameter by name. The @ or : in front is optional: each dialect writes its own.</summary>
    /// <param name="name">The parameter's name, such as since or @since.</param>
    [JsonConstructor]
    public Parameter(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var bare = name.TrimStart('@', ':', '$');
        if (!SqlNames.IsPlain(bare))
        {
            throw new ArgumentException($"A parameter's name has to be a plain name (letters, digits and _), not '{name}'.", nameof(name));
        }

        Name = bare;
    }

    /// <summary>The name, without an @ or : in front.</summary>
    [JsonPropertyName("parameter")]
    public string Name { get; }

    public override string ToString() => $"@{Name}";
}
