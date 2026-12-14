using System.Globalization;

namespace Hlsx.Language.Materials;

public static class HideIfParser
{
    static readonly string[] CompareOperators =
    {
        "==",
        "!=",
        ">=",
        "<=",
        ">",
        "<"
    };

    public static HideIfNode? Parse(string? expression)
    {
        if(string.IsNullOrWhiteSpace(expression))
            return null;

        string text = expression.Trim();

        if(!HasBalancedParens(text))
            return null;

        text = TrimOuterParens(text);

        int orIndex = FindTopLevelOperator(text, "||");
        if(orIndex >= 0)
            return ParseRequiredBinary(text, orIndex, "||", isOr: true);

        int andIndex = FindTopLevelOperator(text, "&&");
        if(andIndex >= 0)
            return ParseRequiredBinary(text, andIndex, "&&", isOr: false);

        if(text.StartsWith("!", StringComparison.Ordinal))
        {
            string innerText = text.Substring(1).Trim();

            if(innerText.Length == 0)
                return null;

            HideIfNode? inner = Parse(innerText);
            return inner == null ? null : new HideIfNot { Inner = inner };
        }

        return ParseCompare(text);
    }

    static HideIfNode? ParseRequiredBinary(string text, int index, string op, bool isOr)
    {
        string leftText = text.Substring(0, index).Trim();
        string rightText = text.Substring(index + op.Length).Trim();

        if(leftText.Length == 0 || rightText.Length == 0)
            return null;

        HideIfNode? left = Parse(leftText);
        HideIfNode? right = Parse(rightText);

        return left == null || right == null
            ? null
            : isOr ? new HideIfOr { Left = left, Right = right } : new HideIfAnd { Left = left, Right = right };
    }

    static HideIfNode? ParseCompare(string text)
    {
        if(ContainsMalformedCompareOperator(text))
            return null;

        for(int i = 0; i < CompareOperators.Length; i++)
        {
            string op = CompareOperators[i];
            int index = FindTopLevelOperator(text, op);

            if(index < 0)
                continue;

            string leftText = text.Substring(0, index).Trim();
            string rightText = text.Substring(index + op.Length).Trim();

            if(leftText.Length == 0 || rightText.Length == 0)
                return null;

            if(FindAnotherTopLevelCompareOperator(text, index, op.Length))
                return null;

            HideIfOperand? left = ParseOperand(leftText);
            HideIfOperand? right = ParseOperand(rightText);

            return left == null || right == null
                ? null
                : (HideIfNode)new HideIfCompare
                {
                    Left = left.Value,
                    Operator = op,
                    Right = right.Value
                };
        }

        return null;
    }

