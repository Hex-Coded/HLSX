namespace Hlsx.Language.ShaderLanguage;

/// <summary>
/// Shared group-path handling for inspector/parameter grouping. Both the
/// inspector tree builder and the parameter group tree builder previously
/// carried their own copies of this split/normalize logic.
/// </summary>
public static class HlsxGroupPaths
{
    /// <summary>Splits "A . B..C" into ["A","B","C"]: trimmed segments, empties dropped.</summary>
    public static string[] Split(string? groupPath)
    {
        if(string.IsNullOrWhiteSpace(groupPath))
            return Array.Empty<string>();
        string[] rawSegments = groupPath!.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
        List<string> segments = [];
        for(int i = 0; i < rawSegments.Length; i++)
        {
            string segment = rawSegments[i].Trim();
            if(segment.Length > 0)
                segments.Add(segment);
        }
        return segments.ToArray();
    }

    /// <summary>Canonical form of a group path: segments trimmed, empties dropped, dot-joined.</summary>
    public static string Normalize(string? groupPath)
    {
        string[] segments = Split(groupPath);
        return segments.Length == 0 ? "" : string.Join(".", segments);
    }
}