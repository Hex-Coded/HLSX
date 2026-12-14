using System.Text;
using System.Text.RegularExpressions;

namespace Hlsx.Language.ShaderLanguage;

internal static class HlsxSourceScanner
{
    internal static HlsxSourceSnapshot CreateSnapshot(string? source)
    {
        source ??= "";
        return new HlsxSourceSnapshot(source, ScanCore(source));
    }

    public static IReadOnlyList<HlsxSourceSegment> Scan(string? source) => CreateSnapshot(source).Segments;

    public static string MaskNonCode(string? source) => CreateSnapshot(source).CodeMask;

    public static string MaskComments(string? source) => CreateSnapshot(source).CommentMask;

    public static string RemoveComments(string? source) => CreateSnapshot(source).RemoveComments();

    public static bool IsExecutableRange(string? source, int start, int length) => CreateSnapshot(source).IsExecutableRange(start, length);

    public static bool IsCodePosition(string? source, int index) => CreateSnapshot(source).IsCodePosition(index);

    static IReadOnlyList<HlsxSourceSegment> ScanCore(string source)
    {
        if(source.Length == 0)
            return Array.Empty<HlsxSourceSegment>();

        List<HlsxSourceSegment> segments = [];
        int codeStart = 0;
        int index = 0;

        while(index < source.Length)
        {
            if(source[index] == 'R' && TryReadRawStringEnd(source, index, out int rawStringEnd))
            {
                AddSegment(segments, HlsxSourceSegmentKind.Code, codeStart, index);
                AddSegment(segments, HlsxSourceSegmentKind.StringLiteral, index, rawStringEnd);
                index = rawStringEnd;
                codeStart = rawStringEnd;
                continue;
            }

            if(source[index] == '#' && IsPreprocessorStart(source, index))
            {
                AddSegment(segments, HlsxSourceSegmentKind.Code, codeStart, index);
                int end = ReadPreprocessorEnd(source, index);
                AddSegment(segments, HlsxSourceSegmentKind.Preprocessor, index, end);
                index = end;
                codeStart = end;
                continue;
            }

            if(source[index] == '/' && index + 1 < source.Length && source[index + 1] == '/')
            {
                AddSegment(segments, HlsxSourceSegmentKind.Code, codeStart, index);
                int end = ReadLineCommentEnd(source, index);
                AddSegment(segments, HlsxSourceSegmentKind.LineComment, index, end);
                index = end;
                codeStart = end;
                continue;
            }

            if(source[index] == '/' && index + 1 < source.Length && source[index + 1] == '*')
            {
                AddSegment(segments, HlsxSourceSegmentKind.Code, codeStart, index);
                int end = ReadBlockCommentEnd(source, index);
                AddSegment(segments, HlsxSourceSegmentKind.BlockComment, index, end);
                index = end;
                codeStart = end;
                continue;
            }

            if(source[index] == '"')
            {
                AddSegment(segments, HlsxSourceSegmentKind.Code, codeStart, index);
                int end = ReadQuotedLiteralEnd(source, index, '"');
                AddSegment(segments, HlsxSourceSegmentKind.StringLiteral, index, end);
                index = end;
                codeStart = end;
                continue;
            }

            if(source[index] == '\'')
            {
                AddSegment(segments, HlsxSourceSegmentKind.Code, codeStart, index);
                int end = ReadQuotedLiteralEnd(source, index, '\'');
                AddSegment(segments, HlsxSourceSegmentKind.CharacterLiteral, index, end);
                index = end;
                codeStart = end;
                continue;
            }

            index++;
        }

        AddSegment(segments, HlsxSourceSegmentKind.Code, codeStart, source.Length);
        return segments.Count == 0 ? Array.Empty<HlsxSourceSegment>() : Array.AsReadOnly(segments.ToArray());
    }

    public static int FindFirstLineCommentIndex(string? source) => CreateSnapshot(source).FindFirstLineCommentIndex();

    public static string GetTrailingLineComment(string? source, int codeEnd) => CreateSnapshot(source).GetTrailingLineComment(codeEnd);

    public static bool TryGetTrailingLineComment(string? source, int codeEnd, out string comment, out int commentStart) => CreateSnapshot(source).TryGetTrailingLineComment(codeEnd, out comment, out commentStart);

    static void AddSegment(List<HlsxSourceSegment> segments, HlsxSourceSegmentKind kind, int start, int end)
    {
        if(end > start)
            segments.Add(new HlsxSourceSegment(kind, start, end - start));
    }

    static bool IsPreprocessorStart(string source, int index)
    {
        for(int i = index - 1; i >= 0 && source[i] != '\r' && source[i] != '\n'; i--)
            if(source[i] != ' ' && source[i] != '\t' && source[i] != '\f')
                return false;
        return true;
    }

    static int ReadPreprocessorEnd(string source, int start)
    {
        int index = start;
        while(index < source.Length)
        {
            int lineEnd = index;
            while(lineEnd < source.Length && source[lineEnd] != '\r' && source[lineEnd] != '\n')
                lineEnd++;

            int last = lineEnd - 1;
            while(last >= index && (source[last] == ' ' || source[last] == '\t'))
                last--;

            bool continued = last >= index && source[last] == '\\';
            index = lineEnd;
            if(index < source.Length && source[index] == '\r')
                index++;
            if(index < source.Length && source[index] == '\n')
                index++;
            if(!continued)
                return index;
        }

        return source.Length;
    }

    static int ReadLineCommentEnd(string source, int start)
    {
        int index = start + 2;
        while(index < source.Length && source[index] != '\r' && source[index] != '\n')
            index++;
        return index;
    }

    static int ReadBlockCommentEnd(string source, int start)
    {
        int index = start + 2;
        while(index + 1 < source.Length)
        {
            if(source[index] == '*' && source[index + 1] == '/')
                return index + 2;
            index++;
        }
        return source.Length;
    }

    static bool TryReadRawStringEnd(string source, int start, out int end)
    {
        end = start;
        if(start + 2 >= source.Length || source[start] != 'R' || source[start + 1] != '"')
            return false;

        int delimiterStart = start + 2;
        int openParen = delimiterStart;

        while(openParen < source.Length && source[openParen] != '(')
        {
            char character = source[openParen];
            if(character == '"' || character == ')' || char.IsWhiteSpace(character))
                return false;
            openParen++;
        }

        if(openParen >= source.Length)
            return false;

        int delimiterLength = openParen - delimiterStart;
        int index = openParen + 1;

        while(index < source.Length)
        {
            if(source[index] != ')')
            {
                index++;
                continue;
            }

            int delimiterCandidate = index + 1;
            int quoteCandidate = delimiterCandidate + delimiterLength;
            if(quoteCandidate >= source.Length || source[quoteCandidate] != '"')
            {
                index++;
                continue;
            }

            if(!source.AsSpan(delimiterCandidate, delimiterLength).SequenceEqual(source.AsSpan(delimiterStart, delimiterLength)))
            {
                index++;
                continue;
            }

            end = quoteCandidate + 1;
            return true;
        }

        end = source.Length;
        return true;
    }

    static int ReadQuotedLiteralEnd(string source, int start, char quote)
    {
        int index = start + 1;
        while(index < source.Length)
        {
            if(source[index] == '\\')
            {
                index += Math.Min(2, source.Length - index);
                continue;
            }
            if(source[index] == quote)
                return index + 1;
            index++;
        }
        return source.Length;
    }
}