    static HideIfOperand? ParseOperand(string text)
    {
        text = TrimQuotes(text.Trim());

        if(text.Length == 0)
            return null;

        if(string.Equals(text, "true", StringComparison.OrdinalIgnoreCase))
            return HideIfOperand.Literal(1f);

        if(string.Equals(text, "false", StringComparison.OrdinalIgnoreCase))
            return HideIfOperand.Literal(0f);

        string numeric = text.EndsWith("f", StringComparison.OrdinalIgnoreCase) ? text.Substring(0, text.Length - 1) : text;

        if(float.TryParse(numeric, NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
            return HideIfOperand.Literal(value);

        return IsReferenceName(text) ? HideIfOperand.Param(text) : null;
    }

    static bool ContainsMalformedCompareOperator(string text)
    {
        int zIndex = 0;
        bool inString = false;
        char stringQuote = '\0';

        for(int i = 0; i < text.Length; i++)
        {
            char c = text[i];

            if(inString)
            {
                if(c == stringQuote)
                    inString = false;

                continue;
            }

            if(c is '"' or '\'')
            {
                inString = true;
                stringQuote = c;
                continue;
            }

            if(c == '(')
            {
                zIndex++;
                continue;
            }

            if(c == ')')
            {
                zIndex--;
                continue;
            }

            if(zIndex != 0)
                continue;

            if(i + 1 < text.Length)
            {
                string two = text.Substring(i, 2);

                if(two is "<>" or "><" or "=>" or "=<")
                    return true;
            }
        }

        return false;
    }

    static bool FindAnotherTopLevelCompareOperator(string text, int usedIndex, int usedLength)
    {
        for(int i = 0; i < CompareOperators.Length; i++)
        {
            string op = CompareOperators[i];
            int index = 0;

            while(index <= text.Length - op.Length)
            {
                int found = FindTopLevelOperator(text.Substring(index), op);

                if(found < 0)
                    break;

                found += index;

                bool sameOperator = found == usedIndex;
                bool insideUsedOperator = found > usedIndex && found < usedIndex + usedLength;

                if(!sameOperator && !insideUsedOperator)
                    return true;

                index = found + 1;
            }
        }

        return false;
    }

    static int FindTopLevelOperator(string text, string op)
    {
        int zIndex = 0;
        bool inString = false;
        char stringQuote = '\0';

        for(int i = 0; i <= text.Length - op.Length; i++)
        {
            char c = text[i];

            if(inString)
            {
                if(c == stringQuote)
                    inString = false;

                continue;
            }

            if(c is '"' or '\'')
            {
                inString = true;
                stringQuote = c;
                continue;
            }

            if(c == '(')
            {
                zIndex++;
                continue;
            }

            if(c == ')')
            {
                zIndex--;
                continue;
            }

            if(zIndex == 0 && string.Compare(text, i, op, 0, op.Length, StringComparison.Ordinal) == 0)
                return i;
        }

        return -1;
    }

    static string TrimOuterParens(string text)
    {
        while(text.Length >= 2 && text[0] == '(' && text[text.Length - 1] == ')' && ParensWrapWholeString(text))
            text = text.Substring(1, text.Length - 2).Trim();

        return text;
    }

    static bool ParensWrapWholeString(string text)
    {
        int zIndex = 0;

        for(int i = 0; i < text.Length; i++)
        {
            if(text[i] == '(')
                zIndex++;

            if(text[i] == ')')
            {
                zIndex--;

                if(zIndex == 0 && i < text.Length - 1)
                    return false;
            }
        }

        return zIndex == 0;
    }

    static bool HasBalancedParens(string text)
    {
        int zIndex = 0;
        bool inString = false;
        char stringQuote = '\0';

        for(int i = 0; i < text.Length; i++)
        {
            char c = text[i];

            if(inString)
            {
                if(c == stringQuote)
                    inString = false;

                continue;
            }

            if(c is '"' or '\'')
            {
                inString = true;
                stringQuote = c;
                continue;
            }

            if(c == '(')
                zIndex++;

            if(c == ')')
            {
                zIndex--;

                if(zIndex < 0)
                    return false;
            }
        }

        return zIndex == 0 && !inString;
    }

    static string TrimQuotes(string value)
    {
        value = value.Trim();

        if(value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
            return value.Substring(1, value.Length - 2);

        return value.Length >= 2 && value[0] == '\'' && value[value.Length - 1] == '\'' ? value.Substring(1, value.Length - 2) : value;
    }

    static bool IsReferenceName(string text)
    {
        text = text.Trim();

        if(text.Length == 0)
            return false;

        if(!Hlsx.Language.ShaderLanguage.HlsxIdentifierSyntax.IsStart(text[0]))
            return false;

        bool lastWasDot = false;

        for(int i = 0; i < text.Length; i++)
        {
            char c = text[i];

            if(c == '.')
            {
                if(i == 0 || i == text.Length - 1 || lastWasDot)
                    return false;

                lastWasDot = true;
                continue;
            }

            if(Hlsx.Language.ShaderLanguage.HlsxIdentifierSyntax.IsPart(c))
            {
                lastWasDot = false;
                continue;
            }

            return false;
        }

        return true;
    }
}
