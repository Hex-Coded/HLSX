using System.Text.RegularExpressions;

namespace Hlsx.Language.ShaderLanguage;

/// <summary>
/// Single source of truth for texture and sampler declaration patterns.
///
/// Bindable resource parsing intentionally recognizes Texture2D only today,
/// while source-hygiene scans recognize the wider HLSL texture family.
/// Keeping those two contracts explicit prevents parser and cleanup behavior
/// from drifting independently.
/// </summary>
internal static class HlsxSourcePatterns
{
    /// <summary>Every HLSL texture object type the toolchain recognizes in declarations.</summary>
    public static readonly IReadOnlyList<string> AllTextureTypeNames = new[]
    {
        "Texture1D",
        "Texture1DArray",
        "Texture2D",
        "Texture2DArray",
        "Texture2DMS",
        "Texture2DMSArray",
        "Texture3D",
        "TextureCube",
        "TextureCubeArray",
        "RWTexture1D",
        "RWTexture1DArray",
        "RWTexture2D",
        "RWTexture2DArray",
        "RWTexture3D",
    };

    /// <summary>Texture types that participate in annotated media/audio resource binding.</summary>
    public static readonly IReadOnlyList<string> BindableTextureTypeNames = new[]
    {
        "Texture2D",
    };

    public const string IdentifierPattern = "[A-Za-z_][A-Za-z0-9_]*";
    public const string TextureGenericArgsPattern = @"(?:\s*<[^>]+>)?";
    public const string SamplerTypesPattern = @"(?:SamplerState|SamplerComparisonState)";

    public static string AllTextureTypesPattern { get; } = BuildAlternation(AllTextureTypeNames);
    public static string BindableTextureTypesPattern { get; } = BuildAlternation(BindableTextureTypeNames);

    /// <summary>
    /// Legacy general bindable-texture pattern retained for internal consumers outside this project.
    /// Groups: name, slot, comment.
    /// </summary>
    public static readonly Regex BindableTextureDeclRegex = new(@"\b" + BindableTextureTypesPattern + TextureGenericArgsPattern + @"\s+(?<name>" + IdentifierPattern + @")\s*:\s*register\s*\(\s*t\s*(?<slot>\d+)" + HlsxRegisterSyntax.OptionalSpacePattern + @"\s*\)\s*;\s*(?<comment>//[^\r\n]*)?", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Exact declaration-only match used against a non-code-masked source snapshot.</summary>
    public static readonly Regex BindableTextureCodeDeclRegex = new(@"\b" + BindableTextureTypesPattern + TextureGenericArgsPattern + @"\s+(?<name>" + IdentifierPattern + @")\s*:\s*register\s*\(\s*t\s*(?<slot>\d+)" + HlsxRegisterSyntax.OptionalSpacePattern + @"\s*\)\s*;", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Line-anchored bindable texture declaration used when rewriting a specific source line.</summary>
    public static readonly Regex BindableTextureCodeDeclLineRegex = new(@"^[ \t]*" + BindableTextureTypesPattern + TextureGenericArgsPattern + @"\s+(?<name>" + IdentifierPattern + @")\s*:\s*register\s*\(\s*t\s*(?<slot>\d+)" + HlsxRegisterSyntax.OptionalSpacePattern + @"\s*\)\s*;", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Legacy whole-line texture declaration pattern retained for internal consumers outside this project.</summary>
    public static readonly Regex AnyTextureDeclLineRegex = new(@"^\s*" + AllTextureTypesPattern + TextureGenericArgsPattern + @"\s+(?<name>" + IdentifierPattern + @")\s*(?::\s*register\s*\(\s*[tu]\s*(?<slot>\d+)" + HlsxRegisterSyntax.OptionalSpacePattern + @"\s*\))?\s*;\s*(?://[^\r\n]*)?\r?\n?", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Multiline);

    /// <summary>Whole-line texture declaration with the exact source-hygiene semantics used by the usage cleaner.</summary>
    public static readonly Regex AnyTextureCodeDeclLineRegex = new(@"^[ \t]*" + AllTextureTypesPattern + TextureGenericArgsPattern + @"\s+(?<name>" + IdentifierPattern + @")\s*(?::\s*register\s*\(\s*[tu]\s*(?<slot>\d+)" + HlsxRegisterSyntax.OptionalSpacePattern + @"\s*\))?\s*;[ \t]*(?:\r?\n|$)", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Multiline);

    /// <summary>Sampler declaration with a required register. Groups: type, name, slot.</summary>
    public static readonly Regex SamplerDeclRegex = new(@"\b(?<type>" + SamplerTypesPattern + @")\s+(?<name>" + IdentifierPattern + @")\s*:\s*register\s*\(\s*s\s*(?<slot>\d+)" + HlsxRegisterSyntax.OptionalSpacePattern + @"\s*\)\s*;", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Legacy SamplerState whole-line pattern retained for internal consumers outside this project.</summary>
    public static readonly Regex SamplerDeclLineRegex = new(@"^\s*SamplerState\s+(?<name>" + IdentifierPattern + @")\s*(?::\s*register\s*\(\s*s\s*(?<slot>\d+)" + HlsxRegisterSyntax.OptionalSpacePattern + @"\s*\))?\s*;\s*(?://[^\r\n]*)?\r?\n?", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Multiline);

    /// <summary>Whole-line sampler declaration supporting both regular and comparison samplers.</summary>
    public static readonly Regex AnySamplerCodeDeclLineRegex = new(@"^[ \t]*" + SamplerTypesPattern + @"\s+(?<name>" + IdentifierPattern + @")\s*(?::\s*register\s*\(\s*s\s*(?<slot>\d+)" + HlsxRegisterSyntax.OptionalSpacePattern + @"\s*\))?\s*;[ \t]*(?:\r?\n|$)", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Multiline);

    static string BuildAlternation(IReadOnlyList<string> names)
    {
        IEnumerable<string> ordered = names.OrderByDescending(name => name.Length).ThenBy(name => name, StringComparer.Ordinal);
        return "(?:" + string.Join("|", ordered) + ")";
    }
}
