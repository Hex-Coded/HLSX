using System.Text.RegularExpressions;
using Hlsx.Language.Files;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;

namespace Hlsx.Language.ShaderLanguage;

public static class ShaderResourceAnnotationUpdater
{
    static readonly Regex ResourceKindTagRegex = new(@"\[\s*(?:Media|LiveAudio|AudioTexture)\s*(?:\(\s*(?:\\.|[^\]])*?\s*\))?\s*\]\s*", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static string SetMediaAnnotation(string hlsl, string textureName, int slot, string label, string assetPath, string? shaderFilePath = null)
    {
        if(string.IsNullOrWhiteSpace(hlsl))
            return hlsl ?? "";
        if(string.IsNullOrWhiteSpace(textureName) || slot < 0)
            return hlsl;
        label = string.IsNullOrWhiteSpace(label) ? HlsxNameFormatting.MakeFriendlyName(textureName) : label.Trim();
        string storedPath = MakeStoredAssetPath(assetPath, shaderFilePath);
        string tag = string.IsNullOrWhiteSpace(storedPath) ? $"[{C.Annotation.Media}(\"{EscapeString(label)}\")]" : $"[{C.Annotation.Media}(\"{EscapeString(label)}\", \"{EscapeString(storedPath)}\")]";
        return UpdateTextureDeclarationComment(hlsl, textureName, slot, tag, defaultGroup: "Media");
    }

    public static string SetLiveAudioAnnotation(string hlsl, string textureName, int slot, string label)
    {
        if(string.IsNullOrWhiteSpace(hlsl))
            return hlsl ?? "";
        if(string.IsNullOrWhiteSpace(textureName) || slot < 0)
            return hlsl;
        label = string.IsNullOrWhiteSpace(label) ? HlsxNameFormatting.MakeFriendlyName(textureName) : label.Trim();
        string tag = $"[{C.Annotation.AudioTexture}(\"{EscapeString(label)}\")]";
        return UpdateTextureDeclarationComment(hlsl, textureName, slot, tag, defaultGroup: "Audio");
    }

    public static string ClearResourceKindAnnotation(string hlsl, string textureName, int slot)
    {
        if(string.IsNullOrWhiteSpace(hlsl))
            return hlsl ?? "";
        if(string.IsNullOrWhiteSpace(textureName) || slot < 0)
            return hlsl;
        string normalized = hlsl.Replace("\r\n", "\n").Replace('\r', '\n');
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(normalized);
        string[] lines = normalized.Split('\n');
        int lineStart = 0;
        for(int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if(TryMatchTargetTextureLine(snapshot, line, lineStart, textureName, slot))
            {
                HlsxSourceText.SplitCodeAndCommentText(line, out string code, out string comment);
                string cleaned = RemoveExistingResourceKindTags(comment).Trim();
                lines[i] = string.IsNullOrWhiteSpace(cleaned) ? code.TrimEnd() : $"{code.TrimEnd()} // {cleaned}";
                return string.Join("\n", lines);
            }
            lineStart += line.Length + 1;
        }
        return hlsl;
    }

    static string UpdateTextureDeclarationComment(string hlsl, string textureName, int slot, string resourceTag, string defaultGroup)
    {
        string normalized = hlsl.Replace("\r\n", "\n").Replace('\r', '\n');
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(normalized);
        string[] lines = normalized.Split('\n');
        int lineStart = 0;
        for(int i = 0; i < lines.Length; i++)
        {
            if(TryMatchTargetTextureLine(snapshot, lines[i], lineStart, textureName, slot))
            {
                lines[i] = RewriteLineComment(lines[i], resourceTag, defaultGroup);
                return string.Join("\n", lines);
            }
            lineStart += lines[i].Length + 1;
        }
        return hlsl;
    }

    static bool TryMatchTargetTextureLine(HlsxSourceSnapshot snapshot, string line, int lineStart, string textureName, int slot)
    {
        string codeOnly = snapshot.CodeMask;
        if(string.IsNullOrWhiteSpace(line) || lineStart < 0 || lineStart + line.Length > codeOnly.Length)
            return false;
        string lineCodeOnly = codeOnly.Substring(lineStart, line.Length);
        Match match = HlsxSourcePatterns.BindableTextureCodeDeclLineRegex.Match(lineCodeOnly);
        int matchIndex = lineStart + match.Index;
        if(!match.Success || !snapshot.IsTopLevelPosition(matchIndex) || !snapshot.IsExecutableRange(matchIndex, match.Length) || !HlsxRegisterSyntax.IsDefaultSpace(match))
            return false;
        string foundName = match.Groups["name"].Value.Trim();
        return int.TryParse(match.Groups["slot"].Value, out int foundSlot) && foundSlot == slot && string.Equals(foundName, textureName, StringComparison.Ordinal);
    }

    static string RewriteLineComment(string line, string resourceTag, string defaultGroup)
    {
        HlsxSourceText.SplitCodeAndCommentText(line, out string code, out string comment);
        string cleaned = RemoveExistingResourceKindTags(comment).Trim();
        if(!HlsxAnnotationReader.HasTag(cleaned, C.Annotation.Group))
            cleaned = AppendTag(cleaned, $"[{C.Annotation.Group}({defaultGroup})]");
        string combined = AppendTag(resourceTag, cleaned);
        return $"{code.TrimEnd()} // {combined}";
    }

    static string RemoveExistingResourceKindTags(string comment) => string.IsNullOrWhiteSpace(comment) ? "" : ResourceKindTagRegex.Replace(comment, "").Trim();

    static string AppendTag(string existing, string tag) => string.IsNullOrWhiteSpace(existing) ? tag?.Trim() ?? "" : string.IsNullOrWhiteSpace(tag) ? existing.Trim() : $"{existing.Trim()} {tag.Trim()}";

    static string MakeStoredAssetPath(string assetPath, string? shaderFilePath)
    {
        if(string.IsNullOrWhiteSpace(assetPath))
            return "";
        assetPath = assetPath.Trim();
        if(!string.IsNullOrWhiteSpace(shaderFilePath) && HlsxFileTypes.IsShaderTextFile(shaderFilePath) && Path.IsPathRooted(assetPath))
        {
            string? shaderDirectory = Path.GetDirectoryName(shaderFilePath);
            if(!string.IsNullOrWhiteSpace(shaderDirectory))
            {
                try
                {
                    return Path.GetRelativePath(shaderDirectory, assetPath).Replace('\\', '/');
                }
                catch
                {
                    return assetPath.Replace('\\', '/');
                }
            }
        }
        return assetPath.Replace('\\', '/');
    }

    static string EscapeString(string value) => string.IsNullOrEmpty(value) ? "" : value.Replace("\\", "\\\\").Replace("\"", "\\\"");
}
