using Hlsx.Language.ShaderLanguage;
using SyntaxTools;

namespace Hlsx.Language.Editor;

public sealed class ShaderTextNestingProvider : ITextNestingProvider
{
    public TextNestingStyle NestingStyle => TextNestingStyle.Delimited;

    public bool TryCreateNewLineEdit(TextNestingEditContext context, out TextNestingEditPlan plan)
    {
        plan = default;
        string source = context.Text ?? "";
        if(context.SelectionLength != 0)
            return false;
        int caret = Math.Clamp(context.Caret, 0, source.Length);
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        string codeMask = snapshot.CodeMask;
        int lineStart = FindLineStart(source, caret);
        int lineEnd = FindLineEnd(source, caret);
        int previous = PreviousNonWhitespace(codeMask, caret - 1, lineStart);
        if(previous < lineStart || codeMask[previous] != '{')
            return false;
        string baseIndent = ReadLeadingWhitespace(source, lineStart, caret);
        string innerIndent = baseIndent + context.IndentUnit;
        int next = NextNonWhitespace(codeMask, caret, lineEnd);
        if(next < lineEnd && codeMask[next] == '}')
        {
            string inserted = "\n" + innerIndent + "\n" + baseIndent;
            plan = new TextNestingEditPlan(caret, 0, inserted, caret + 1 + innerIndent.Length);
            return true;
        }
        string normalInserted = "\n" + innerIndent;
        plan = new TextNestingEditPlan(caret, 0, normalInserted, caret + normalInserted.Length);
        return true;
    }

    public bool TryCreateCharacterEdit(TextNestingEditContext context, char character, out TextNestingEditPlan plan)
    {
        plan = default;
        if(character != '}' || context.SelectionLength != 0)
            return false;
        string source = context.Text ?? "";
        int caret = Math.Clamp(context.Caret, 0, source.Length);
        int lineStart = FindLineStart(source, caret);
        for(int i = lineStart; i < caret; i++)
            if(source[i] is not (' ' or '\t'))
                return false;
        string codeMask = HlsxSourceScanner.CreateSnapshot(source).CodeMask;
        List<int> openBraces = [];
        for(int i = 0; i < caret; i++)
        {
            if(codeMask[i] == '{')
            {
                openBraces.Add(i);
                continue;
            }
            if(codeMask[i] == '}' && openBraces.Count > 0)
                openBraces.RemoveAt(openBraces.Count - 1);
        }
        if(openBraces.Count == 0)
            return false;
        int openBrace = openBraces[^1];
        int openLineStart = FindLineStart(source, openBrace);
        string indent = ReadLeadingWhitespace(source, openLineStart, openBrace);
        string inserted = indent + character;
        plan = new TextNestingEditPlan(lineStart, caret - lineStart, inserted, lineStart + inserted.Length);
        return true;
    }

    static int FindLineStart(string text, int position)
    {
        position = Math.Clamp(position, 0, text.Length);
        int newline = position > 0 ? text.LastIndexOf('\n', position - 1) : -1;
        return newline + 1;
    }

    static int FindLineEnd(string text, int position)
    {
        position = Math.Clamp(position, 0, text.Length);
        int newline = text.IndexOf('\n', position);
        return newline < 0 ? text.Length : newline;
    }

    static string ReadLeadingWhitespace(string text, int lineStart, int limit)
    {
        int end = Math.Clamp(limit, lineStart, text.Length);
        int cursor = lineStart;
        while(cursor < end && text[cursor] is ' ' or '\t')
            cursor++;
        return text[lineStart..cursor];
    }

    static int PreviousNonWhitespace(string text, int index, int lowerBound)
    {
        while(index >= lowerBound && char.IsWhiteSpace(text[index]))
            index--;
        return index;
    }

    static int NextNonWhitespace(string text, int index, int upperBound)
    {
        int end = Math.Min(upperBound, text.Length);
        while(index < end && char.IsWhiteSpace(text[index]))
            index++;
        return index;
    }
}
