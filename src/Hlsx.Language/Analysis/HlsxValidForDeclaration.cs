using System.Text.RegularExpressions;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Analysis;

public sealed class HlsxValidForDeclaration
{
    public const string All = "All";

    const string AnnotationName = "ValidFor";
    static readonly Regex ValidForTagRegex = new(@"\[\s*ValidFor\s*(?:\([^\]]*\))?\s*\]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static HlsxValidForDeclaration Empty { get; } = new(false, false, Array.Empty<string>());

    public bool IsDeclared { get; }
    public bool IsAll { get; }
    public IReadOnlyList<string> Roles { get; }

    HlsxValidForDeclaration(bool isDeclared, bool isAll, IReadOnlyList<string> roles)
    {
        IsDeclared = isDeclared;
        IsAll = isAll;
        Roles = roles ?? Array.Empty<string>();
    }

    public bool AllowsRole(string? role)
    {
        if(string.IsNullOrWhiteSpace(role))
            return false;

        if(IsAll)
            return true;

        for(int i = 0; i < Roles.Count; i++)
            if(string.Equals(Roles[i], role.Trim(), StringComparison.OrdinalIgnoreCase))
                return true;

        return false;
    }

    /// <summary>Tests category membership without changing exact role identity matching.</summary>
    public static bool IsInCategory(string? role, string? category)
    {
        if(string.IsNullOrWhiteSpace(role) || string.IsNullOrWhiteSpace(category))
            return false;

        string value = role.Trim();
        string parent = category.Trim();
        return string.Equals(value, parent, StringComparison.OrdinalIgnoreCase) || (value.Length > parent.Length + 1 && value[parent.Length] == '.' && value.StartsWith(parent, StringComparison.OrdinalIgnoreCase));
    }

    public static HlsxValidForDeclaration Parse(string? source)
    {
        if(string.IsNullOrEmpty(source))
            return Empty;

        string normalized = NormalizeNewlines(source);
        string[] lines = normalized.Split('\n');
        List<string> roles = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        bool declared = false;
        bool isAll = false;

        for(int i = 0; i < lines.Length; i++)
        {
            string trimmed = lines[i].TrimStart();

            if(trimmed.Length == 0)
                continue;

            if(!trimmed.StartsWith("//", StringComparison.Ordinal))
                break;

            string comment = trimmed[2..];
            List<HlsxAnnotationTag> tags = HlsxAnnotationReader.ReadTags(comment);

            for(int t = 0; t < tags.Count; t++)
            {
                HlsxAnnotationTag tag = tags[t];

                if(!tag.Is(AnnotationName))
                    continue;

                declared = true;

                if(!tag.HasArgs)
                    continue;

                List<string> items = HlsxAnnotationReader.SplitCsvItems(tag.Args);

                for(int r = 0; r < items.Count; r++)
                {
                    string role = NormalizeRole(items[r]);

                    if(role.Length == 0)
                        continue;

                    if(IsAllToken(role))
                    {
                        isAll = true;
                        roles.Clear();
                        seen.Clear();
                        continue;
                    }

                    if(!isAll && seen.Add(role))
                        roles.Add(role);
                }
            }
        }

        return !declared ? Empty : new HlsxValidForDeclaration(true, isAll, isAll ? Array.Empty<string>() : roles.ToArray());
    }

    public static string RewriteSource(string? source, IEnumerable<string>? roles)
    {
        string original = source ?? "";
        string newline = DetectNewline(original);
        bool hadTerminalNewline = EndsWithNewline(original);
        string normalized = NormalizeNewlines(original);
        List<string> lines = normalized.Split('\n').ToList();
        List<string> normalizedRoles = NormalizeRoles(roles, out bool isAll);

        int headerEnd = 0;
        while(headerEnd < lines.Count)
        {
            string trimmed = lines[headerEnd].TrimStart();

            if(trimmed.Length == 0 || trimmed.StartsWith("//", StringComparison.Ordinal))
            {
                headerEnd++;
                continue;
            }

            break;
        }

        for(int i = headerEnd - 1; i >= 0; i--)
        {
            string trimmed = lines[i].TrimStart();

            if(!trimmed.StartsWith("//", StringComparison.Ordinal) || !ValidForTagRegex.IsMatch(trimmed))
                continue;

            string rewritten = ValidForTagRegex.Replace(lines[i], "").TrimEnd();

            if(string.Equals(rewritten.Trim(), "//", StringComparison.Ordinal) || rewritten.Trim().Length == 0)
                lines.RemoveAt(i);
            else
                lines[i] = rewritten;
        }

        if(isAll)
            lines.Insert(0, $"// [ValidFor({All})]");
        else if(normalizedRoles.Count > 0)
            lines.Insert(0, $"// [ValidFor({string.Join(", ", normalizedRoles)})]");

        if(hadTerminalNewline && (lines.Count == 0 || lines[^1].Length != 0))
            lines.Add("");
        else if(!hadTerminalNewline && lines.Count > 0 && lines[^1].Length == 0)
            lines.RemoveAt(lines.Count - 1);

        return string.Join(newline, lines);
    }

    static List<string> NormalizeRoles(IEnumerable<string>? roles, out bool isAll)
    {
        List<string> result = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        isAll = false;

        if(roles == null)
            return result;

        foreach(string? value in roles)
        {
            string role = NormalizeRole(value);

            if(role.Length == 0)
                continue;

            if(IsAllToken(role))
            {
                isAll = true;
                result.Clear();
                break;
            }

            if(seen.Add(role))
                result.Add(role);
        }

        return result;
    }

    static bool IsAllToken(string role) => string.Equals(role, All, StringComparison.OrdinalIgnoreCase);

    static string NormalizeRole(string? value)
    {
        string role = HlsxAnnotationReader.TrimOptionalQuotes(value);

        if(role.Length == 0)
            return "";

        for(int i = 0; i < role.Length; i++)
        {
            char c = role[i];

            if(char.IsControl(c) || c is '[' or ']' or '(' or ')' or ',')
                return "";
        }

        return role;
    }

    static string NormalizeNewlines(string source) => source.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

    static string DetectNewline(string source)
    {
        int crlf = source.IndexOf("\r\n", StringComparison.Ordinal);
        if(crlf >= 0)
            return "\r\n";

        return source.IndexOf('\r') >= 0 ? "\r" : "\n";
    }

    static bool EndsWithNewline(string source) => source.Length > 0 && (source[^1] == '\r' || source[^1] == '\n');
}
