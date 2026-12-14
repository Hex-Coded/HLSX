using System.Text.RegularExpressions;
using Hlsx.Language.Editor.Intellisense;

namespace Hlsx.Language.StandardLibrary;

internal static class HlsxStandardLibraryTypeMembers
{
    static readonly Regex FieldRegex = new(@"(?m)^\s*(?<type>[A-Za-z_][A-Za-z0-9_]*)\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*;", RegexOptions.Compiled);

    public static IReadOnlyList<string> ReadEnumMembers(string declaration, string typeName)
    {
        string head = "enum " + typeName;
        int start = declaration.IndexOf(head, StringComparison.Ordinal);
        if(start < 0)
            return [];
        int open = declaration.IndexOf('{', start + head.Length);
        int close = open < 0 ? -1 : declaration.IndexOf('}', open + 1);
        if(close < 0)
            return [];
        List<string> members = [];
        foreach(string section in declaration[(open + 1)..close].Split(','))
        {
            Match match = Regex.Match(section.Trim(), @"^[A-Za-z_][A-Za-z0-9_]*");
            if(match.Success)
                members.Add(match.Value);
        }
        return members;
    }

    public static IReadOnlyList<HlsxAuthoringTypeMember> ReadFields(string declaration, string typeName)
    {
        string head = "struct " + typeName;
        int start = declaration.IndexOf(head, StringComparison.Ordinal);
        if(start < 0)
            return [];
        int open = declaration.IndexOf('{', start + head.Length);
        int close = open < 0 ? -1 : declaration.IndexOf('}', open + 1);
        if(close < 0)
            return [];
        List<HlsxAuthoringTypeMember> fields = [];
        foreach(Match match in FieldRegex.Matches(declaration[(open + 1)..close]))
            fields.Add(new HlsxAuthoringTypeMember(match.Groups["name"].Value, match.Groups["type"].Value, "HLSX standard-library field."));
        return fields;
    }
}
