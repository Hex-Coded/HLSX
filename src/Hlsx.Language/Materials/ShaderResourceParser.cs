using System.Text.RegularExpressions;
using Hlsx.Language.Compilation;
using Hlsx.Language.ShaderLanguage;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;
namespace Hlsx.Language.Materials;
public static class ShaderResourceParser
{
    const int ParseCacheCapacity = 256;
    static readonly HlsxParseCache<IReadOnlyList<ShaderResourceDeclaration>> Cache = new(SnapshotDeclarations, ParseCacheCapacity);
    public static IReadOnlyList<ShaderResourceDeclaration> GetOrParse(string hlsl)
    {
        if(string.IsNullOrWhiteSpace(hlsl))
            return Array.Empty<ShaderResourceDeclaration>();
        return Cache.GetOrParse(hlsl, Parse);
    }
    public static void EvictParseCache() => Cache.Evict();
    public static IReadOnlyList<ShaderResourceDeclaration> Parse(string hlsl)
    {
        if(string.IsNullOrWhiteSpace(hlsl))
            return Array.Empty<ShaderResourceDeclaration>();
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(hlsl);
        string codeOnly = snapshot.CodeMask;
        List<ShaderResourceDeclaration> result = [];
        MatchCollection matches = HlsxSourcePatterns.BindableTextureCodeDeclRegex.Matches(codeOnly);
        for(int i = 0; i < matches.Count; i++)
        {
            Match match = matches[i];
            if(!snapshot.IsTopLevelPosition(match.Index) || !snapshot.IsExecutableRange(match.Index, match.Length) || !HlsxRegisterSyntax.IsDefaultSpace(match))
                continue;
            string name = match.Groups["name"].Value.Trim();
            if(string.IsNullOrWhiteSpace(name))
                continue;
            if(!int.TryParse(match.Groups["slot"].Value, out int slot) || slot < 0)
                continue;
            string comment = snapshot.GetTrailingLineComment(match.Index + match.Length);
            List<HlsxAnnotationTag> tags = HlsxAnnotationReader.ReadTags(comment);
            if(!TryParseKindLabelAndDefaultPath(tags, name, out ShaderResourceKind kind, out string label, out string defaultAssetPath))
                continue;
            HlsxParamMetadata metadata = HlsxAnnotationParser.Parse(comment);
            result.Add(new ShaderResourceDeclaration
            {
                Name = name,
                Slot = slot,
                Kind = kind,
                DisplayName = label,
                DefaultAssetPath = defaultAssetPath,
                Group = metadata.Group ?? "",
                OriginalComment = comment,
                Hidden = metadata.Hidden,
                HideIf = metadata.HideIf,
                SourceOrder = match.Index
            });
        }
        return result.Count == 0 ? Array.Empty<ShaderResourceDeclaration>() : Array.AsReadOnly(result.ToArray());
    }
    static IReadOnlyList<ShaderResourceDeclaration> SnapshotDeclarations(IReadOnlyList<ShaderResourceDeclaration> source)
    {
        if(source == null || source.Count == 0)
            return Array.Empty<ShaderResourceDeclaration>();
        ShaderResourceDeclaration[] snapshot = new ShaderResourceDeclaration[source.Count];
        for(int i = 0; i < source.Count; i++)
            snapshot[i] = source[i].DeepClone();
        return Array.AsReadOnly(snapshot);
    }
    static bool TryParseKindLabelAndDefaultPath(IReadOnlyList<HlsxAnnotationTag> tags, string fallbackName, out ShaderResourceKind kind, out string label, out string defaultAssetPath)
    {
        kind = ShaderResourceKind.Unknown;
        label = HlsxNameFormatting.MakeFriendlyName(fallbackName);
        defaultAssetPath = "";
        for(int i = 0; i < tags.Count; i++)
        {
            HlsxAnnotationTag tag = tags[i];
            if(tag.Is(C.Annotation.Media))
            {
                kind = ShaderResourceKind.MediaFile;
                ParseLabelAndOptionalPath(tag, fallbackName, out label, out defaultAssetPath);
                return true;
            }
            if(tag.Is(C.Annotation.LiveAudio))
            {
                kind = ShaderResourceKind.LiveAudio;
                ParseLabelAndOptionalPath(tag, fallbackName, out label, out _);
                defaultAssetPath = "";
                return true;
            }
            if(tag.Is(C.Annotation.AudioTexture))
            {
                ParseLabelAndOptionalPath(tag, fallbackName, out label, out defaultAssetPath);
                kind = string.IsNullOrWhiteSpace(defaultAssetPath) ? ShaderResourceKind.LiveAudio : ShaderResourceKind.AudioFile;
                return true;
            }
        }
        return false;
    }
    static void ParseLabelAndOptionalPath(HlsxAnnotationTag tag, string fallbackName, out string label, out string defaultAssetPath)
    {
        label = HlsxNameFormatting.MakeFriendlyName(fallbackName);
        defaultAssetPath = "";
        if(!tag.HasArgs || string.IsNullOrWhiteSpace(tag.Args))
            return;
        List<string> args = HlsxAnnotationReader.SplitCsvItems(tag.Args);
        if(args.Count <= 0)
            return;
        string parsedLabel = CleanLabel(args[0], fallbackName);
        if(!string.IsNullOrWhiteSpace(parsedLabel))
            label = parsedLabel;
        if(args.Count < 2)
            return;
        string parsedPath = HlsxAnnotationReader.TrimOptionalQuotes(args[1]);
        if(!string.IsNullOrWhiteSpace(parsedPath))
            defaultAssetPath = parsedPath;
    }
    static string CleanLabel(string raw, string fallbackName)
    {
        string value = HlsxAnnotationReader.TrimOptionalQuotes(raw);
        return string.IsNullOrWhiteSpace(value) ? HlsxNameFormatting.MakeFriendlyName(fallbackName) : value;
    }
}

