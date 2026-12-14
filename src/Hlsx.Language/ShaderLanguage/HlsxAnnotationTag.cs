using System.Globalization;
using System.Text;

namespace Hlsx.Language.ShaderLanguage;

public readonly struct HlsxAnnotationTag
{
    public readonly string Name;
    public readonly string Args;
    public readonly bool HasArgs;
    public readonly string Raw;

    public HlsxAnnotationTag(string name, string args, bool hasArgs, string raw)
    {
        Name = name;
        Args = args;
        HasArgs = hasArgs;
        Raw = raw;
    }

    public bool Is(string name) => string.Equals(Name, name, StringComparison.OrdinalIgnoreCase);
}

public static class HlsxAnnotationReader
{
    public static List<HlsxAnnotationTag> ReadTags(string? source)
    {
        List<HlsxAnnotationTag> tags = [];

        if(string.IsNullOrWhiteSpace(source))
            return tags;

        for(int i = 0; i < source.Length; i++)
        {
            if(source[i] != '[')
                continue;

            int end = FindTagEnd(source, i + 1);
            if(end < 0)
                continue;

            string raw = source[(i + 1)..end].Trim();

            if(TryParseTag(raw, out HlsxAnnotationTag tag))
                tags.Add(tag);

            i = end;
        }

        return tags;
    }

    public static bool HasTag(string? source, string name)
    {
        if(string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(name))
            return false;

        return HasTagIn(ReadTags(source), name);
    }

    internal static bool HasTagIn(IReadOnlyList<HlsxAnnotationTag> tags, string name)
    {
        for(int i = 0; i < tags.Count; i++)
            if(tags[i].Is(name))
                return true;

        return false;
    }

    public static bool TryGetFirstArgs(string? source, string name, out string args)
    {
        args = "";

        if(string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(name))
            return false;

        return TryGetFirstArgsFromTags(ReadTags(source), name, out args);
    }

    internal static bool TryGetFirstArgsFromTags(IReadOnlyList<HlsxAnnotationTag> tags, string name, out string args)
    {
        args = "";
        for(int i = 0; i < tags.Count; i++)
        {
            HlsxAnnotationTag tag = tags[i];

            if(!tag.Is(name) || !tag.HasArgs)
                continue;

            args = tag.Args;
            return true;
        }

        return false;
    }

    public static List<string> GetArgs(string? source, string name)
    {
        if(string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(name))
            return [];

        return GetArgsFromTags(ReadTags(source), name);
    }

    internal static List<string> GetArgsFromTags(IReadOnlyList<HlsxAnnotationTag> tags, string name)
    {
        List<string> result = [];
        for(int i = 0; i < tags.Count; i++)
        {
            HlsxAnnotationTag tag = tags[i];

            if(tag.Is(name) && tag.HasArgs)
                result.Add(tag.Args);
        }

        return result;
    }

    public static bool TryGetFirstTwoArgs(string? source, string name, out string a, out string b)
    {
        a = "";
        b = "";

        if(!TryGetFirstArgs(source, name, out string raw))
            return false;

        return TrySplitFirstTwoArgs(raw, out a, out b);
    }

    internal static bool TryGetFirstTwoArgsFromTags(IReadOnlyList<HlsxAnnotationTag> tags, string name, out string a, out string b)
    {
        a = "";
        b = "";

        if(!TryGetFirstArgsFromTags(tags, name, out string raw))
            return false;

        return TrySplitFirstTwoArgs(raw, out a, out b);
    }

    static bool TrySplitFirstTwoArgs(string raw, out string a, out string b)
    {
        a = "";
        b = "";
        List<string> parts = SplitCsvItems(raw);

        if(parts.Count < 2)
            return false;

        a = parts[0];
        b = parts[1];
        return true;
    }

