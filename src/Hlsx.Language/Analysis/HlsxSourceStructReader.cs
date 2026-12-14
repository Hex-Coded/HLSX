using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Analysis;

internal sealed record HlsxStructMember(string Name, string Type, bool IsProperty = false);

/// <summary>Shared struct-field discovery used by both shader analysis and editor IntelliSense.</summary>
internal static class HlsxSourceStructReader
{
    internal static bool IsDeclaredStruct(HlsxSourceSnapshot snapshot, string typeName)
    {
        string code = snapshot.CodeMask;
        const string keyword = "struct";
        for(int start = code.IndexOf(keyword, StringComparison.Ordinal); start >= 0; start = code.IndexOf(keyword, start + keyword.Length, StringComparison.Ordinal))
        {
            if(start > 0 && HlsxIdentifierSyntax.IsPart(code[start - 1]))
                continue;
            int afterKeyword = start + keyword.Length;
            if(afterKeyword < code.Length && HlsxIdentifierSyntax.IsPart(code[afterKeyword]))
                continue;
            if(!snapshot.IsTopLevelPosition(start))
                continue;
            int nameStart = HlsxSourceFunctionFacts.SkipWhitespace(code, afterKeyword);
            int nameEnd = nameStart;
            while(nameEnd < code.Length && HlsxIdentifierSyntax.IsPart(code[nameEnd]))
                nameEnd++;
            if(nameStart < nameEnd && string.Equals(code[nameStart..nameEnd], typeName, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    internal static IReadOnlyList<HlsxStructMember> GetMembers(HlsxSourceSnapshot snapshot, string typeName)
    {
        string code = snapshot.CodeMask;
        string definitionName = GetGenericTypeDefinition(typeName);
        if(definitionName.Length == 0)
            return [];

        if(!TryFindTypeBody(code, definitionName, out int bodyOpen, out int bodyClose, out IReadOnlyList<string> genericParameters))
            return [];

        Dictionary<string, HlsxStructMember> members = new(StringComparer.Ordinal);
        string body = code[(bodyOpen + 1)..bodyClose];
        int statementStart = 0;
        int braceDepth = 0;
        int parenDepth = 0;
        for(int i = 0; i < body.Length; i++)
        {
            if(braceDepth == 0 && parenDepth == 0 && IsIdentifierToken(body, i, "property") && TryReadPropertyDeclaration(body, i, out HlsxStructMember property, out int propertyBodyClose))
            {
                members[property.Name] = property;
                i = propertyBodyClose;
                statementStart = i + 1;
                continue;
            }

            char c = body[i];
            if(c == '{')
                braceDepth++;
            else if(c == '}')
                braceDepth = Math.Max(0, braceDepth - 1);
            else if(c == '(')
                parenDepth++;
            else if(c == ')')
                parenDepth = Math.Max(0, parenDepth - 1);
            else if(c == ';' && braceDepth == 0 && parenDepth == 0)
            {
                AddFieldStatement(body[statementStart..i], members);
                statementStart = i + 1;
            }
        }

        IReadOnlyList<string> arguments = ParseGenericArguments(typeName);
        if(genericParameters.Count == 0 || arguments.Count != genericParameters.Count)
            return members.Values.ToArray();

        Dictionary<string, string> substitutions = new(StringComparer.Ordinal);
        for(int i = 0; i < genericParameters.Count; i++)
            substitutions[genericParameters[i]] = arguments[i];
        return members.Values.Select(member => substitutions.TryGetValue(member.Type, out string? concrete) ? member with { Type = concrete } : member).ToArray();
    }

    internal static bool TryFindTypeBody(string code, string typeName, out int bodyOpen, out int bodyClose, out IReadOnlyList<string> genericParameters)
    {
        bodyOpen = -1;
        bodyClose = -1;
        genericParameters = [];
        string[] keywords = ["struct", "class"];
        foreach(string keyword in keywords)
        {
            int search = 0;
            while((search = code.IndexOf(keyword, search, StringComparison.Ordinal)) >= 0)
            {
                if(search > 0 && HlsxIdentifierSyntax.IsPart(code[search - 1])) { search += keyword.Length; continue; }
                int cursor = Hlsx.Language.Analysis.HlsxSourceFunctionFacts.SkipWhitespace(code, search + keyword.Length);
                if(cursor >= code.Length || !HlsxIdentifierSyntax.IsStart(code[cursor])) { search += keyword.Length; continue; }
                int nameStart = cursor++;
                while(cursor < code.Length && HlsxIdentifierSyntax.IsPart(code[cursor]))
                    cursor++;
                if(!string.Equals(code[nameStart..cursor], typeName, StringComparison.Ordinal)) { search = cursor; continue; }
                cursor = Hlsx.Language.Analysis.HlsxSourceFunctionFacts.SkipWhitespace(code, cursor);
                List<string> parameters = [];
                if(cursor < code.Length && code[cursor] == '<')
                {
                    int closeAngle = HlsxTextStructure.FindMatchingForward(code, cursor, '<', '>');
                    if(closeAngle < 0)
                        return false;
                    foreach(string parameter in HlsxTextStructure.SplitTopLevel(code[(cursor + 1)..closeAngle], ','))
                    {
                        string trimmed = parameter.Trim();
                        if(trimmed.Length > 0)
                            parameters.Add(trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0]);
                    }
                    cursor = Hlsx.Language.Analysis.HlsxSourceFunctionFacts.SkipWhitespace(code, closeAngle + 1);
                }
                while(cursor < code.Length && code[cursor] != '{' && code[cursor] != ';')
                    cursor++;
                if(cursor >= code.Length || code[cursor] != '{')
                    return false;
                bodyOpen = cursor;
                bodyClose = HlsxTextStructure.FindMatchingForward(code, bodyOpen, '{', '}');
                if(bodyClose < 0)
                    return false;
                genericParameters = parameters;
                return true;
            }
        }
        return false;
    }

    static bool TryReadPropertyDeclaration(string body, int propertyStart, out HlsxStructMember property, out int bodyClose)
    {
        property = null!;
        bodyClose = -1;
        int cursor = Hlsx.Language.Analysis.HlsxSourceFunctionFacts.SkipWhitespace(body, propertyStart + "property".Length);
        int bodyOpen = cursor;
        int angleDepth = 0;
        for(; bodyOpen < body.Length; bodyOpen++)
        {
            char c = body[bodyOpen];
            if(c == '<')
                angleDepth++;
            else if(c == '>')
                angleDepth = Math.Max(0, angleDepth - 1);
            else if(c == '{' && angleDepth == 0)
                break;
            else if(c == ';' && angleDepth == 0)
                return false;
        }
        if(bodyOpen >= body.Length || body[bodyOpen] != '{')
            return false;

        string header = body[cursor..bodyOpen].Trim();
        if(header.Length == 0)
            return false;
        string type;
        string name;
        int colon = HlsxTextStructure.FindTopLevel(header, ':');
        if(colon >= 0)
        {
            name = header[..colon].Trim();
            type = header[(colon + 1)..].Trim();
            if(!IsIdentifier(name) || type.Length == 0)
                return false;
        }
        else if(!Hlsx.Language.Analysis.HlsxSourceFunctionFacts.TrySplitTypeAndName(header, out type, out name))
            return false;

        bodyClose = HlsxTextStructure.FindMatchingForward(body, bodyOpen, '{', '}');
        if(bodyClose < 0)
            return false;
        property = new HlsxStructMember(name, type, true);
        return true;
    }

    static bool IsIdentifierToken(string text, int start, string token)
    {
        if(start < 0 || start + token.Length > text.Length || !text.AsSpan(start, token.Length).SequenceEqual(token.AsSpan()))
            return false;
        if(start > 0 && HlsxIdentifierSyntax.IsPart(text[start - 1]))
            return false;
        int end = start + token.Length;
        return end >= text.Length || !HlsxIdentifierSyntax.IsPart(text[end]);
    }

    static bool IsIdentifier(string text)
    {
        if(string.IsNullOrEmpty(text) || !HlsxIdentifierSyntax.IsStart(text[0]))
            return false;
        for(int i = 1; i < text.Length; i++)
            if(!HlsxIdentifierSyntax.IsPart(text[i]))
                return false;
        return true;
    }

    static void AddFieldStatement(string text, Dictionary<string, HlsxStructMember> members)
    {
        string statement = text.Trim();
        if(statement.Length == 0 || statement.Contains('('))
            return;
        int equals = HlsxTextStructure.FindTopLevel(statement, '=');
        if(equals >= 0)
            statement = statement[..equals].TrimEnd();
        int colon = HlsxTextStructure.FindTopLevel(statement, ':');
        if(colon >= 0)
            statement = statement[..colon].TrimEnd();
        if(!Hlsx.Language.Analysis.HlsxSourceFunctionFacts.TrySplitTypeAndName(statement, out string type, out string name))
            return;
        members[name] = new HlsxStructMember(name, type);
    }

    internal static IReadOnlyList<string> ParseGenericArguments(string typeName)
    {
        int open = typeName.IndexOf('<');
        if(open < 0)
            return [];
        int close = HlsxTextStructure.FindMatchingForward(typeName, open, '<', '>');
        if(close < 0)
            return [];
        return HlsxTextStructure.SplitTopLevel(typeName[(open + 1)..close], ',').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
    }
    static string GetGenericTypeDefinition(string typeName)
    {
        string text = typeName.Trim();
        int generic = text.IndexOf('<');
        return generic < 0 ? text : text[..generic].Trim();
    }
}
