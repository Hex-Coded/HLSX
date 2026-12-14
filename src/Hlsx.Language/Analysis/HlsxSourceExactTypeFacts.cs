using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Analysis;

internal static class HlsxSourceExactTypeFacts
{
    public static bool TryInferExpressionType(string expression, string code, int beforeIndex, IReadOnlyList<HlsxSourceFunctionParameter> parameters, int bodyOpen, int bodyClose, out string type)
    {
        type = "";
        string value = StripOuterParentheses(expression.Trim());
        if(value.Length == 0)
            return false;
        while(value.Length > 1 && value[0] is '+' or '-' or '~')
            value = StripOuterParentheses(value[1..].TrimStart());
        if(string.Equals(value, "true", StringComparison.Ordinal) || string.Equals(value, "false", StringComparison.Ordinal))
        {
            type = "bool";
            return true;
        }
        if(TryInferLiteralType(value, out type))
            return true;
        if(TryInferConstructorType(value, out type))
            return true;
        int dot = value.IndexOf('.');
        string identifier = dot < 0 ? value : value[..dot];
        if(!IsIdentifier(identifier))
            return false;
        if(!TryGetParameterType(parameters, identifier, out string parameterType) && !TryGetLocalType(code, bodyOpen, bodyClose, beforeIndex, identifier, out parameterType))
            return false;
        if(dot < 0)
        {
            type = parameterType;
            return true;
        }
        string member = value[(dot + 1)..];
        return TryInferNumericSwizzleType(parameterType, member, out type);
    }

    static bool TryGetLocalType(string code, int bodyOpen, int bodyClose, int beforeIndex, string name, out string type)
    {
        type = "";
        int end = System.Math.Min(beforeIndex, bodyClose);
        if(end <= bodyOpen + 1)
            return false;
        List<Dictionary<string, string>> scopes = [new(StringComparer.Ordinal)];
        int statementStart = bodyOpen + 1;
        int parenDepth = 0;
        for(int i = bodyOpen + 1; i < end; i++)
        {
            char c = code[i];
            if(c == '(')
            {
                parenDepth++;
                continue;
            }
            if(c == ')')
            {
                parenDepth = System.Math.Max(0, parenDepth - 1);
                continue;
            }
            if(parenDepth != 0)
                continue;
            if(c == '{')
            {
                scopes.Add(new Dictionary<string, string>(StringComparer.Ordinal));
                statementStart = i + 1;
                continue;
            }
            if(c == '}')
            {
                if(scopes.Count > 1)
                    scopes.RemoveAt(scopes.Count - 1);
                statementStart = i + 1;
                continue;
            }
            if(c != ';')
                continue;
            if(TryReadLocalDeclaration(code[statementStart..i], out HlsxSourceFunctionParameter local))
                scopes[^1][local.Name] = HlsxSourceFunctionFacts.NormalizeTypeText(local.Type);
            statementStart = i + 1;
        }
        for(int scopeIndex = scopes.Count - 1; scopeIndex >= 0; scopeIndex--)
            if(scopes[scopeIndex].TryGetValue(name, out type))
                return true;
        type = "";
        return false;
    }

    static bool TryReadLocalDeclaration(string text, out HlsxSourceFunctionParameter local)
    {
        if(!HlsxSourceValueDeclarationFacts.TryReadLocalDeclaration(text, allowForInitializer: false, out local))
            return false;
        return IsSimpleNumericType(local.Type) || string.Equals(local.Type, "bool", StringComparison.Ordinal);
    }

    static bool TryInferLiteralType(string value, out string type)
    {
        type = "";
        string token = value.Trim();
        if(token.Length == 0 || token.Any(char.IsWhiteSpace))
            return false;
        int suffixLength = token[^1] is 'u' or 'U' or 'f' or 'F' or 'h' or 'H' ? 1 : 0;
        string number = suffixLength == 0 ? token : token[..^1];
        if(number.Length == 0)
            return false;
        bool hexadecimal = number.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
        if(hexadecimal)
        {
            if(number.Length <= 2 || number[2..].Any(c => !Uri.IsHexDigit(c)))
                return false;
        }
        else if(!double.TryParse(number, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _))
            return false;
        char suffix = suffixLength == 0 ? '\0' : token[^1];
        if(suffix is 'u' or 'U')
            type = "uint";
        else if(suffix is 'h' or 'H')
            type = "half";
        else if(suffix is 'f' or 'F' || (!hexadecimal && (number.Contains('.') || number.IndexOf('e') >= 0 || number.IndexOf('E') >= 0)))
            type = "float";
        else
            type = "int";
        return true;
    }

    static bool TryInferConstructorType(string value, out string type)
    {
        type = "";
        int open = value.IndexOf('(');
        if(open <= 0)
            return false;
        int close = HlsxTextStructure.FindMatchingForward(value, open, '(', ')');
        if(close != value.Length - 1)
            return false;
        string candidate = HlsxSourceFunctionFacts.NormalizeTypeText(value[..open]);
        if(!IsSimpleNumericType(candidate) && !string.Equals(candidate, "bool", StringComparison.Ordinal))
            return false;
        type = candidate;
        return true;
    }

    static bool TryGetParameterType(IReadOnlyList<HlsxSourceFunctionParameter> parameters, string name, out string type)
    {
        for(int i = 0; i < parameters.Count; i++)
            if(string.Equals(parameters[i].Name, name, StringComparison.Ordinal))
            {
                type = parameters[i].Type;
                return true;
            }
        type = "";
        return false;
    }

    static bool TryInferNumericSwizzleType(string sourceType, string member, out string type)
    {
        type = "";
        return HlsxVectorSwizzleFacts.TryGetVectorType(sourceType, out string scalar, out int width) && width > 1 && IsSimpleNumericScalar(scalar) && HlsxVectorSwizzleFacts.TryGetResultType(sourceType, member, out type);
    }

    static string StripOuterParentheses(string value)
    {
        string result = value;
        while(result.Length >= 2 && result[0] == '(')
        {
            int close = HlsxTextStructure.FindMatchingForward(result, 0, '(', ')');
            if(close != result.Length - 1)
                break;
            result = result[1..^1].Trim();
        }
        return result;
    }

    static bool IsIdentifier(string value)
    {
        if(value.Length == 0 || !HlsxIdentifierSyntax.IsStart(value[0]))
            return false;
        for(int i = 1; i < value.Length; i++)
            if(!HlsxIdentifierSyntax.IsPart(value[i]))
                return false;
        return true;
    }

    static bool IsSimpleNumericType(string type)
    {
        string normalized = HlsxSourceFunctionFacts.NormalizeTypeText(type);
        if(IsSimpleNumericScalar(normalized))
            return true;
        return normalized.Length > 1 && normalized[^1] is >= '2' and <= '4' && IsSimpleNumericScalar(normalized[..^1]);
    }

    static bool IsSimpleNumericScalar(string type) => type is "int" or "uint" or "half" or "float" or "double";
}
