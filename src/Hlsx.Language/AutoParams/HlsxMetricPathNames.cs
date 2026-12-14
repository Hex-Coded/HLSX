namespace Hlsx.Language.AutoParams;

public static class HlsxMetricPathNames
{
    public const string DisplayRoot = "Metrics";
    internal static bool IsMetricRoot(string text) => string.Equals(text, DisplayRoot, StringComparison.Ordinal);

    internal static string ToDisplayPath(string path)
    {
        string[] parts = SplitPath(path);

        if(parts.Length == 0)
            return path ?? "";

        if(!IsMetricRoot(parts[0]))
            return string.Join(".", parts);

        parts[0] = DisplayRoot;

        for(int i = 1; i < parts.Length; i++)
            parts[i] = ToDisplaySegment(parts[i]);

        return string.Join(".", parts);
    }


    internal static string[] SplitPath(string path)
    {
        if(string.IsNullOrWhiteSpace(path))
            return [];

        string[] raw = path.Split('.');
        List<string> parts = [];

        for(int i = 0; i < raw.Length; i++)
        {
            string part = raw[i];

            if(string.IsNullOrWhiteSpace(part))
                continue;

            parts.Add(part.Trim());
        }

        return parts.ToArray();
    }

    static string ToDisplaySegment(string part)
    {
        part = (part ?? "").Trim();

        if(part.Length == 0)
            return "";

        if(part.Length == 1)
            return part.ToUpperInvariant();

        return char.ToUpperInvariant(part[0]) + part.Substring(1);
    }
}