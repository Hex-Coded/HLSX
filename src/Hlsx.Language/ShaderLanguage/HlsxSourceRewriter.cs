using System.Text;
using System.Text.RegularExpressions;

namespace Hlsx.Language.ShaderLanguage;

internal static class HlsxSourceRewriter
{
    public static string RewriteCode(string? source, Func<string, string> rewriteCode)
    {
        source ??= "";
        if(source.Length == 0)
            return source;
        if(rewriteCode == null)
            throw new ArgumentNullException(nameof(rewriteCode));

        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        StringBuilder result = new(source.Length);

        for(int i = 0; i < snapshot.Segments.Count; i++)
        {
            HlsxSourceSegment segment = snapshot.Segments[i];
            string text = source.Substring(segment.Start, segment.Length);
            _ = result.Append(segment.Kind == HlsxSourceSegmentKind.Code ? rewriteCode(text) : text);
        }

        return result.ToString();
    }

    public static string ReplaceCodeMatches(string? source, Regex pattern, MatchEvaluator evaluator)
    {
        return ReplaceCodeMatches(source, pattern, evaluator, shouldReplace: null);
    }

    public static string ReplaceCodeMatches(string? source, Regex pattern, MatchEvaluator evaluator, Predicate<Match>? shouldReplace)
    {
        source ??= "";
        if(source.Length == 0)
            return source;
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        return ReplaceCodeMatches(snapshot, snapshot.CodeMask, pattern, evaluator, shouldReplace);
    }

    internal static string ReplaceCodeMatches(HlsxSourceSnapshot snapshot, Regex pattern, MatchEvaluator evaluator)
    {
        return ReplaceCodeMatches(snapshot, pattern, evaluator, shouldReplace: null);
    }

    internal static string ReplaceCodeMatches(HlsxSourceSnapshot snapshot, Regex pattern, MatchEvaluator evaluator, Predicate<Match>? shouldReplace)
    {
        if(snapshot == null)
            throw new ArgumentNullException(nameof(snapshot));
        return ReplaceCodeMatches(snapshot, snapshot.CodeMask, pattern, evaluator, shouldReplace);
    }

    public static string ReplaceCodeMatches(string source, string codeMask, Regex pattern, MatchEvaluator evaluator)
    {
        return ReplaceCodeMatches(source, codeMask, pattern, evaluator, shouldReplace: null);
    }

    public static string ReplaceCodeMatches(string source, string codeMask, Regex pattern, MatchEvaluator evaluator, Predicate<Match>? shouldReplace)
    {
        if(source == null)
            throw new ArgumentNullException(nameof(source));
        if(codeMask == null)
            throw new ArgumentNullException(nameof(codeMask));
        if(source.Length != codeMask.Length)
            throw new ArgumentException("The code mask must have the same length as the source.", nameof(codeMask));
        if(pattern == null)
            throw new ArgumentNullException(nameof(pattern));
        if(evaluator == null)
            throw new ArgumentNullException(nameof(evaluator));

        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        return ReplaceCodeMatches(snapshot, codeMask, pattern, evaluator, shouldReplace);
    }

    static string ReplaceCodeMatches(HlsxSourceSnapshot snapshot, string codeMask, Regex pattern, MatchEvaluator evaluator, Predicate<Match>? shouldReplace)
    {
        string source = snapshot.Source;
        IReadOnlyList<HlsxSourceSegment> segments = snapshot.Segments;
        MatchCollection matches = pattern.Matches(codeMask);
        if(matches.Count == 0)
            return source;

        StringBuilder result = new(source.Length);
        int copiedThrough = 0;
        bool changed = false;

        for(int i = 0; i < matches.Count; i++)
        {
            Match match = matches[i];
            if(!snapshot.IsExecutableRange(match.Index, match.Length))
                continue;
            if(shouldReplace != null && !shouldReplace(match))
                continue;

            _ = result.Append(source, copiedThrough, match.Index - copiedThrough);
            _ = result.Append(evaluator(match));
            AppendPreservedComments(result, source, segments, match.Index, match.Index + match.Length);
            copiedThrough = match.Index + match.Length;
            changed = true;
        }

        if(!changed)
            return source;

        _ = result.Append(source, copiedThrough, source.Length - copiedThrough);
        return result.ToString();
    }

    public static string RemoveCodeMatches(string? source, Regex pattern)
    {
        return RemoveMatches(source, pattern, allowContainedInertRegions: false);
    }

    public static string RemoveStructuralMatches(string? source, Regex pattern)
    {
        return RemoveMatches(source, pattern, allowContainedInertRegions: true);
    }

    static string RemoveMatches(string? source, Regex pattern, bool allowContainedInertRegions)
    {
        source ??= "";
        if(source.Length == 0)
            return source;
        if(pattern == null)
            throw new ArgumentNullException(nameof(pattern));

        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        string codeMask = snapshot.CodeMask;
        MatchCollection matches = pattern.Matches(codeMask);
        if(matches.Count == 0)
            return source;

        StringBuilder result = new(source.Length);
        int copiedThrough = 0;
        bool changed = false;

        for(int i = 0; i < matches.Count; i++)
        {
            Match match = matches[i];
            if(match.Index < copiedThrough)
                continue;

            int removeLength = match.Length;
            if(allowContainedInertRegions && !TryGetBalancedStructuralRemovalLength(snapshot, match.Index, match.Length, out removeLength))
                continue;

            bool validRange = allowContainedInertRegions ? snapshot.ContainsCode(match.Index, removeLength) : snapshot.IsExecutableRange(match.Index, removeLength);
            if(!validRange)
                continue;
            _ = result.Append(source, copiedThrough, match.Index - copiedThrough);
            copiedThrough = match.Index + removeLength;
            changed = true;
        }

        if(!changed)
            return source;

        _ = result.Append(source, copiedThrough, source.Length - copiedThrough);
        return result.ToString();
    }

    static bool TryGetBalancedStructuralRemovalLength(HlsxSourceSnapshot snapshot, int matchIndex, int matchLength, out int removalLength)
    {
        string codeMask = snapshot.CodeMask;
        removalLength = matchLength;
        int openBrace = codeMask.IndexOf('{', matchIndex, matchLength);
        if(openBrace < 0)
            return true;

        int closeBrace = snapshot.FindMatchingBrace(openBrace);
        if(closeBrace < 0)
            return false;

        int end = closeBrace + 1;
        while(end < codeMask.Length && (codeMask[end] == ' ' || codeMask[end] == '\t'))
            end++;
        if(end < codeMask.Length && codeMask[end] == ';')
            end++;

        removalLength = end - matchIndex;
        return true;
    }

    static void AppendPreservedComments(StringBuilder result, string source, IReadOnlyList<HlsxSourceSegment> segments, int start, int end)
    {
        for(int i = 0; i < segments.Count; i++)
        {
            HlsxSourceSegment segment = segments[i];
            if(segment.End <= start)
                continue;
            if(segment.Start >= end)
                break;
            if(segment.Kind is not HlsxSourceSegmentKind.LineComment and not HlsxSourceSegmentKind.BlockComment)
                continue;

            int copyStart = Math.Max(start, segment.Start);
            int copyEnd = Math.Min(end, segment.End);
            _ = result.Append(source, copyStart, copyEnd - copyStart);

            if(segment.Kind != HlsxSourceSegmentKind.LineComment || segment.End >= end)
                continue;

            int newline = segment.End;
            if(newline < end && source[newline] == '\r')
            {
                _ = result.Append('\r');
                newline++;
            }
            if(newline < end && source[newline] == '\n')
                _ = result.Append('\n');
        }
    }
}
