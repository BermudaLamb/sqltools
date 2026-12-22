namespace SqlTools.Statements.Redshift;

/// <summary>
/// The authorization and the options at the end of a COPY or an UNLOAD (#182), such as
/// <c>IAM_ROLE 'arn:aws:iam::123:role/r' FORMAT AS CSV IGNOREHEADER 1</c>. Each starts with one of the command's own
/// words and runs to the next; the commas between them are left out. A word after AS or FORMAT is an argument, as
/// CSV is in <c>FORMAT AS CSV</c>.
/// </summary>
internal sealed class CommandOptions
{
    /// <summary>The words that say how Redshift reaches S3, which COPY and UNLOAD share.</summary>
    internal static readonly string[] AuthorizationWords =
        ["IAM_ROLE", "CREDENTIALS", "ACCESS_KEY_ID", "SECRET_ACCESS_KEY", "SESSION_TOKEN", "WITH"];

    /// <summary>The words that start COPY's options.</summary>
    internal static readonly string[] CopyWords =
    [
        "FORMAT", "CSV", "JSON", "AVRO", "PARQUET", "ORC", "SHAPEFILE", "FIXEDWIDTH", "DELIMITER", "QUOTE", "ESCAPE",
        "REMOVEQUOTES", "NULL", "EMPTYASNULL", "BLANKSASNULL", "ACCEPTANYDATE", "ACCEPTINVCHARS", "DATEFORMAT",
        "TIMEFORMAT", "IGNOREHEADER", "IGNOREBLANKLINES", "FILLRECORD", "TRIMBLANKS", "TRUNCATECOLUMNS", "ROUNDEC",
        "EXPLICIT_IDS", "ENCODING", "MAXERROR", "NOLOAD", "COMPUPDATE", "STATUPDATE", "COMPROWS", "GZIP", "LZOP",
        "BZIP2", "ZSTD", "MANIFEST", "ENCRYPTED", "MASTER_SYMMETRIC_KEY", "REGION", "SSH", "READRATIO",
        "SERIALIZETOJSON", "SIMPLIFY",
    ];

    /// <summary>The words that start UNLOAD's options.</summary>
    internal static readonly string[] UnloadWords =
    [
        "FORMAT", "CSV", "JSON", "PARQUET", "PARTITION", "MANIFEST", "HEADER", "DELIMITER", "FIXEDWIDTH", "ENCRYPTED",
        "KMS_KEY_ID", "MASTER_SYMMETRIC_KEY", "BZIP2", "GZIP", "ZSTD", "ADDQUOTES", "NULL", "ESCAPE",
        "ALLOWOVERWRITE", "CLEANPATH", "PARALLEL", "MAXFILESIZE", "ROWGROUPSIZE", "REGION", "EXTENSION",
    ];

    private CommandOptions()
    {
    }

    /// <summary>The authorization's parts, such as <c>IAM_ROLE 'arn'</c>, each with its comments.</summary>
    internal List<string> Authorization { get; } = [];

    /// <summary>The options, such as <c>FORMAT AS CSV</c>, each with its comments.</summary>
    internal List<string> Options { get; } = [];

    /// <summary>
    /// Reads the authorization and options in <paramref name="sql"/> from the token at <paramref name="at"/>, which
    /// isn't the first, to the end; null when there's anything before the first option word.
    /// </summary>
    internal static CommandOptions? Read(string sql, List<RedshiftToken> tokens, int at, string[] optionWords)
    {
        var options = new CommandOptions();
        var starts = new List<int>();
        for (var k = at; k < tokens.Count; k++)
        {
            if (IsStart(tokens, k, at, optionWords)) starts.Add(k);
        }

        if (starts.Count == 0 || starts[0] != at) return starts.Count == 0 && at == tokens.Count ? options : null;

        // The comments before an option are its own.
        for (var s = 0; s < starts.Count; s++)
        {
            var start = tokens[starts[s] - 1].End;
            var end = s + 1 < starts.Count ? tokens[starts[s + 1] - 1].End : sql.Length;
            var text = sql[start..end].Trim();
            var isAuthorization = tokens[starts[s]].IsAny(AuthorizationWords);
            (isAuthorization ? options.Authorization : options.Options).Add(text);
        }

        return options;
    }

    // Whether the token at k starts an option: one of its words, outside brackets, that isn't an argument. WITH starts
    // WITH CREDENTIALS, so that CREDENTIALS doesn't start another.
    private static bool IsStart(List<RedshiftToken> tokens, int k, int at, string[] optionWords)
    {
        var token = tokens[k];
        if (token.Depth > 0 || (!token.IsAny(optionWords) && !token.IsAny(AuthorizationWords))) return false;
        if (token.Is("WITH")) return k + 1 < tokens.Count && tokens[k + 1].Is("CREDENTIALS");
        if (k == at) return true;

        var previous = tokens[k - 1];
        return !previous.IsAny("AS", "FORMAT") && !(token.Is("CREDENTIALS") && previous.Is("WITH"));
    }
}
