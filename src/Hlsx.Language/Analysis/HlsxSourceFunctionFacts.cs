using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Analysis;

internal static class HlsxSourceFunctionFacts
{
    static readonly string[] ParameterModifiers = ["in", "out", "inout", "const", "ref", "uniform", "precise", "nointerpolation", "noperspective", "centroid", "sample", "linear"];

    public static bool TryReadDeclaration(string code, int openParen, out HlsxSourceFunctionDeclaration? declaration)
    {
        declaration = null;
        int closeParen = HlsxTextStructure.FindMatchingForward(code, openParen, '(', ')');
        if(closeParen < 0)
            return false;

        int cursor = openParen - 1;
        while(cursor >= 0 && char.IsWhiteSpace(code[cursor]))
            cursor--;
        string genericClause = "";
        if(cursor >= 0 && code[cursor] == '>')
        {
            int genericOpen = HlsxTextStructure.FindMatchingBackward(code, cursor, '<', '>');
            if(genericOpen < 0)
                return false;
            genericClause = code[genericOpen..openParen].Trim();
            cursor = genericOpen - 1;
            while(cursor >= 0 && char.IsWhiteSpace(code[cursor]))
                cursor--;
        }

        int nameEnd = cursor + 1;
        while(cursor >= 0 && HlsxIdentifierSyntax.IsPart(code[cursor]))
            cursor--;
        int nameStart = cursor + 1;
        if(nameStart >= nameEnd)
            return false;
        string name = code[nameStart..nameEnd];
        if(name is "if" or "for" or "while" or "switch" or "return")
            return false;

        cursor = nameStart - 1;
        while(cursor >= 0 && char.IsWhiteSpace(code[cursor]))
            cursor--;
        int returnTypeEnd = cursor + 1;
        while(cursor >= 0 && IsTypeTextChar(code[cursor]))
            cursor--;
        string returnType = code[(cursor + 1)..returnTypeEnd].Trim();
        if(returnType.Length == 0 || returnType.EndsWith(".", StringComparison.Ordinal))
            return false;

        int bodyOpen = SkipWhitespace(code, closeParen + 1);
        while(bodyOpen < code.Length && code[bodyOpen] != '{' && code[bodyOpen] != ';')
            bodyOpen++;
        if(bodyOpen >= code.Length || code[bodyOpen] != '{')
            return false;
        int bodyClose = HlsxTextStructure.FindMatchingForward(code, bodyOpen, '{', '}');
        if(bodyClose < 0)
            return false;

        string parameterText = code[(openParen + 1)..closeParen].Trim();
        int parameterCount = 0;
        IReadOnlyList<HlsxSourceFunctionParameter> parameters = [];
        if(parameterText.Length > 0 && !string.Equals(parameterText, "void", StringComparison.Ordinal))
        {
            IReadOnlyList<string> parts = HlsxTextStructure.SplitTopLevel(parameterText, ',');
            parameterCount = parts.Count;
            List<HlsxSourceFunctionParameter> parsed = new(parts.Count);
            for(int i = 0; i < parts.Count; i++)
                if(TryReadParameter(parts[i], out HlsxSourceFunctionParameter parameter))
                    parsed.Add(parameter);
            parameters = parsed;
        }

        declaration = new HlsxSourceFunctionDeclaration(name, returnType, genericClause, parameterCount, parameters, openParen, closeParen, bodyOpen, bodyClose);
        return true;
    }

    public static bool TryReadParameter(string text, out HlsxSourceFunctionParameter parameter)
    {
        parameter = default;
        string value = text.Trim();
        if(value.Length == 0 || string.Equals(value, "void", StringComparison.Ordinal))
            return false;
        int semantic = HlsxTextStructure.FindTopLevel(value, ':');
        int defaultValue = HlsxTextStructure.FindTopLevel(value, '=');
        int suffixStart = semantic < 0 ? defaultValue : defaultValue < 0 ? semantic : System.Math.Min(semantic, defaultValue);
        if(suffixStart >= 0)
            value = value[..suffixStart].TrimEnd();
        bool removed;
        do
        {
            removed = false;
            for(int i = 0; i < ParameterModifiers.Length; i++)
            {
                string modifier = ParameterModifiers[i];
                if(value.Length <= modifier.Length || value[modifier.Length] != ' ' || !value.AsSpan(0, modifier.Length).SequenceEqual(modifier.AsSpan()))
                    continue;
                value = value[(modifier.Length + 1)..].TrimStart();
                removed = true;
                break;
            }
        } while(removed);
        if(!TrySplitTypeAndName(value, out string type, out string name))
            return false;
        parameter = new HlsxSourceFunctionParameter(type.Trim(), name);
        return parameter.Type.Length > 0;
    }

    public static bool TrySplitTypeAndName(string text, out string type, out string name)
    {
        type = "";
        name = "";
        int cursor = text.Length - 1;
        while(cursor >= 0 && char.IsWhiteSpace(text[cursor]))
            cursor--;
        int nameEnd = cursor + 1;
        while(cursor >= 0 && HlsxIdentifierSyntax.IsPart(text[cursor]))
            cursor--;
        int nameStart = cursor + 1;
        if(nameStart >= nameEnd)
            return false;
        name = text[nameStart..nameEnd];
        type = text[..nameStart].Trim();
        return type.Length > 0;
    }

    public static string NormalizeTypeText(string value)
    {
        int length = value.Length;
        for(int i = 0; i < value.Length; i++)
            if(char.IsWhiteSpace(value[i]))
                length--;

        if(length == value.Length)
            return value;

        return string.Create(length, value, static (destination, text) =>
        {
            int index = 0;
            for(int i = 0; i < text.Length; i++)
                if(!char.IsWhiteSpace(text[i]))
                    destination[index++] = text[i];
        });
    }

    public static int SkipWhitespace(string text, int index)
    {
        while(index < text.Length && char.IsWhiteSpace(text[index]))
            index++;
        return index;
    }

    static bool IsTypeTextChar(char c) => HlsxIdentifierSyntax.IsPart(c) || char.IsWhiteSpace(c) || c is '<' or '>' or ',' or ':' or '*';
}
