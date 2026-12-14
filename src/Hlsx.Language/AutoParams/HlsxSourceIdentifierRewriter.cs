using System.Text.RegularExpressions;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.AutoParams;

public static class HlsxSourceIdentifierRewriter
{
    public static bool SourceReferencesPath(string source, string path) => SourceReferencesPath(source, path, allowMemberAccess: false);

    public static bool SourceReferencesPath(string source, string path, bool allowMemberAccess)
    {
        if(string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(path))
            return false;

        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        string codeMask = snapshot.CodeMask;
        MatchCollection matches = Regex.Matches(codeMask, BuildPathPattern(path, allowMemberAccess));
        for(int i = 0; i < matches.Count; i++)
        {
            Match match = matches[i];
            if(IsValidReferenceStart(codeMask, match.Index) && snapshot.IsExecutableRange(match.Index, match.Length))
                return true;
        }
        return false;
    }

    public static bool SourceReferencesName(string source, string name)
    {
        if(string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(name))
            return false;

        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        string codeMask = snapshot.CodeMask;
        MatchCollection matches = Regex.Matches(codeMask, BuildNamePattern(name));
        for(int i = 0; i < matches.Count; i++)
        {
            Match match = matches[i];
            if(IsValidReferenceStart(codeMask, match.Index) && snapshot.IsExecutableRange(match.Index, match.Length))
                return true;
        }
        return false;
    }

    public static string ReplacePath(string source, string path, string replacement) => ReplacePath(source, path, replacement, allowMemberAccess: false);

    public static string ReplacePath(string source, string path, string replacement, bool allowMemberAccess)
    {
        if(string.IsNullOrEmpty(source) || string.IsNullOrWhiteSpace(path))
            return source ?? "";

        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        string codeMask = snapshot.CodeMask;
        Regex pattern = new(BuildPathPattern(path, allowMemberAccess));
        return HlsxSourceRewriter.ReplaceCodeMatches(snapshot, pattern, _ => replacement ?? "", match => IsValidReferenceStart(codeMask, match.Index));
    }

    public static string ReplaceName(string source, string name, string replacement)
    {
        if(string.IsNullOrEmpty(source) || string.IsNullOrWhiteSpace(name))
            return source ?? "";

        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        string codeMask = snapshot.CodeMask;
        Regex pattern = new(BuildNamePattern(name));
        return HlsxSourceRewriter.ReplaceCodeMatches(snapshot, pattern, _ => replacement ?? "", match => IsValidReferenceStart(codeMask, match.Index));
    }

    internal static bool SourceReferencesPathInCode(string codeOnlySource, string path, bool allowMemberAccess)
    {
        if(string.IsNullOrWhiteSpace(codeOnlySource) || string.IsNullOrWhiteSpace(path))
            return false;
        MatchCollection matches = Regex.Matches(codeOnlySource, BuildPathPattern(path, allowMemberAccess));
        for(int i = 0; i < matches.Count; i++)
            if(IsValidReferenceStart(codeOnlySource, matches[i].Index))
                return true;
        return false;
    }

    internal static bool SourceReferencesNameInCode(string codeOnlySource, string name)
    {
        if(string.IsNullOrWhiteSpace(codeOnlySource) || string.IsNullOrWhiteSpace(name))
            return false;
        MatchCollection matches = Regex.Matches(codeOnlySource, BuildNamePattern(name));
        for(int i = 0; i < matches.Count; i++)
            if(IsValidReferenceStart(codeOnlySource, matches[i].Index))
                return true;
        return false;
    }

    static string BuildNamePattern(string name) => @"(?<![A-Za-z0-9_])" + Regex.Escape(name) + @"(?![A-Za-z0-9_])";

    static string BuildPathPattern(string path, bool allowMemberAccess)
    {
        string[] parts = path.Split('.');
        for(int i = 0; i < parts.Length; i++)
            parts[i] = Regex.Escape(parts[i].Trim());
        string body = string.Join(@"\s*\.\s*", parts);
        string trailing = allowMemberAccess ? "" : @"(?!\s*\.\s*[A-Za-z_])";
        return @"(?<![A-Za-z0-9_])" + body + trailing + @"(?![A-Za-z0-9_])";
    }

    public static bool IsValidReferenceStart(string source, int index)
    {
        if(string.IsNullOrEmpty(source) || index < 0 || index > source.Length)
            return false;

        int immediatePrevious = index - 1;
        if(immediatePrevious < 0)
            return true;
        if(HlsxIdentifierSyntax.IsPart(source[immediatePrevious]))
            return false;

        int previousNonWhitespace = immediatePrevious;
        while(previousNonWhitespace >= 0 && char.IsWhiteSpace(source[previousNonWhitespace]))
            previousNonWhitespace--;
        return previousNonWhitespace < 0 || source[previousNonWhitespace] != '.';
    }

}
