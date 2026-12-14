using System.Text;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.AutoParams;

internal static class HlsxQualifiedFunctionTransform
{
    public static bool Rewrite<TSpec>(string source, IReadOnlyList<TSpec> specs, TSpec? onlySpec, Func<TSpec, string> pathSelector, Func<TSpec, string> helperNameSelector, bool replace, out string rewritten, out HashSet<TSpec> usedFunctions) where TSpec : class
    {
        source ??= "";
        if(specs == null)
            throw new ArgumentNullException(nameof(specs));
        if(pathSelector == null)
            throw new ArgumentNullException(nameof(pathSelector));
        if(helperNameSelector == null)
            throw new ArgumentNullException(nameof(helperNameSelector));

        StringBuilder? builder = replace ? new StringBuilder(source.Length + 256) : null;
        usedFunctions = [];
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        IReadOnlyList<HlsxSourceSegment> segments = snapshot.Segments;
        int copyStart = 0;

        for(int segmentIndex = 0; segmentIndex < segments.Count; segmentIndex++)
        {
            HlsxSourceSegment segment = segments[segmentIndex];
            if(segment.Kind != HlsxSourceSegmentKind.Code)
                continue;

            for(int index = segment.Start; index < segment.End; index++)
            {
                TSpec? matched = null;
                int end = index;

                if(onlySpec != null)
                {
                    if(TryMatchFunctionPath(source, index, pathSelector(onlySpec), out end))
                        matched = onlySpec;
                }
                else
                {
                    for(int functionIndex = 0; functionIndex < specs.Count; functionIndex++)
                    {
                        TSpec candidate = specs[functionIndex];
                        if(candidate == null || !TryMatchFunctionPath(source, index, pathSelector(candidate), out end))
                            continue;
                        matched = candidate;
                        break;
                    }
                }

                if(matched == null)
                    continue;

                _ = usedFunctions.Add(matched);

                if(!replace)
                {
                    if(onlySpec != null)
                    {
                        rewritten = source;
                        return true;
                    }

                    continue;
                }

                _ = builder!.Append(source, copyStart, index - copyStart);
                _ = builder.Append(helperNameSelector(matched));
                copyStart = end;
                index = end - 1;
            }
        }

        if(replace && usedFunctions.Count > 0)
        {
            _ = builder!.Append(source, copyStart, source.Length - copyStart);
            rewritten = builder.ToString();
        }
        else
        {
            rewritten = source;
        }

        return usedFunctions.Count > 0;
    }

    static bool TryMatchFunctionPath(string source, int start, string path, out int end)
    {
        end = start;
        if(string.IsNullOrWhiteSpace(path) || start < 0 || start >= source.Length)
            return false;
        if(start > 0 && HlsxIdentifierSyntax.IsPart(source[start - 1]))
            return false;

        int sourceIndex = start;
        int pathIndex = 0;

        while(pathIndex < path.Length)
        {
            int segmentStart = pathIndex;
            while(pathIndex < path.Length && path[pathIndex] != '.')
                pathIndex++;

            int segmentLength = pathIndex - segmentStart;
            if(segmentLength <= 0 || sourceIndex + segmentLength > source.Length || string.CompareOrdinal(source, sourceIndex, path, segmentStart, segmentLength) != 0)
                return false;

            sourceIndex += segmentLength;
            if(pathIndex >= path.Length)
                break;

            SkipWhitespace(source, ref sourceIndex);
            if(sourceIndex >= source.Length || source[sourceIndex] != '.')
                return false;

            sourceIndex++;
            pathIndex++;
            SkipWhitespace(source, ref sourceIndex);
        }

        if(sourceIndex < source.Length && HlsxIdentifierSyntax.IsPart(source[sourceIndex]))
            return false;

        int afterPath = sourceIndex;
        SkipWhitespace(source, ref sourceIndex);
        if(sourceIndex >= source.Length || source[sourceIndex] != '(')
            return false;

        end = afterPath;
        return true;
    }

    static void SkipWhitespace(string source, ref int index)
    {
        while(index < source.Length && char.IsWhiteSpace(source[index]))
            index++;
    }

}