    public static List<string> SplitCsvItems(string? raw)
    {
        List<string> result = [];

        if(string.IsNullOrWhiteSpace(raw))
            return result;

        StringBuilder sb = new(raw.Length);
        bool inString = false;
        bool escaped = false;

        for(int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];

            if(escaped)
            {
                _ = sb.Append(c);
                escaped = false;
                continue;
            }

            if(c == '\\' && inString)
            {
                _ = sb.Append(c);
                escaped = true;
                continue;
            }

            if(c == '"')
            {
                _ = sb.Append(c);
                inString = !inString;
                continue;
            }

            if(c == ',' && !inString)
            {
                AddCsvItem(result, sb.ToString());
                _ = sb.Clear();
                continue;
            }

            _ = sb.Append(c);
        }

        AddCsvItem(result, sb.ToString());
        return result;
    }

    public static string TrimOptionalQuotes(string? value)
    {
        if(string.IsNullOrWhiteSpace(value))
            return "";

        string s = value.Trim();

        if(s.Length >= 2 && s[0] == '"' && s[^1] == '"')
            s = s[1..^1];

        return s.Trim();
    }

    public static string UnescapeString(string? value)
    {
        if(string.IsNullOrEmpty(value))
            return "";

        string s = TrimOptionalQuotes(value);
        StringBuilder sb = new(s.Length);

        for(int i = 0; i < s.Length; i++)
        {
            char c = s[i];

            if(c != '\\' || i >= s.Length - 1)
            {
                _ = sb.Append(c);
                continue;
            }

            char next = s[++i];

            _ = sb.Append(next switch
            {
                'n' => '\n',
                'r' => '\r',
                't' => '\t',
                '\\' => '\\',
                '"' => '"',
                _ => next
            });
        }

        return sb.ToString();
    }

    public static bool TryParseFloat(string? value, out float result)
    {
        result = 0f;

        if(string.IsNullOrWhiteSpace(value))
            return false;

        string text = value.Trim().TrimEnd('f', 'F');
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out result);
    }

    static int FindTagEnd(string source, int start)
    {
        bool inString = false;
        bool escaped = false;

        for(int i = start; i < source.Length; i++)
        {
            char c = source[i];

            if(escaped)
            {
                escaped = false;
                continue;
            }

            if(c == '\\' && inString)
            {
                escaped = true;
                continue;
            }

            if(c == '"')
            {
                inString = !inString;
                continue;
            }

            if(c == ']' && !inString)
                return i;
        }

        return -1;
    }

    static bool TryParseTag(string raw, out HlsxAnnotationTag tag)
    {
        tag = default;

        if(string.IsNullOrWhiteSpace(raw))
            return false;

        int i = 0;

        while(i < raw.Length && (char.IsLetterOrDigit(raw[i]) || raw[i] == '_'))
            i++;

        if(i <= 0)
            return false;

        string name = raw[..i].Trim();

        while(i < raw.Length && char.IsWhiteSpace(raw[i]))
            i++;

        if(i >= raw.Length)
        {
            tag = new HlsxAnnotationTag(name, "", false, raw);
            return true;
        }

        if(raw[i] != '(')
        {
            tag = new HlsxAnnotationTag(name, raw[i..].Trim(), false, raw);
            return true;
        }

        int close = FindMatchingParen(raw, i);

        if(close < 0)
            return false;

        string args = raw[(i + 1)..close].Trim();
        tag = new HlsxAnnotationTag(name, args, true, raw);
        return true;
    }

    static int FindMatchingParen(string source, int open)
    {
        bool inString = false;
        bool escaped = false;
        int zIndex = 0;

        for(int i = open; i < source.Length; i++)
        {
            char c = source[i];

            if(escaped)
            {
                escaped = false;
                continue;
            }

            if(c == '\\' && inString)
            {
                escaped = true;
                continue;
            }

            if(c == '"')
            {
                inString = !inString;
                continue;
            }

            if(inString)
                continue;

            if(c == '(')
            {
                zIndex++;
                continue;
            }

            if(c != ')')
                continue;

            zIndex--;

            if(zIndex == 0)
                return i;
        }

        return -1;
    }

    static void AddCsvItem(List<string> result, string value)
    {
        string clean = TrimOptionalQuotes(value);

        if(clean.Length > 0)
            result.Add(clean);
    }
}