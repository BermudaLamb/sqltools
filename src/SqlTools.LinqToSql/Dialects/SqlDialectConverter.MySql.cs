using System.Globalization;
using MySqlStatementParser = SqlTools.Statements.MySql.StatementParser;

namespace SqlTools.Breakdowns.LinqToSql;

// MySQL's rules (#178). They're for 8.0 with its default SQL mode, where "text" is a string and || means OR. MariaDB
// shares them (#179), and SqlDialectConverter.MariaDb.cs has what it adds.
public static partial class SqlDialectConverter
{
    private sealed partial class Run
    {
        // The words an expression can follow, so one that starts there can be put in CONCAT(…).
        private static readonly HashSet<string> Leads = new(StringComparer.OrdinalIgnoreCase)
        {
            "SELECT", "DISTINCT", "ALL", "WHERE", "AND", "OR", "NOT", "ON", "HAVING", "BY", "CASE", "WHEN", "THEN", "ELSE",
            "LIKE", "ILIKE", "BETWEEN", "SET", "RETURNING",
        };

        // The words that go on with the value before them, so it can't be cut off there.
        private static readonly HashSet<string> Trails = new(StringComparer.OrdinalIgnoreCase)
        {
            "COLLATE", "OVER", "WITHIN", "FILTER", "AT",
        };

        private static readonly HashSet<string> Comparisons = ["=", "<>", "!=", "<", ">", "<=", ">="];

        // The other dialects' functions that MySQL has by another name, with the same arguments. MySQL's
        // LENGTH counts bytes, so theirs is CHAR_LENGTH.
        private static readonly Dictionary<string, string> MySqlNames = new(StringComparer.OrdinalIgnoreCase)
        {
            ["ISNULL"] = "IFNULL",
            ["NVL"] = "IFNULL",
            ["GETDATE"] = "NOW",
            ["SYSDATETIME"] = "NOW",
            ["CURRENT_TIMESTAMP"] = "NOW",
            ["GETUTCDATE"] = "UTC_TIMESTAMP",
            ["LEN"] = "CHAR_LENGTH",
            ["LENGTH"] = "CHAR_LENGTH",
            ["IIF"] = "IF",
            ["IFF"] = "IF",
            ["CHARINDEX"] = "LOCATE",
        };

        // The other dialects' functions that MySQL doesn't have, or has with another meaning.
        private static readonly HashSet<string> NotInMySql = new(StringComparer.OrdinalIgnoreCase)
        {
            "ARRAY_AGG", "CONVERT", "DATEDIFF", "DATENAME", "DATEPART", "DATE_TRUNC", "DECODE", "EOMONTH", "FORMAT", "GENERATE_SERIES",
            "LISTAGG", "NVL2", "SPLIT_PART", "STRING_AGG", "STRPOS", "TO_CHAR", "TO_DATE", "TO_NUMBER", "TRY_CAST", "TRY_CONVERT",
        };

        // MySQL's functions that the others don't have, or have with another meaning.
        private static readonly HashSet<string> OnlyInMySql = new(StringComparer.OrdinalIgnoreCase)
        {
            "CONVERT", "CURDATE", "CURTIME", "DATEDIFF", "DATE_ADD", "DATE_FORMAT", "DATE_SUB", "FIND_IN_SET", "FORMAT", "FROM_UNIXTIME",
            "GROUP_CONCAT", "IF", "LAST_INSERT_ID", "STR_TO_DATE", "SUBSTRING_INDEX", "TIMESTAMPADD", "TIMESTAMPDIFF", "UNIX_TIMESTAMP",
            "UTC_TIMESTAMP",
        };

        // How each $1 was written in MySQL or SQLite, and the numbers that SQLite's named parameters have.
        private readonly Dictionary<string, string> _asWritten = new(StringComparer.Ordinal);
        private readonly HashSet<int> _named = [];

        // ---- Text read before the rest, and written after it ----

