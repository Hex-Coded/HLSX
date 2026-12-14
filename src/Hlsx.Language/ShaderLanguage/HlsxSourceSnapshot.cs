using System.Text;

namespace Hlsx.Language.ShaderLanguage;

internal sealed class HlsxSourceSnapshot
{
    readonly IReadOnlyList<HlsxSourceSegment> segments;
    string? codeMask;
    string? commentMask;
    bool[]? topLevelPositions;

    internal HlsxSourceSnapshot(string source, IReadOnlyList<HlsxSourceSegment> segments)
    {
        Source = source ?? throw new ArgumentNullException(nameof(source));
        this.segments = segments ?? throw new ArgumentNullException(nameof(segments));
    }

    internal string Source { get; }
    internal IReadOnlyList<HlsxSourceSegment> Segments => segments;
    internal string CodeMask => codeMask ??= MaskSegments(static kind => kind != HlsxSourceSegmentKind.Code);
    internal string CommentMask => commentMask ??= MaskSegments(static kind => kind is HlsxSourceSegmentKind.LineComment or HlsxSourceSegmentKind.BlockComment);

    internal bool IsExecutableRange(int start, int length)
    {
        if(start < 0 || length <= 0 || start + length > Source.Length)
            return false;
        return IsExecutableRange(segments, start, length);
    }

    internal bool ContainsCode(int start, int length)
    {
        if(start < 0 || length <= 0 || start + length > Source.Length)
            return false;
        return ContainsCode(segments, start, length);
    }

    internal static bool IsExecutableRange(IReadOnlyList<HlsxSourceSegment> segments, int start, int length)
    {
        if(segments == null || start < 0 || length <= 0)
            return false;
        int end = start + length;
        bool containsCode = false;

        for(int i = 0; i < segments.Count; i++)
        {
            HlsxSourceSegment segment = segments[i];
            if(segment.End <= start)
                continue;
            if(segment.Start >= end)
                break;
            if(segment.Kind is HlsxSourceSegmentKind.StringLiteral or HlsxSourceSegmentKind.CharacterLiteral or HlsxSourceSegmentKind.Preprocessor)
                return false;
            if(segment.Kind == HlsxSourceSegmentKind.Code)
                containsCode = true;
        }

        return containsCode;
    }

    internal static bool ContainsCode(IReadOnlyList<HlsxSourceSegment> segments, int start, int length)
    {
        if(segments == null || start < 0 || length <= 0)
            return false;
        int end = start + length;
        for(int i = 0; i < segments.Count; i++)
        {
            HlsxSourceSegment segment = segments[i];
            if(segment.End <= start)
                continue;
            if(segment.Start >= end)
                break;
            if(segment.Kind == HlsxSourceSegmentKind.Code)
                return true;
        }
        return false;
    }

    internal bool IsCodePosition(int index)
    {
        if(index < 0 || index >= Source.Length)
            return false;

        for(int i = 0; i < segments.Count; i++)
        {
            HlsxSourceSegment segment = segments[i];
            if(index < segment.Start)
                return false;
            if(index < segment.End)
                return segment.Kind == HlsxSourceSegmentKind.Code;
        }

        return false;
    }

    internal bool IsTopLevelPosition(int index)
    {
        if(index < 0 || index > Source.Length)
            return false;
        return (topLevelPositions ??= BuildTopLevelPositions())[index];
    }

    internal int FindNextNonWhitespace(int start)
    {
        string codeMask = CodeMask;
        for(int i = Math.Max(0, start); i < codeMask.Length; i++)
            if(!char.IsWhiteSpace(codeMask[i]))
                return i;
        return -1;
    }

    internal int FindMatchingBrace(int openBrace) => HlsxTextStructure.FindMatchingForward(CodeMask, openBrace, '{', '}');

    internal string GetTrailingLineComment(int codeEnd) => TryGetTrailingLineComment(codeEnd, out string comment, out _) ? comment : "";

