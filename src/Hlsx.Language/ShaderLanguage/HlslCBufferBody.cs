using System.Text.RegularExpressions;

namespace Hlsx.Language.ShaderLanguage;

public readonly struct HlslCBufferBody
{
    public readonly string Name;
    public readonly int? RegisterIndex;
    public readonly string Body;
    public readonly int BodyStart;
    public readonly int BodyEnd;

    public HlslCBufferBody(string name, int? registerIndex, string body, int bodyStart, int bodyEnd)
    {
        Name = name;
        RegisterIndex = registerIndex;
        Body = body;
        BodyStart = bodyStart;
        BodyEnd = bodyEnd;
    }
}

public readonly struct HlslCBufferDeclaration
{
    public readonly string Type;
    public readonly string Name;
    public readonly string? Initializer;
    public readonly string Comment;
    public readonly string Statement;
    public readonly string OriginalLine;
    public readonly int StatementStart;
    public readonly int NameStart;
    public readonly int CommentStart;

    public HlslCBufferDeclaration(string type, string name, string? initializer, string comment, string statement, string originalLine, int statementStart = -1, int nameStart = -1, int commentStart = -1)
    {
        Type = type;
        Name = name;
        Initializer = initializer;
        Comment = comment;
        Statement = statement;
        OriginalLine = originalLine;
        StatementStart = statementStart;
        NameStart = nameStart;
        CommentStart = commentStart;
    }

    public bool HasInitializer => !string.IsNullOrWhiteSpace(Initializer);
}

public static class HlslCBufferReader
{
    static readonly Regex CBufferRegex = new(@"\bcbuffer\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*(?::\s*register\s*\(\s*b\s*(?<register>\d+)" + HlsxRegisterSyntax.OptionalSpacePattern + @"\s*\))?\s*\{", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);

    public static bool TryFindCBufferByRegister(string? hlsl, int registerIndex, out HlslCBufferBody body)
    {
        body = default;
        if(string.IsNullOrWhiteSpace(hlsl))
            return false;
        return TryFindCBufferByRegister(HlsxSourceScanner.CreateSnapshot(hlsl), registerIndex, out body);
    }

    internal static bool TryFindCBufferByRegister(HlsxSourceSnapshot snapshot, int registerIndex, out HlslCBufferBody body)
    {
        body = default;
        string codeOnly = snapshot.CodeMask;
        MatchCollection matches = CBufferRegex.Matches(codeOnly);
        for(int i = 0; i < matches.Count; i++)
        {
            Match match = matches[i];
            if(!snapshot.IsExecutableRange(match.Index, match.Length))
                continue;
            if(!match.Groups["register"].Success || !HlsxRegisterSyntax.IsDefaultSpace(match))
                continue;
            if(!int.TryParse(match.Groups["register"].Value, out int parsedRegister) || parsedRegister != registerIndex)
                continue;
            if(TryBuildBody(snapshot, match, out body))
                return true;
        }
        return false;
    }

    public static bool TryFindCBufferByName(string? hlsl, string cbufferName, out HlslCBufferBody body)
    {
        body = default;
        if(string.IsNullOrWhiteSpace(hlsl) || string.IsNullOrWhiteSpace(cbufferName))
            return false;
        return TryFindCBufferByName(HlsxSourceScanner.CreateSnapshot(hlsl), cbufferName, out body);
    }

    internal static bool TryFindCBufferByName(HlsxSourceSnapshot snapshot, string cbufferName, out HlslCBufferBody body)
    {
        body = default;
        if(string.IsNullOrWhiteSpace(cbufferName))
            return false;
        string codeOnly = snapshot.CodeMask;
        MatchCollection matches = CBufferRegex.Matches(codeOnly);
        for(int i = 0; i < matches.Count; i++)
        {
            Match match = matches[i];
            if(!snapshot.IsExecutableRange(match.Index, match.Length))
                continue;
            if(!string.Equals(match.Groups["name"].Value, cbufferName, StringComparison.Ordinal))
                continue;
            if(TryBuildBody(snapshot, match, out body))
                return true;
        }
        return false;
    }

    public static List<HlslCBufferDeclaration> ReadDeclarations(string? cbufferBody) => ReadDeclarations(cbufferBody, sourceOffset: 0);

    public static List<HlslCBufferDeclaration> ReadDeclarations(HlslCBufferBody body) => ReadDeclarations(body.Body, body.BodyStart);

