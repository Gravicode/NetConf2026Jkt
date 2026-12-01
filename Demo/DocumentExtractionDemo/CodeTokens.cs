namespace DemoShared;

/// <summary>Jenis token untuk pewarnaan kode.</summary>
public enum TokenKind { Plain, Keyword, Type, Method, String, Number, Comment }

/// <summary>
/// Tokenizer C# (plus sedikit Razor/HTML) yang sangat sederhana, cukup untuk mewarnai contoh kode di UI.
/// File ini sama persis di ketiga demo.
/// </summary>
public static class CodeTokens
{
    static readonly HashSet<string> Keywords =
    [
        "abstract", "and", "as", "async", "await", "base", "bool", "break", "case", "catch", "class", "const", "continue",
        "decimal", "default", "do", "double", "else", "enum", "false", "finally", "float", "for", "foreach", "get", "if",
        "in", "init", "int", "interface", "internal", "is", "long", "namespace", "new", "not", "null", "object", "or",
        "out", "override", "params", "partial", "private", "protected", "public", "readonly", "record", "ref", "required",
        "return", "sealed", "set", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof",
        "using", "var", "void", "when", "while", "with", "yield", "nameof", "char", "byte", "event", "virtual",
        // Razor
        "@code", "@page", "@inject", "@implements", "@rendermode", "@using", "@if", "@else", "@foreach", "@onclick",
    ];

    public static IEnumerable<(string Text, TokenKind Kind)> Tokenize(string code)
    {
        int i = 0, n = code.Length;
        while (i < n)
        {
            char c = code[i];
            int start = i;

            // Komentar baris & blok (termasuk komentar Razor @* *@)
            if (c == '/' && i + 1 < n && code[i + 1] == '/')
            {
                while (i < n && code[i] != '\n') i++;
                yield return (code[start..i], TokenKind.Comment);
                continue;
            }
            if ((c == '/' || c == '@') && i + 1 < n && code[i + 1] == '*')
            {
                string end = c == '/' ? "*/" : "*@";
                int close = code.IndexOf(end, i + 2, StringComparison.Ordinal);
                i = close < 0 ? n : close + 2;
                yield return (code[start..i], TokenKind.Comment);
                continue;
            }

            // String: raw ("""), interpolasi ($), verbatim (@)
            if (c == '"' || ((c == '$' || c == '@') && LooksLikeString(code, i)))
            {
                while (i < n && (code[i] == '$' || code[i] == '@')) i++;
                bool verbatim = code.AsSpan(start, i - start).Contains('@');
                if (code.AsSpan(i).StartsWith("\"\"\""))
                {
                    int close = code.IndexOf("\"\"\"", i + 3, StringComparison.Ordinal);
                    i = close < 0 ? n : close + 3;
                    while (i < n && code[i] == '"') i++;
                }
                else
                {
                    i++; // tanda kutip pembuka
                    while (i < n)
                    {
                        if (!verbatim && code[i] == '\\') { i += 2; continue; }
                        if (code[i] == '"')
                        {
                            if (verbatim && i + 1 < n && code[i + 1] == '"') { i += 2; continue; }
                            i++;
                            break;
                        }
                        if (code[i] == '\n' && !verbatim) break;
                        i++;
                    }
                }
                yield return (code[start..Math.Min(i, n)], TokenKind.String);
                continue;
            }

            // Karakter: 'a', '\n'
            if (c == '\'' && i + 2 < n && (code[i + 2] == '\'' || (code[i + 1] == '\\' && i + 3 < n && code[i + 3] == '\'')))
            {
                i += code[i + 1] == '\\' ? 4 : 3;
                yield return (code[start..i], TokenKind.String);
                continue;
            }

            // Angka
            if (char.IsDigit(c))
            {
                while (i < n && (char.IsLetterOrDigit(code[i]) || code[i] == '_' || (code[i] == '.' && i + 1 < n && char.IsDigit(code[i + 1])))) i++;
                yield return (code[start..i], TokenKind.Number);
                continue;
            }

            // Tag Razor/HTML: <Nama atau </Nama
            if (c == '<' && i + 1 < n && (char.IsLetter(code[i + 1]) || code[i + 1] == '/') && IsMarkupTag(code, i))
            {
                i += code[i + 1] == '/' ? 2 : 1;
                yield return (code[start..i], TokenKind.Plain);
                int nameStart = i;
                while (i < n && (char.IsLetterOrDigit(code[i]) || code[i] == '-' || code[i] == '.')) i++;
                yield return (code[nameStart..i], TokenKind.Type);
                continue;
            }

            // Identifier / keyword
            if (char.IsLetter(c) || c == '_' || (c == '@' && i + 1 < n && char.IsLetter(code[i + 1])))
            {
                i++;
                while (i < n && (char.IsLetterOrDigit(code[i]) || code[i] == '_')) i++;
                string word = code[start..i];
                int j = i;
                while (j < n && code[j] == ' ') j++;
                TokenKind kind =
                    Keywords.Contains(word) ? TokenKind.Keyword
                    : j < n && (code[j] == '(' || (code[j] == '<' && IsGenericCall(code, j))) ? TokenKind.Method
                    : char.IsUpper(word.TrimStart('@')[0]) ? TokenKind.Type
                    : TokenKind.Plain;
                yield return (word, kind);
                continue;
            }

            // Sisanya: spasi & tanda baca, digabung sampai ketemu token lain
            i++;
            while (i < n && !char.IsLetterOrDigit(code[i]) && code[i] is not ('"' or '\'' or '/' or '@' or '$' or '_' or '<')) i++;
            yield return (code[start..i], TokenKind.Plain);
        }
    }

    static bool LooksLikeString(string code, int i)
    {
        while (i < code.Length && (code[i] == '$' || code[i] == '@')) i++;
        return i < code.Length && code[i] == '"';
    }

    // "<Tag" dianggap markup bila sebelumnya bukan identifier (membedakan dari generic List<T> atau perbandingan a < b)
    static bool IsMarkupTag(string code, int i)
    {
        int k = i - 1;
        while (k >= 0 && code[k] == ' ') k--;
        return k < 0 || code[k] is '\n' or '>' or '(' or '{' or ';' or '}' or '"';
    }

    static bool IsGenericCall(string code, int lt)
    {
        int close = code.IndexOf('>', lt);
        return close > 0 && close + 1 < code.Length && code[close + 1] == '(' && !code.AsSpan(lt, close - lt).Contains('\n');
    }
}