        // MySQL's strings, comments, || and ? as the other dialects write them, before the rules that all of them share.
        private string ReadMySql(string sql)
        {
            var count = 0;
            string Placeholder()
            {
                // SQLite's ? is MySQL's, and the paging keeps their order. SQL Anywhere has ? too (#184).
                if (ToSqlite || ToSqlAnywhere) return MySqlQuery.Placeholder;

                count++;
                while (ToSqlServer && sql.Contains($"@p{count}", StringComparison.OrdinalIgnoreCase)) count++;
                var written = Target switch
                {
                    SqlDialect.SqlServer => $"@p{count}",
                    SqlDialect.Oracle => $":{count}",
                    _ => $"${count}",
                };

                // Snowflake and BigQuery (#181) have ? too: Placeholders puts it back.
                _asWritten[written] = MySqlQuery.Placeholder;
                if (to is not (SqlDialect.Snowflake or SqlDialect.BigQuery)) Change($"? → {written}");
                return written;
            }

            var source = new MySqlSource(Placeholder, Change, escapes: ReadsBackslashEscapes, mariaDb: FromMariaDb);
            var text = source.Read(sql);
            if (source.HasVersionComment)
            {
                Keep($"{Name(from)} runs what is in {(FromMariaDb ? "/*! … */ and /*M! … */" : "/*! … */")}, but it is only a comment in {Name(to)}. It is kept as written.");
            }

            return text;
        }

        // What can't wait for the rules token by token, for MySQL and SQLite: text joined with || or +, and comments
        // MySQL needs a space in.
        private string JoinText(string sql)
        {
            var comments = new List<int>();
            var tokens = SqlText.Tokens(sql, comments);
            var edits = new List<Edit>();
            foreach (var at in comments.Where(at => ToMySql && sql[at] == '-' && at + 2 < sql.Length && !char.IsWhiteSpace(sql[at + 2])))
            {
                edits.Add(new Edit(at + 2, at + 2, " "));
                Change($"--comment → -- comment, as {Name(to)} needs the space");
            }

            for (var i = 0; i < tokens.Count; i++)
            {
                if ((ToMySql && tokens[i].IsSymbol("||")) || (tokens[i].IsSymbol("+") && Source == SqlDialect.SqlServer))
                {
                    Concat(sql, tokens, i, edits);
                }
                else if (FromSqlite && ToMySql && tokens[i].Is("CONCAT") && i + 1 < tokens.Count && tokens[i + 1].IsSymbol("("))
                {
                    // The query's own, so this is before any || becomes one.
                    KeepNullConcat(sql, tokens, i);
                }
            }

            return Apply(sql, edits);
        }

        // $1, $2 … (or Oracle's :1, :2 …) as ?, which takes its values in order: so only when they come in that
        // order, once each, in the converted SQL. SQL Server's $1 is money, not a parameter. A SQLite number that a
        // named parameter has taken is passed over.
        private string Placeholders(string sql)
        {
            // The SQL is written for MySQL, BigQuery or Snowflake now, where \' doesn't end a string, so it's read with
            // its strings blanked the MySQL way: in 'it\'s' AND c = $1 the $1 is a parameter, not text (#181).
            var found = SqlText.Tokens(MySqlSource.Mask(sql)).Where(t => t.Kind == SqlTokenKind.Parameter && IsPositional(t.Value)).ToList();
            if (found.Count == 0 || Source == SqlDialect.SqlServer)
            {
                return sql;
            }

            var numbers = Enumerable.Range(1, found.Count + _named.Count).Where(n => !_named.Contains(n))
                .Select(n => n.ToString(CultureInfo.InvariantCulture));
            var inOrder = found.Select(t => t.Value[1..]).SequenceEqual(numbers.Take(found.Count));
            if (!inOrder && (ToMySql || ToBigQuery))
            {
                var names = string.Join(", ", found.Select(t => AsWritten(t.Value)).Distinct());
                Keep($"{Name(to)}'s ? takes its values in order, once each, and these aren't, so they are kept as written: {names}.");
                return Apply(sql, found.Select(t => new Edit(t.Start, t.End, AsWritten(t.Value))).ToList());
            }

            // Snowflake can also bind by number, as :2, and SQL Anywhere's Watcom SQL by name, as :p2 (#184).
            var byNumber = ToWatcom ? ":p" : ":";
            var edits = found.Select(t => new Edit(t.Start, t.End, inOrder ? "?" : byNumber + t.Value[1..])).ToList();
            foreach (var (token, edit) in found.Zip(edits))
            {
                var written = AsWritten(token.Value);
                if (written != edit.Text) Change($"{written} → {edit.Text}");
            }

            return Apply(sql, edits);
        }