    internal bool TryGetTrailingLineComment(int codeEnd, out string comment, out int commentStart)
    {
        comment = "";
        commentStart = -1;
        if(codeEnd < 0 || codeEnd > Source.Length)
            return false;

        int index = codeEnd;
        while(index < Source.Length && (Source[index] == ' ' || Source[index] == '\t'))
            index++;

        for(int i = 0; i < segments.Count; i++)
        {
            HlsxSourceSegment segment = segments[i];
            if(segment.End <= index)
                continue;
            if(segment.Start != index || segment.Kind != HlsxSourceSegmentKind.LineComment)
                return false;
            commentStart = index;
            comment = Source.Substring(segment.Start, segment.Length);
            return true;
        }
        return false;
    }

    internal int FindFirstLineCommentIndex()
    {
        for(int i = 0; i < segments.Count; i++)
            if(segments[i].Kind == HlsxSourceSegmentKind.LineComment)
                return segments[i].Start;
        return -1;
    }

    internal int FindFirstLineCommentIndex(int start, int length)
    {
        if(start < 0 || length < 0 || start + length > Source.Length)
            return -1;
        int end = start + length;
        for(int i = 0; i < segments.Count; i++)
        {
            HlsxSourceSegment segment = segments[i];
            if(segment.End <= start)
                continue;
            if(segment.Start >= end)
                break;
            if(segment.Start < start)
                continue;
            if(segment.Kind == HlsxSourceSegmentKind.LineComment)
                return segment.Start;
        }
        return -1;
    }

    internal string RemoveComments()
    {
        if(Source.Length == 0)
            return Source;

        StringBuilder result = new(Source.Length);
        for(int i = 0; i < segments.Count; i++)
        {
            HlsxSourceSegment segment = segments[i];
            if(segment.Kind is HlsxSourceSegmentKind.LineComment or HlsxSourceSegmentKind.BlockComment)
            {
                AppendCommentWhitespace(result, segment);
                continue;
            }

            _ = result.Append(Source, segment.Start, segment.Length);
        }

        return result.ToString();
    }

    bool[] BuildTopLevelPositions()
    {
        string codeMask = CodeMask;
        bool[] result = new bool[codeMask.Length + 1];
        int braceDepth = 0;
        int parenthesisDepth = 0;
        int bracketDepth = 0;
        for(int i = 0; i < codeMask.Length; i++)
        {
            result[i] = braceDepth == 0 && parenthesisDepth == 0 && bracketDepth == 0;
            switch(codeMask[i])
            {
                case '{': braceDepth++; break;
                case '}': if(braceDepth > 0) braceDepth--; break;
                case '(': parenthesisDepth++; break;
                case ')': if(parenthesisDepth > 0) parenthesisDepth--; break;
                case '[': bracketDepth++; break;
                case ']': if(bracketDepth > 0) bracketDepth--; break;
            }
        }
        result[codeMask.Length] = braceDepth == 0 && parenthesisDepth == 0 && bracketDepth == 0;
        return result;
    }

    string MaskSegments(Func<HlsxSourceSegmentKind, bool> shouldMask)
    {
        if(Source.Length == 0)
            return Source;

        char[] result = Source.ToCharArray();
        for(int i = 0; i < segments.Count; i++)
        {
            HlsxSourceSegment segment = segments[i];
            if(!shouldMask(segment.Kind))
                continue;
            for(int p = segment.Start; p < segment.End; p++)
                if(result[p] != '\r' && result[p] != '\n')
                    result[p] = ' ';
        }
        return new string(result);
    }

    void AppendCommentWhitespace(StringBuilder result, HlsxSourceSegment segment)
    {
        bool wroteSeparator = false;
        for(int i = segment.Start; i < segment.End; i++)
        {
            char character = Source[i];
            if(character is '\r' or '\n')
            {
                _ = result.Append(character);
                wroteSeparator = true;
            }
        }
        if(!wroteSeparator)
            _ = result.Append(' ');
    }
}
