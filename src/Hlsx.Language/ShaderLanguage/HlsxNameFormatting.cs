using System.Text.RegularExpressions;

namespace Hlsx.Language.ShaderLanguage;

/// <summary>
/// Shared display-name formatting. Previously duplicated verbatim in
/// ShaderResourceParser, ShaderResourceAnnotationUpdater, and the inspector
/// grouping code.
/// </summary>
public static class HlsxNameFormatting
{
    /// <summary>
    /// Turns an identifier like "coolTex" or "audio_tex" into a friendly
    /// display label ("Cool Tex", "Audio tex"), falling back when the name is
    /// empty or contains nothing displayable.
    /// </summary>
    public static string MakeFriendlyName(string? name, string fallback = "Resource")
    {
        if(string.IsNullOrWhiteSpace(name))
            return fallback;

        string result = Regex.Replace(name, "([a-z])([A-Z])", "$1 $2");
        result = result.Replace("_", " ").Trim();

        return result.Length == 0 ? fallback : char.ToUpperInvariant(result[0]) + result[1..];
    }
}