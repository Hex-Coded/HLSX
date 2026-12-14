namespace Hlsx.Language.ShaderLanguage;

internal static class HlsxSourceFastPrefilter
{
    public static bool ContainsIdentifier(string? source, string identifier, bool ignoreCase = false)
    {
        if(string.IsNullOrEmpty(source) || string.IsNullOrEmpty(identifier))
            return false;

        StringComparison comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        int searchStart = 0;
        while(searchStart < source.Length)
        {
            int index = source.IndexOf(identifier, searchStart, comparison);
            if(index < 0)
                return false;

            int end = index + identifier.Length;
            bool leftBoundary = index == 0 || !HlsxIdentifierSyntax.IsPart(source[index - 1]);
            bool rightBoundary = end >= source.Length || !HlsxIdentifierSyntax.IsPart(source[end]);
            if(leftBoundary && rightBoundary)
                return true;

            searchStart = System.Math.Max(end, index + 1);
        }

        return false;
    }

    public static bool ContainsPathRoot(string? source, string root)
    {
        if(string.IsNullOrEmpty(source) || string.IsNullOrEmpty(root))
            return false;

        int searchStart = 0;
        while(searchStart < source.Length)
        {
            int index = source.IndexOf(root, searchStart, StringComparison.Ordinal);
            if(index < 0)
                return false;

            int end = index + root.Length;
            bool leftBoundary = index == 0 || !HlsxIdentifierSyntax.IsPart(source[index - 1]);
            bool rightBoundary = end >= source.Length || !HlsxIdentifierSyntax.IsPart(source[end]);
            if(leftBoundary && rightBoundary)
            {
                int cursor = end;
                while(cursor < source.Length && char.IsWhiteSpace(source[cursor]))
                    cursor++;
                if(cursor < source.Length && source[cursor] == '.')
                    return true;
            }

            searchStart = System.Math.Max(end, index + 1);
        }

        return false;
    }
}
