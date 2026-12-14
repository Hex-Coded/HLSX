using System.Text.RegularExpressions;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.AutoParams;

public static class HlsxSourceUsageCleaner
{
    static readonly Regex CBufferRegex = new(@"\bcbuffer\s+[A-Za-z_][A-Za-z0-9_]*\s*(?::\s*register\s*\(\s*b\s*\d+" + HlsxRegisterSyntax.OptionalSpacePattern + @"\s*\))?\s*\{[\s\S]*?\}\s*;?", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static string RemoveNonUsageSource(string? source)
    {
        if(string.IsNullOrWhiteSpace(source))
            return "";

        string result = RemoveDeclarations(source);
        return RemoveComments(result);
    }

    public static string RemoveComments(string? source) => HlsxSourceScanner.RemoveComments(source);

    internal static string RemoveDeclarations(string? source)
    {
        if(string.IsNullOrWhiteSpace(source))
            return "";
        string result = RemoveResourceDeclarations(source);
        result = RemoveSamplerDeclarations(result);
        result = RemoveCBufferDeclarations(result);
        return result;
    }

    public static string RemoveResourceDeclarations(string? source) => string.IsNullOrWhiteSpace(source) ? "" : HlsxSourceRewriter.RemoveCodeMatches(source, HlsxSourcePatterns.AnyTextureCodeDeclLineRegex);

    public static string RemoveSamplerDeclarations(string? source) => string.IsNullOrWhiteSpace(source) ? "" : HlsxSourceRewriter.RemoveCodeMatches(source, HlsxSourcePatterns.AnySamplerCodeDeclLineRegex);

    internal static string RemoveCBufferDeclarations(string? source) => string.IsNullOrWhiteSpace(source) ? "" : HlsxSourceRewriter.RemoveStructuralMatches(source, CBufferRegex);
}