    static List<HlslCBufferDeclaration> ReadDeclarations(string? cbufferBody, int sourceOffset)
    {
        List<HlslCBufferDeclaration> result = [];
        if(string.IsNullOrWhiteSpace(cbufferBody))
            return result;

        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(cbufferBody);
        string codeOnly = snapshot.CodeMask;
        int statementStart = 0;

        for(int i = 0; i < codeOnly.Length; i++)
        {
            if(codeOnly[i] != ';')
                continue;

            string rawStatement = codeOnly.Substring(statementStart, i - statementStart);
            int leadingWhitespace = CountLeadingWhitespace(rawStatement);
            string statement = rawStatement.Trim();
            bool hasComment = snapshot.TryGetTrailingLineComment(i + 1, out string comment, out int relativeCommentStart);
            string originalLine = GetLine(cbufferBody, i);

            if(TryParseDeclarationStatement(statement, comment, originalLine, out HlslCBufferDeclaration parsed))
            {
                // The executable mask determines declaration boundaries, but it deliberately
                // erases literal contents. Restore only string declarations from the
                // original source, preserving quotes and embedded punctuation.
                if(string.Equals(parsed.Type, HlsxConventions.Types.String, StringComparison.OrdinalIgnoreCase))
                {
                    char[] restored = rawStatement.ToCharArray();
                    foreach(HlsxSourceSegment segment in snapshot.Segments)
                    {
                        if(segment.End <= statementStart)
                            continue;
                        if(segment.Start >= i)
                            break;
                        if((segment.Kind is HlsxSourceSegmentKind.StringLiteral or HlsxSourceSegmentKind.CharacterLiteral) && segment.Start >= statementStart && segment.End <= i)
                            snapshot.Source.CopyTo(segment.Start, restored, segment.Start - statementStart, segment.Length);
                    }
                    string literalStatement = new string(restored).Trim();
                    if(!TryParseDeclarationStatement(literalStatement, comment, originalLine, out parsed))
                    {
                        statementStart = i + 1;
                        continue;
                    }
                    statement = literalStatement;
                }
                int absoluteStatementStart = sourceOffset + statementStart + leadingWhitespace;
                int nameOffset = statement.IndexOf(parsed.Name, parsed.Type.Length, StringComparison.Ordinal);
                int absoluteNameStart = nameOffset < 0 ? -1 : absoluteStatementStart + nameOffset;
                int absoluteCommentStart = hasComment ? sourceOffset + relativeCommentStart : -1;
                result.Add(new HlslCBufferDeclaration(parsed.Type, parsed.Name, parsed.Initializer, parsed.Comment, parsed.Statement, parsed.OriginalLine, absoluteStatementStart, absoluteNameStart, absoluteCommentStart));
            }

            statementStart = i + 1;
        }

        return result;
    }

    public static bool TryParseDeclarationStatement(string statement, string comment, string originalLine, out HlslCBufferDeclaration declaration)
    {
        declaration = default;
        if(string.IsNullOrWhiteSpace(statement))
            return false;
        SplitAssignment(statement.Trim(), out string left, out string? initializer);
        int colon = left.IndexOf(':');
        if(colon >= 0)
            left = left[..colon].Trim();
        string[] parts = left.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        if(parts.Length < 2)
            return false;
        string type = parts[0].Trim();
        string name = StripArraySuffix(parts[1].Trim()).Trim('*', '&', ',');
        if(string.IsNullOrWhiteSpace(type) || string.IsNullOrWhiteSpace(name))
            return false;
        declaration = new HlslCBufferDeclaration(type, name, initializer, comment, statement.Trim(), originalLine);
        return true;
    }

    static bool TryBuildBody(HlsxSourceSnapshot snapshot, Match match, out HlslCBufferBody body)
    {
        body = default;
        string codeOnly = snapshot.CodeMask;
        int openBrace = codeOnly.IndexOf('{', match.Index);
        if(openBrace < 0)
            return false;
        int closeBrace = snapshot.FindMatchingBrace(openBrace);
        if(closeBrace < 0)
            return false;
        int? registerIndex = null;
        if(match.Groups["register"].Success && int.TryParse(match.Groups["register"].Value, out int parsedRegister))
            registerIndex = parsedRegister;
        int bodyStart = openBrace + 1;
        body = new HlslCBufferBody(match.Groups["name"].Value, registerIndex, snapshot.Source[bodyStart..closeBrace], bodyStart, closeBrace);
        return true;
    }

    static int CountLeadingWhitespace(string value)
    {
        int count = 0;
        while(count < value.Length && char.IsWhiteSpace(value[count]))
            count++;
        return count;
    }

    static string GetLine(string source, int index)
    {
        int start = source.LastIndexOf('\n', Math.Max(0, index - 1));
        start = start < 0 ? 0 : start + 1;
        int end = source.IndexOf('\n', index);
        if(end < 0)
            end = source.Length;
        if(end > start && source[end - 1] == '\r')
            end--;
        return source.Substring(start, end - start);
    }

    static void SplitAssignment(string statement, out string left, out string? initializer)
    {
        int equals = statement.IndexOf('=');
        if(equals < 0)
        {
            left = statement.Trim();
            initializer = null;
            return;
        }
        left = statement[..equals].Trim();
        initializer = statement[(equals + 1)..].Trim();
        if(string.IsNullOrWhiteSpace(initializer))
            initializer = null;
    }

    static string StripArraySuffix(string name)
    {
        int bracket = name.IndexOf('[');
        return bracket >= 0 ? name[..bracket] : name;
    }
}