        // A parameter as the SQL had it, before it was numbered as $1.
        private string AsWritten(string parameter) => _asWritten.GetValueOrDefault(parameter, parameter);

        private static bool IsPositional(string parameter) =>
            parameter.Length > 1 && parameter[0] is '$' or ':' && parameter[1..].All(char.IsDigit);

        // :name as MySQL's @name; null for one to leave as it is.
        private static string? UserVariable(string parameter) =>
            parameter[0] == ':' && !IsPositional(parameter) ? $"@{parameter[1..]}" : null;

        // ---- Names and text ----

        // BigQuery's backtick in a name has a \ before it, not another backtick (#181).
        private void MySqlQuote(SqlToken t, bool bracket, List<Edit> edits)
        {
            var backtick = ToBigQuery ? "\\`" : "``";
            edits.Add(new Edit(t.Start, t.End, $"`{t.Value.Replace("`", backtick, StringComparison.Ordinal)}`"));
            Change(bracket ? "[names] → `names`" : "\"names\" → `names`");
        }

        // A \ in a string is itself in standard SQL, and \\ in MySQL. Snowflake's is an escape already, and so is one
        // in PostgreSQL's E'…'.
        private void Backslashes(string sql, SqlToken t, SqlToken? previous, List<Edit> edits)
        {
            var text = sql[t.Start..t.End];
            var prefixed = previous is { Kind: SqlTokenKind.Word } word && word.End == t.Start;
            if (from == SqlDialect.Snowflake || prefixed || !text.Contains('\\', StringComparison.Ordinal))
            {
                return;
            }

            edits.Add(new Edit(t.Start, t.End, text.Replace("\\", "\\\\", StringComparison.Ordinal)));
            Change($"\\ in text → \\\\, as {Name(to)} reads \\ as an escape");
        }

        // ---- Joined text: a || b, and SQL Server's a + 'b', as CONCAT(a, b) ----

        // Puts the whole chain of values joined at tokens[op] in CONCAT(…), or joins it with || for SQLite, when it's
        // clear where the first starts and the last ends. Otherwise it does nothing, and KeepJoin says so.
        private void Concat(string sql, List<SqlToken> tokens, int op, List<Edit> edits)
        {
            var symbol = tokens[op].Value;
            if (TextChain(tokens, op) is not { } chain)
            {
                return;
            }

            var (start, joins, last) = chain;

            if (ToSqlite)
            {
                edits.AddRange(joins.Select(join => new Edit(tokens[join].Start, tokens[join].End, "||")));
                Change("+ → || to join text");
                return;
            }

            edits.Add(new Edit(tokens[start].Start, tokens[start].Start, "CONCAT("));
            edits.AddRange(joins.Select(join => Comma(sql, tokens, join)));
            edits.Add(new Edit(tokens[last].End, tokens[last].End, ")"));
            Change($"{symbol} → CONCAT() to join text");
        }

        // The chain of values joined at tokens[op], its first join: where the first value starts, each join, and where
        // the last ends. Null when one of them isn't text, or it isn't clear where the first starts or the last ends.
        private (int Start, List<int> Joins, int Last)? TextChain(List<SqlToken> tokens, int op)
        {
            var symbol = tokens[op].Value;
            var start = OperandStart(tokens, op - 1);
            if (start < 0 || !CanStart(tokens, start - 1))
            {
                return null;
            }

            var joins = new List<int>();
            var isText = symbol == "||" || IsText(tokens, start, op - 1);
            var last = op - 1;
            while (last + 1 < tokens.Count && tokens[last + 1].IsSymbol(symbol))
            {
                joins.Add(last + 1);
                var first = last + 2;
                last = OperandEnd(tokens, first);
                if (last < 0) return null;
                isText |= IsText(tokens, first, last);
            }

            return isText && CanEnd(tokens, last + 1) ? (start, joins, last) : null;
        }

        // Whether SQL Server's + at tokens[op] is one of a chain that joins text, as both are in a + b + 'x': SQL Server
        // works it out from the left, so a + b has to be text too, or + 'x' would fail (#223).
        private bool InTextChain(List<SqlToken> tokens, int op)
        {
            var first = op;
            while (OperandStart(tokens, first - 1) is var start && start > 1 && tokens[start - 1].IsSymbol("+")) first = start - 1;
            return TextChain(tokens, first) is { } chain && chain.Joins.Contains(op);
        }

        // A comma in place of the || or +, and of the space before it, unless a comment is there.
        private static Edit Comma(string sql, List<SqlToken> tokens, int join)
        {
            var (before, t) = (tokens[join - 1].End, tokens[join]);
            var start = string.IsNullOrWhiteSpace(sql[before..t.Start]) ? before : t.Start;
            var spaced = t.End < sql.Length && char.IsWhiteSpace(sql[t.End]);
            return new Edit(start, t.End, spaced ? "," : ", ");
        }

        // Where the value that ends at tokens[last] starts: a literal, a parameter, a dotted name, a call or
        // brackets. -1 for anything else, such as a CASE.
        private static int OperandStart(List<SqlToken> tokens, int last)
        {
            if (last < 0) return -1;
            if (IsLiteral(tokens[last])) return last;

            var start = last;
            if (tokens[last].IsSymbol(")"))
            {
                start = Open(tokens, last);
                if (start < 1 || !IsName(tokens[start - 1]) || Leads.Contains(tokens[start - 1].Value)) return start;
                start--;
            }
            else if (!IsName(tokens[last]) || tokens[last].Is("END"))
            {
                return -1;
            }

            while (start >= 2 && tokens[start - 1].IsSymbol(".") && IsName(tokens[start - 2])) start -= 2;
            return start;
        }

        // Where the value that starts at tokens[first] ends, as OperandStart reads them; -1 for anything else.
        private static int OperandEnd(List<SqlToken> tokens, int first)
        {
            if (first >= tokens.Count) return -1;
            if (IsLiteral(tokens[first])) return first;
            if (tokens[first].IsSymbol("(")) return Closing(tokens, first);
            if (!IsName(tokens[first]) || tokens[first].Is("CASE")) return -1;

            var end = first;
            while (end + 2 < tokens.Count && tokens[end + 1].IsSymbol(".") && IsName(tokens[end + 2])) end += 2;
            return end + 1 < tokens.Count && tokens[end + 1].IsSymbol("(") ? Closing(tokens, end + 1) : end;
        }

        // Whether a value that starts after tokens[before] is a whole expression, so not b in a * b + 'c'.
        private static bool CanStart(List<SqlToken> tokens, int before)
        {
            if (before < 0) return true;

            var t = tokens[before];
            return t.Kind switch
            {
                SqlTokenKind.Word => Leads.Contains(t.Value),
                SqlTokenKind.Number => before > 0 && tokens[before - 1].Is("TOP"),
                SqlTokenKind.Symbol when t.Value == ")" => Open(tokens, before) is > 0 and var open && tokens[open - 1].Is("TOP"),
                SqlTokenKind.Symbol => t.Value is "(" or "," || Comparisons.Contains(t.Value),
                _ => false,
            };
        }

        // Whether a value that ends before tokens[after] is a whole expression, so not b in 'a' + b * c.
        private static bool CanEnd(List<SqlToken> tokens, int after)
        {
            if (after >= tokens.Count) return true;

            var t = tokens[after];
            return t.Kind switch
            {
                SqlTokenKind.Word => !Trails.Contains(t.Value),
                SqlTokenKind.QuotedName => t.Start > tokens[after - 1].End, // an alias, not the [1] of an array
                SqlTokenKind.Symbol => t.Value is ")" or "," or ";" || Comparisons.Contains(t.Value),
                _ => false,
            };
        }

        // A value that makes SQL Server's + join text: a string, or brackets with one joined in them.
        private bool IsText(List<SqlToken> tokens, int first, int last)
        {
            if (first == last) return tokens[first].Kind == SqlTokenKind.String;
            if (!tokens[first].IsSymbol("(")) return false;

            var depth = 0;
            for (var i = first; i < last; i++)
            {
                depth += Depth(tokens[i]);
                if (depth == 1 && i > first && IsTextPlus(tokens[i], tokens[i - 1], tokens[i + 1])) return true;
            }

            return false;
        }

        private static bool IsLiteral(SqlToken t) => t.Kind is SqlTokenKind.String or SqlTokenKind.Number or SqlTokenKind.Parameter;

        private static bool IsName(SqlToken t) => t.Kind is SqlTokenKind.Word or SqlTokenKind.QuotedName;

        // The bracket that opens the one at tokens[close], or -1.
        private static int Open(List<SqlToken> tokens, int close)
        {
            var depth = 0;
            for (var i = close; i >= 0; i--)
            {
                depth += Depth(tokens[i]);
                if (depth == 0) return i;
            }

            return -1;
        }

        // The bracket that closes the one at tokens[open], or -1.
        private static int Closing(List<SqlToken> tokens, int open)
        {
            var close = SqlQueryModel.Close(tokens, open);
            return tokens[close].IsSymbol(")") ? close : -1;
        }

        private static int Depth(SqlToken t)
        {
            if (t.IsSymbol("(")) return 1;
            return t.IsSymbol(")") ? -1 : 0;
        }

        // A || or + that Concat left, because it isn't clear what it joins.
        private void KeepJoin(SqlToken t)
        {
            var means = t.Value == "+" ? $"adds numbers in {Name(to)}" : $"means OR in {Name(to)} by default";
            var use = ToSqlite ? "a || b" : "CONCAT(a, b)";
            Keep($"{t.Value} {means}, and it isn't clear here what it joins, so it is kept as written. {Name(to)} would use {use}.");
        }

        // ---- Words and functions ----

        // A word that MySQL has no form for, or that only MySQL has, kept as written with why. False for any other.
        private bool KeepMySqlWord(SqlToken t)
        {
            if (ToMySql && t.Value[0] == '#')
            {
                KeepTemporaryTable(t, $"# starts a comment in {Name(to)}");
                return true;
            }

            var word = t.Value.ToUpperInvariant();
            var keeps = word switch
            {
                // Oracle's INTERVAL '1' DAY is MySQL's too, and BigQuery's INTERVAL 1 DAY in DATE_ADD (#181).
                "INTERVAL" => from is not (SqlDialect.Oracle or SqlDialect.BigQuery) && !ToBigQuery,
                "ILIKE" or "QUALIFY" => ToMySql,
                "DIV" or "XOR" or "STRAIGHT_JOIN" => FromMySql,
                "REGEXP" or "RLIKE" => FromMySql && to != SqlDialect.Snowflake,
                _ => false,
            };
            if (keeps) Keep($"{word} has no direct {Name(to)} form, so it is kept as written.");
            return keeps;
        }

        private void KeepTemporaryTable(SqlToken t, string why) =>
            Keep($"{t.Value} is kept as written, but {why}. {Name(to)} would use CREATE TEMPORARY TABLE, with a name without #.");

        // To MySQL: a function it has by another name, DATEADD, or one it doesn't have. Returns where to go on, or
        // -1 for a function the others handle.
        private int ToMySqlFunction(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var name = tokens[i].Value;
            if (name.Equals("DATEADD", StringComparison.OrdinalIgnoreCase))
            {
                var close = SqlQueryModel.Close(tokens, i + 1);
                return DateAdd(sql, tokens, i, close, SqlText.Between(sql, tokens, i, close), edits);
            }

            if (MySqlNames.TryGetValue(name, out var mySql))
            {
                return RenameCall(tokens, i, mySql, edits);
            }

            return NotInMySql.Contains(name) ? KeepCall(sql, tokens, i) : -1;
        }

        // From MySQL: a function the others have by another name, or don't have. Returns where to go on, or -1 for
        // a function the others handle.
        private int FromMySqlFunction(string sql, List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var close = SqlQueryModel.Close(tokens, i + 1);
            var arguments = Arguments(tokens, i, close).Count;
            var name = tokens[i].Value.ToUpperInvariant();
            switch (name)
            {
                case "NOW" or "SYSDATE" or "CURRENT_TIMESTAMP":
                    return CurrentTime(sql, tokens, i, close, arguments, edits);
                case "CURDATE" when !ToSqlServer:
                    return NoBrackets(tokens, i, close, "CURRENT_DATE", edits);
                case "ISNULL" when arguments == 1:
                    Keep($"{SqlText.Between(sql, tokens, i, close)} asks whether it IS NULL in {Name(from)}, so it is kept as written. {Name(to)} would use value IS NULL.");
                    return i + 1;
                case "IF" or "DATE_ADD" or "DATE_SUB" when ToBigQuery:
                    // BigQuery has them, with the same arguments (#181).
                    return -1;
                case "IF" when ToSqlServer:
                    return RenameCall(tokens, i, "IIF", edits);
                case "IF" when to == SqlDialect.Snowflake:
                    return RenameCall(tokens, i, "IFF", edits);
                case "CHAR_LENGTH" or "CHARACTER_LENGTH" when to != SqlDialect.PostgreSql:
                    return RenameCall(tokens, i, ToSqlServer ? "LEN" : "LENGTH", edits);
                case "LENGTH":
                    return ByteLength(tokens, i, edits);
                case "CONCAT" when ToOracle && arguments > 2:
                    return KeepOracleConcat(sql, tokens, i, close);
                default:
                    return OnlyInMySql.Contains(name) ? KeepCall(sql, tokens, i) : -1;
            }
        }

        // The call's arguments: the first and last token of each.
        private static List<(int First, int Last)> Arguments(List<SqlToken> tokens, int i, int close) =>
            close <= i + 2 ? [] : SqlText.Split(tokens, i + 2, close - 1, t => t.IsSymbol(","));

        // MySQL's current time, which can be given how many digits of a second it has: NOW(3).
        private int CurrentTime(string sql, List<SqlToken> tokens, int i, int close, int arguments, List<Edit> edits)
        {
            if (arguments > 0 && to is SqlDialect.SqlServer or SqlDialect.BigQuery or SqlDialect.Redshift) return KeepCall(sql, tokens, i);
            if (arguments == 0 && ToOracle) return NoBrackets(tokens, i, close, "SYSTIMESTAMP", edits);

            var now = to switch
            {
                SqlDialect.SqlServer or SqlDialect.SapAse => "GETDATE",
                SqlDialect.PostgreSql when arguments == 0 => "NOW",
                _ => "CURRENT_TIMESTAMP",
            };
            return RenameCall(tokens, i, now, edits);
        }

        // MySQL's LENGTH, and SQLite's OCTET_LENGTH, counts bytes, where the others' counts characters.
        private int ByteLength(List<SqlToken> tokens, int i, List<Edit> edits)
        {
            var length = Target switch
            {
                SqlDialect.SqlServer => "DATALENGTH",
                SqlDialect.Oracle => "LENGTHB",
                SqlDialect.BigQuery => "BYTE_LENGTH",
                _ => "OCTET_LENGTH",
            };
            return RenameCall(tokens, i, length, edits);
        }

        // The call at tokens[i] by another name, unless it has it already; goes on with its arguments.
        private int RenameCall(List<SqlToken> tokens, int i, string name, List<Edit> edits)
        {
            var written = tokens[i].Value.ToUpperInvariant();
            if (written != name)
            {
                edits.Add(new Edit(tokens[i].Start, tokens[i].End, name));
                Change($"{written}() → {name}()");
            }

            return i + 1;
        }

        private int KeepOracleConcat(string sql, List<SqlToken> tokens, int i, int close)
        {
            Keep($"{SqlText.Between(sql, tokens, i, close)} is kept as written, but Oracle's CONCAT takes two arguments. Oracle would use a || b || c.");
            return i + 1;
        }

        private int KeepCall(string sql, List<SqlToken> tokens, int i)
        {
            Keep($"{SqlText.Between(sql, tokens, i, SqlQueryModel.Close(tokens, i + 1))} has no direct {Name(to)} form, so it is kept as written.");
            return i + 1;
        }

        // ---- Paging ----

        // To MySQL: LIMIT m OFFSET n. An offset with no limit needs one, so it gets the row count MySQL documents
        // for that. Returns where to go on.
        private int PagingToMySql(string sql, List<SqlToken> tokens, int i, PagingTail tail, List<Edit> edits)
        {
            if (IsExpression(tokens, tail))
            {
                return KeepPaging(sql, tokens, i, $"{Name(to)}'s LIMIT takes a number or a ?, not an expression.");
            }

            // MariaDB reads OFFSET … FETCH as it is (#179).
            if (ToMariaDb && IsOffsetFetch(tokens, i, tail))
            {
                CheckFetch(tail);
                return i + 1;
            }

            var offset = Bound(tail.Offset);
            var limit = Bound(tail.Limit) ?? (offset is null ? null : MySqlStatementParser.AllRows);
            var original = SqlText.Between(sql, tokens, i, tail.Last);

            // MySQL reads SQLite's LIMIT n, m as it is, with each ? in its place (#180).
            var text = FromSqlite && tail is { OffsetFirst: true, NoLimitCount: false } ? $"LIMIT {offset}, {limit}" : LimitText(limit, offset);
            if (!text.Equals(original, StringComparison.OrdinalIgnoreCase))
            {
                ReplacePaging(tokens, i, tail.Last, original, text, edits);
            }

            CheckLimit(limit);
            CheckLimit(offset);
            return tail.Last + 1;
        }

        private int KeepPaging(string sql, List<SqlToken> tokens, int i, string why)
        {
            var end = PagingEnd(tokens, i);
            Keep($"{SqlText.Between(sql, tokens, i, end)} is kept as written: {why}");
            return end + 1;
        }

        private static string? Bound(string? value) => value is null ? null : UserVariable(value) ?? value;

        // Whether a count or offset is more than the one token ReadPaging reads, as in OFFSET (@page - 1) * 10 ROWS.
        private static bool IsExpression(List<SqlToken> tokens, PagingTail tail)
        {
            var next = tail.Last + 1;
            return tail.Offset is "(" or "-" || tail.Limit == "("
                || (next < tokens.Count && tokens[next].Kind == SqlTokenKind.Symbol && tokens[next].Value is not (")" or ";"));
        }

        // The last token of the paging at tokens[i]: before a ; or the bracket that closes its query.
        private static int PagingEnd(List<SqlToken> tokens, int i)
        {
            var depth = 0;
            var at = i;
            while (at + 1 < tokens.Count && !(depth == 0 && (tokens[at + 1].IsSymbol(")") || tokens[at + 1].IsSymbol(";"))))
            {
                at++;
                depth += Depth(tokens[at]);
            }

            return at;
        }

        // MySQL's LIMIT can't read a user variable: SELECT … LIMIT @take is an error. Nor can MariaDB's OFFSET and FETCH.
        private void CheckLimit(string? count, string clause = "LIMIT")
        {
            if (count is null || count == "?" || count.All(char.IsDigit) || IsPositional(count))
            {
                return;
            }

            Keep($"{clause} is given {count}, but {Name(to)}'s takes only a number or a ?, so write the number in or bind it.");
        }
    }
}
