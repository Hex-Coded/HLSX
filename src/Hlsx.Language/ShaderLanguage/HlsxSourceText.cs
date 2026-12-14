using System.Text.RegularExpressions;

namespace Hlsx.Language.ShaderLanguage;

public static class HlsxSourceText
{
    static readonly Regex TextureDeclaration = new(@"\b" + HlsxSourcePatterns.AllTextureTypesPattern + HlsxSourcePatterns.TextureGenericArgsPattern + @"\s+" + HlsxSourcePatterns.IdentifierPattern + @"\s*(?::\s*register\s*\(\s*[tu]\s*\d+\s*\))?\s*;", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static bool ContainsTextureDeclaration(string? source) => !string.IsNullOrWhiteSpace(source) && TextureDeclaration.IsMatch(MaskNonCode(source));

    public static string MaskNonCode(string? source) => HlsxSourceScanner.MaskNonCode(source);

    public static string MaskComments(string? source) => HlsxSourceScanner.MaskComments(source);

    public static bool IsExecutableRange(string? source, int start, int length) => HlsxSourceScanner.IsExecutableRange(source, start, length);

    public static int FindLineCommentIndex(string? line) => HlsxSourceScanner.FindFirstLineCommentIndex(line);

    public static void SplitCodeAndComment(string? line, out string code, out string comment)
    {
        int index = FindLineCommentIndex(line);
        if(index < 0)
        {
            code = line ?? "";
            comment = "";
            return;
        }
        code = line!.Substring(0, index);
        comment = line.Substring(index);
    }

    public static void SplitCodeAndCommentText(string? line, out string code, out string commentText)
    {
        int index = FindLineCommentIndex(line);
        if(index < 0)
        {
            code = line ?? "";
            commentText = "";
            return;
        }
        code = line!.Substring(0, index);
        commentText = line.Substring(index + 2).Trim();
    }
}
