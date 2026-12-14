using System.Text;
using System.Text.RegularExpressions;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.StandardLibrary;

public static class HlsxBoolToFloatNormalizer
{
    static readonly Regex FloatDeclarationWithInitializerRegex = new(@"\bfloat\s+[A-Za-z_][A-Za-z0-9_]*\s*=\s*", RegexOptions.Compiled);

    public static string Normalize(string? source)
    {
        source ??= "";
        if(source.Length == 0)
            return source;

        HashSet<string> booleanFunctions = BooleanFunctionSymbols;
        if(booleanFunctions.Count == 0)
            return source;

        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        string codeMask = snapshot.CodeMask;
        MatchCollection declarations = FloatDeclarationWithInitializerRegex.Matches(codeMask);
        if(declarations.Count == 0)
            return source;

        List<Replacement> replacements = [];

        for(int i = 0; i < declarations.Count; i++)
        {
            Match declaration = declarations[i];
            if(!snapshot.IsExecutableRange(declaration.Index, declaration.Length))
                continue;

            int expressionStart = declaration.Index + declaration.Length;
            int statementEnd = FindStatementTerminator(codeMask, expressionStart);
            if(statementEnd < 0)
                continue;

            int expressionEnd = statementEnd;
            TrimWhitespace(codeMask, ref expressionStart, ref expressionEnd);
            if(expressionEnd <= expressionStart)
                continue;

            int inspectedStart = expressionStart;
            int inspectedEnd = expressionEnd;
            StripOuterParentheses(codeMask, ref inspectedStart, ref inspectedEnd);

            if(!IsDirectBooleanFunctionCall(codeMask, inspectedStart, inspectedEnd, booleanFunctions))
                continue;

            replacements.Add(new Replacement(expressionStart, expressionEnd - expressionStart, "float(" + source.Substring(expressionStart, expressionEnd - expressionStart) + ")"));
        }

        if(replacements.Count == 0)
            return source;

        StringBuilder result = new(source);
        for(int i = replacements.Count - 1; i >= 0; i--)
        {
            Replacement replacement = replacements[i];
            _ = result.Remove(replacement.Start, replacement.Length);
            _ = result.Insert(replacement.Start, replacement.Text);
        }
        return result.ToString();
    }

    static readonly HashSet<string> BooleanFunctionSymbols = BuildBooleanFunctionSymbols();

    static HashSet<string> BuildBooleanFunctionSymbols()
    {
        HashSet<string> result = new(StringComparer.Ordinal);
        IReadOnlyList<HlsxStandardLibrarySymbol> symbols = HlsxStandardLibraryRegistry.All;

        for(int i = 0; i < symbols.Count; i++)
        {
            HlsxStandardLibrarySymbol symbol = symbols[i];
            if(symbol.Kind != HlsxStandardLibrarySymbolKind.Function || symbol.Signatures.Count == 0)
                continue;

            bool allOverloadsReturnBool = true;
            for(int signatureIndex = 0; signatureIndex < symbol.Signatures.Count; signatureIndex++)
            {
                if(ReturnsBool(symbol.Signatures[signatureIndex]))
                    continue;
                allOverloadsReturnBool = false;
                break;
            }

            if(allOverloadsReturnBool)
                _ = result.Add(symbol.Symbol);
        }

        return result;
    }

    static bool ReturnsBool(string? signature)
    {
        if(string.IsNullOrWhiteSpace(signature))
            return false;
        return signature.TrimStart().StartsWith("bool ", StringComparison.Ordinal);
    }

    static int FindStatementTerminator(string codeMask, int start)
    {
        int parenDepth = 0;
        int bracketDepth = 0;
        int braceDepth = 0;

        for(int i = start; i < codeMask.Length; i++)
        {
            char character = codeMask[i];
            switch(character)
            {
                case '(':
                    parenDepth++;
                    break;
                case ')':
                    if(parenDepth > 0)
                        parenDepth--;
                    break;
                case '[':
                    bracketDepth++;
                    break;
                case ']':
                    if(bracketDepth > 0)
                        bracketDepth--;
                    break;
                case '{':
                    braceDepth++;
                    break;
                case '}':
                    if(braceDepth > 0)
                        braceDepth--;
                    break;
                case ';' when parenDepth == 0 && bracketDepth == 0 && braceDepth == 0:
                    return i;
            }
        }

        return -1;
    }

    static void StripOuterParentheses(string codeMask, ref int start, ref int end)
    {
        while(end - start >= 2 && codeMask[start] == '(')
        {
            int close = HlsxTextStructure.FindMatchingForward(codeMask, start, end, '(', ')');
            if(close != end - 1)
                return;
            start++;
            end--;
            TrimWhitespace(codeMask, ref start, ref end);
        }
    }

    static bool IsDirectBooleanFunctionCall(string codeMask, int start, int end, HashSet<string> booleanFunctions)
    {
        int index = start;
        if(index >= end || !HlsxIdentifierSyntax.IsStart(codeMask[index]))
            return false;

        index++;
        while(index < end && HlsxIdentifierSyntax.IsPart(codeMask[index]))
            index++;

        string function = codeMask.Substring(start, index - start);
        if(!booleanFunctions.Contains(function))
            return false;

        SkipWhitespace(codeMask, ref index, end);
        if(index >= end || codeMask[index] != '(')
            return false;

        int close = HlsxTextStructure.FindMatchingForward(codeMask, index, end, '(', ')');
        if(close < 0)
            return false;

        index = close + 1;
        SkipWhitespace(codeMask, ref index, end);
        return index == end;
    }


    static void TrimWhitespace(string text, ref int start, ref int end)
    {
        while(start < end && char.IsWhiteSpace(text[start]))
            start++;
        while(end > start && char.IsWhiteSpace(text[end - 1]))
            end--;
    }

    static void SkipWhitespace(string text, ref int index, int end)
    {
        while(index < end && char.IsWhiteSpace(text[index]))
            index++;
    }


    readonly record struct Replacement(int Start, int Length, string Text);
}
