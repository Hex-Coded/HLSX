using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Editor.Intellisense;

/// <summary>
/// Shared lexical visibility used by desktop and browser completions. This is
/// deliberately tolerant of incomplete source while the learner is typing.
/// It never treats variables from a completed function or block as visible.
/// </summary>
public sealed class HlsxLexicalScope
{
    readonly string code;
    readonly int caret;
    readonly HashSet<int> activeBraces = [];
    readonly HashSet<int> activeParens = [];
    readonly Dictionary<int, bool> cbufferBraces = [];
    readonly int[] enclosingBraces;
    readonly int[] enclosingParens;

    public int FunctionOpenBrace { get; }

    public HlsxLexicalScope(string source, int caretOffset) : this(HlsxSourceScanner.CreateSnapshot(source), caretOffset) { }

    internal HlsxLexicalScope(HlsxSourceSnapshot snapshot, int caretOffset)
    {
        code = snapshot.CodeMask;
        caret = Math.Clamp(caretOffset, 0, code.Length);
        FunctionOpenBrace = FindEnclosingFunctionBrace(code, caret);
        enclosingBraces = new int[caret];
        enclosingParens = new int[caret];
        Stack<int> braces = new();
        Stack<int> parens = new();
        for(int i = 0; i < caret; i++)
        {
            enclosingBraces[i] = braces.Count > 0 ? braces.Peek() : -1;
            enclosingParens[i] = parens.Count > 0 ? parens.Peek() : -1;
            switch(code[i])
            {
                case '{': braces.Push(i); break;
                case '}': if(braces.Count > 0) braces.Pop(); break;
                case '(': parens.Push(i); break;
                case ')': if(parens.Count > 0) parens.Pop(); break;
            }
        }
        foreach(int open in braces)
            activeBraces.Add(open);
        foreach(int open in parens)
            activeParens.Add(open);
    }

    public bool IsVisibleDeclaration(int position)
    {
        if(position < 0 || position >= caret)
            return false;
        int enclosingBrace = enclosingBraces[position];
        if(enclosingBrace < 0)
            return true; // Global declaration.
        if(IsGlobalCBuffer(enclosingBrace))
            return true; // CBuffer members are global shader parameters.
        return IsVisibleLocal(position);
    }

    public bool IsVisibleLocal(int position)
    {
        if(FunctionOpenBrace < 0 || position <= FunctionOpenBrace || position >= caret)
            return false;
        int paren = enclosingParens[position];
        if(paren >= 0 && !activeParens.Contains(paren))
            return false;
        return activeBraces.Contains(enclosingBraces[position]);
    }

    internal bool IsGlobalCBufferMember(int position) => position >= 0 && position < caret && enclosingBraces[position] >= 0 && IsGlobalCBuffer(enclosingBraces[position]);

    bool IsGlobalCBuffer(int openBrace)
    {
        // Only a root-level cbuffer exposes its members as global variables.
        int containing = enclosingBraces[openBrace];
        if(containing >= 0)
            return false;
        // Exclude this brace: including it makes begin == openBrace + 1 and
        // turns the header slice into a negative-length range.
        if(cbufferBraces.TryGetValue(openBrace, out bool isCBuffer))
            return isCBuffer;
        int end = openBrace - 1;
        int begin = end < 0 ? 0 : Math.Max(code.LastIndexOf(';', end), Math.Max(code.LastIndexOf('}', end), code.LastIndexOf('{', end))) + 1;
        string header = code[begin..openBrace].Trim();
        isCBuffer = System.Text.RegularExpressions.Regex.IsMatch(header, @"\bcbuffer\s+[a-zA-Z_]\w*", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        cbufferBraces.Add(openBrace, isCBuffer);
        return isCBuffer;
    }

    // Recognizes optional output semantics and skips nested control-flow blocks.
    static int FindEnclosingFunctionBrace(string text, int caretOffset)
    {
        int zIndex = 0;
        for(int i = caretOffset - 1; i >= 0; i--)
        {
            if(text[i] == '}') { zIndex++; continue; }
            if(text[i] != '{')
                continue;
            if(zIndex > 0) { zIndex--; continue; }

            int j = i - 1;
            while(j >= 0 && char.IsWhiteSpace(text[j]))
                j--;
            if(j < 0)
                continue;

            if(char.IsLetterOrDigit(text[j]) || text[j] == '_')
            {
                while(j >= 0 && (char.IsLetterOrDigit(text[j]) || text[j] == '_'))
                    j--;
                int beforeId = j;
                while(beforeId >= 0 && char.IsWhiteSpace(text[beforeId]))
                    beforeId--;
                if(beforeId >= 0 && text[beforeId] == ':')
                {
                    j = beforeId - 1;
                    while(j >= 0 && char.IsWhiteSpace(text[j]))
                        j--;
                }
                else
                    continue;
            }
            if(j < 0 || text[j] != ')')
                continue;

            int depth = 0;
            int k = j;
            while(k >= 0)
            {
                if(text[k] == ')')
                    depth++;
                else if(text[k] == '(' && --depth == 0)
                    break;
                k--;
            }
            if(k < 0)
                continue;

            int nameEnd = k - 1;
            while(nameEnd >= 0 && char.IsWhiteSpace(text[nameEnd]))
                nameEnd--;
            if(nameEnd < 0)
                continue;
            int nameStart = nameEnd;
            while(nameStart >= 0 && (char.IsLetterOrDigit(text[nameStart]) || text[nameStart] == '_'))
                nameStart--;
            string token = text[(nameStart + 1)..(nameEnd + 1)];
            if(token is "if" or "else" or "for" or "while" or "switch" or "do" or "pass" or "technique" or "technique10" or "technique11")
                continue;
            return i;
        }
        return -1;
    }
}
