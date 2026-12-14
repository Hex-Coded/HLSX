namespace Hlsx.Language.ShaderLanguage;

internal static class HlsxTextStructure
{
    public static int FindMatchingForward(string? text, int open, char openCharacter, char closeCharacter)
    {
        return FindMatchingForward(text, open, text?.Length ?? 0, openCharacter, closeCharacter);
    }

    public static int FindMatchingForward(string? text, int open, int limit, char openCharacter, char closeCharacter)
    {
        if(string.IsNullOrEmpty(text) || open < 0 || open >= text.Length || text[open] != openCharacter)
            return -1;

        int end = Math.Clamp(limit, 0, text.Length);
        if(open >= end)
            return -1;

        int depth = 0;
        for(int i = open; i < end; i++)
        {
            if(text[i] == openCharacter)
                depth++;
            else if(text[i] == closeCharacter && --depth == 0)
                return i;
        }

        return -1;
    }

    public static int FindMatchingBackward(string? text, int close, char openCharacter, char closeCharacter)
    {
        if(string.IsNullOrEmpty(text) || close < 0 || close >= text.Length || text[close] != closeCharacter)
            return -1;

        int depth = 0;
        for(int i = close; i >= 0; i--)
        {
            if(text[i] == closeCharacter)
                depth++;
            else if(text[i] == openCharacter && --depth == 0)
                return i;
        }

        return -1;
    }

    public static IReadOnlyList<string> SplitTopLevel(string? text, char separator)
    {
        text ??= "";
        List<string> parts = [];
        int start = 0;
        for(int index = FindTopLevel(text, start, separator); index >= 0; index = FindTopLevel(text, start, separator))
        {
            parts.Add(text[start..index]);
            start = index + 1;
        }

        parts.Add(text[start..]);
        return parts;
    }

    public static int FindTopLevel(string? text, char token)
    {
        if(string.IsNullOrEmpty(text))
            return -1;

        return FindTopLevel(text, 0, token);
    }

    static int FindTopLevel(string text, int start, char token)
    {
        int angle = 0;
        int paren = 0;
        int bracket = 0;
        for(int i = start; i < text.Length; i++)
        {
            char c = text[i];
            if(c == '<')
                angle++;
            else if(c == '>')
                angle = Math.Max(0, angle - 1);
            else if(c == '(')
                paren++;
            else if(c == ')')
                paren = Math.Max(0, paren - 1);
            else if(c == '[')
                bracket++;
            else if(c == ']')
                bracket = Math.Max(0, bracket - 1);
            else if(c == token && angle == 0 && paren == 0 && bracket == 0)
                return i;
        }

        return -1;
    }
}
