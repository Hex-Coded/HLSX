using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;

namespace Hlsx.Language.Editor.Intellisense;

internal static class HlsxEditorSourceSymbolScanner
{
    public static IReadOnlyList<HlsxSourceSymbol> Scan(string source, int caret) => Scan(HlsxSourceScanner.CreateSnapshot(source), caret);

    internal static IReadOnlyList<HlsxSourceSymbol> Scan(HlsxSourceSnapshot snapshot, int caret)
    {
        string code = snapshot.CodeMask;
        int limit = Math.Clamp(caret, 0, code.Length);
        List<HlsxSourceSymbol> symbols = [];
        HashSet<string> typeAndFunctionNames = new(StringComparer.Ordinal);
        ScanTypes(code, symbols, typeAndFunctionNames);
        ScanFunctions(code, symbols, typeAndFunctionNames);
        string prefix = code[..limit];
        ScanActiveFunctionParameters(CompleteActiveScopeForScanning(prefix), limit, symbols);
        ScanDeclarations(prefix, symbols, new HlsxLexicalScope(snapshot, limit));
        return symbols;
    }

    public static bool TryResolveExpressionType(string source, int caret, string expression, out string typeName) => TryResolveExpressionType(HlsxSourceScanner.CreateSnapshot(source), caret, expression, out typeName);

    internal static bool TryResolveExpressionType(HlsxSourceSnapshot snapshot, int caret, string expression, out string typeName)
    {
        typeName = "";
        string[] path = expression.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries).Select(part => part.Trim()).ToArray();
        if(path.Length == 0)
            return false;

        IReadOnlyList<HlsxSourceSymbol> symbols = Scan(snapshot, caret);
        for(int i = symbols.Count - 1; i >= 0; i--)
        {
            HlsxSourceSymbol symbol = symbols[i];
            if(symbol.Kind != HlsxCompletionKind.Variable || !string.Equals(symbol.Name, path[0], StringComparison.Ordinal))
                continue;
            typeName = symbol.Type;
            break;
        }
        int memberStart = 1;
        if(typeName.Length == 0)
        {
            // Match the longest registered ambient path before parsing swizzles.
            for(int length = path.Length; length > 0; length--)
            {
                string candidate = string.Join(".", path, 0, length);
                if(ShaderGlobalParamRegistry.TryGetShaderSpec(candidate, out GlobalParamSpec global))
                    typeName = global.HlslType;
                else if(ShaderDrawParamRegistry.TryGetShaderSpec(candidate, out DrawParamSpec draw))
                    typeName = draw.HlslType;
                else
                    continue;
                memberStart = length;
                break;
            }
            if(typeName.Length == 0)
                return false;
        }

        for(int i = memberStart; i < path.Length; i++)
        {
            if(HlsxVectorSwizzleFacts.TryGetVectorType(typeName, out _, out _))
            {
                if(!HlsxVectorSwizzleFacts.TryGetResultType(typeName, path[i], out string swizzleType))
                    return false;
                typeName = swizzleType;
                continue;
            }

            if(HlsxAuthoringTypeIntellisenseCatalog.TryGetMembers(typeName, out IReadOnlyList<HlsxAuthoringTypeMember> generated))
            {
                HlsxAuthoringTypeMember? member = generated.FirstOrDefault(candidate => string.Equals(candidate.Name, path[i], StringComparison.Ordinal));
                if(member == null)
                    return false;
                typeName = member.Type;
                continue;
            }

            HlsxSourceTypeMember? sourceMember = GetTypeMembers(snapshot, typeName).FirstOrDefault(candidate => string.Equals(candidate.Name, path[i], StringComparison.Ordinal));
            if(sourceMember == null)
                return false;
            typeName = SubstituteGenericTypeParameter(typeName, sourceMember.Type, snapshot);
        }
        return true;
    }

    public static IReadOnlyList<HlsxSourceTypeMember> GetTypeMembers(string source, string typeName) => GetTypeMembers(HlsxSourceScanner.CreateSnapshot(source), typeName);

    internal static IReadOnlyList<HlsxSourceTypeMember> GetTypeMembers(HlsxSourceSnapshot snapshot, string typeName) => HlsxSourceStructReader.GetMembers(snapshot, typeName).Select(member => new HlsxSourceTypeMember(member.Name, member.Type)).ToArray();

    static void ScanTypes(string code, List<HlsxSourceSymbol> symbols, HashSet<string> seen)
    {
        for(int i = 0; i < code.Length; i++)
        {
            if(!HlsxIdentifierSyntax.IsStart(code[i]))
                continue;
            int start = i++;
            while(i < code.Length && HlsxIdentifierSyntax.IsPart(code[i]))
                i++;
            ReadOnlySpan<char> word = code.AsSpan(start, i - start);
            i--;
            if(!(word.SequenceEqual("struct".AsSpan()) || word.SequenceEqual("class".AsSpan()) || word.SequenceEqual("interface".AsSpan()) || word.SequenceEqual("enum".AsSpan()) || word.SequenceEqual("typealias".AsSpan())))
                continue;
            int cursor = Hlsx.Language.Analysis.HlsxSourceFunctionFacts.SkipWhitespace(code, i + 1);
            if(cursor >= code.Length || !HlsxIdentifierSyntax.IsStart(code[cursor]))
                continue;
            int nameStart = cursor++;
            while(cursor < code.Length && HlsxIdentifierSyntax.IsPart(code[cursor]))
                cursor++;
            string name = code[nameStart..cursor];
            if(seen.Add(name))
                symbols.Add(new HlsxSourceSymbol(name, name, HlsxCompletionKind.Type, name));
        }
    }

    static void ScanFunctions(string code, List<HlsxSourceSymbol> symbols, HashSet<string> seen)
    {
        for(int open = code.IndexOf('('); open >= 0; open = code.IndexOf('(', open + 1))
        {
            if(!Hlsx.Language.Analysis.HlsxSourceFunctionFacts.TryReadDeclaration(code, open, out Hlsx.Language.Analysis.HlsxSourceFunctionDeclaration? declaration) || declaration == null)
                continue;
            string signature = declaration.ReturnType + " " + declaration.Name + declaration.GenericClause + code[open..(declaration.CloseParen + 1)];
            if(seen.Add(declaration.Name))
                symbols.Add(new HlsxSourceSymbol(declaration.Name, declaration.ReturnType, HlsxCompletionKind.Function, signature));
            open = Math.Max(open, declaration.BodyOpen - 1);
        }
    }

    static string CompleteActiveScopeForScanning(string prefix)
    {
        int braceDepth = 0;
        for(int i = 0; i < prefix.Length; i++)
        {
            if(prefix[i] == '{')
                braceDepth++;
            else if(prefix[i] == '}' && braceDepth > 0)
                braceDepth--;
        }
        return braceDepth == 0 ? prefix : prefix + new string('}', braceDepth);
    }

    static void ScanActiveFunctionParameters(string code, int caret, List<HlsxSourceSymbol> symbols)
    {
        for(int open = code.IndexOf('('); open >= 0 && open < caret; open = code.IndexOf('(', open + 1))
        {
            if(!Hlsx.Language.Analysis.HlsxSourceFunctionFacts.TryReadDeclaration(code, open, out Hlsx.Language.Analysis.HlsxSourceFunctionDeclaration? declaration) || declaration == null)
                continue;
            if(declaration.BodyOpen >= caret || caret > declaration.BodyClose)
                continue;
            for(int i = 0; i < declaration.Parameters.Count; i++)
                AddVariable(declaration.Parameters[i], symbols);
        }
    }

    static void ScanDeclarations(string code, List<HlsxSourceSymbol> symbols, HlsxLexicalScope scope)
    {
        int start = 0;
        int parens = 0;
        int brackets = 0;
        for(int i = 0; i < code.Length; i++)
        {
            char c = code[i];
            if(c == ';' || c == '{' || c == '}')
            {
                if(c == ';' && scope.IsVisibleDeclaration(start))
                    AddVariableStatement(code[start..i], symbols);
                else if(c == '}' && parens == 0 && brackets == 0 && scope.IsGlobalCBufferMember(start))
                    AddVariableStatement(code[start..i], symbols);
                start = i + 1;
                parens = brackets = 0;
                continue;
            }
            if(c == '(')
                parens++;
            else if(c == ')' && parens > 0)
                parens--;
            else if(c == '[')
                brackets++;
            else if(c == ']' && brackets > 0)
                brackets--;
            else if(c == '\n' && parens == 0 && brackets == 0 && scope.IsGlobalCBufferMember(start) && IsRecoverableCBufferBoundary(code, start, i))
            {
                // Editor-only recovery for a missing semicolon before another
                // member or the closing brace. Never split a continued value.
                if(AddVariableStatement(code[start..i], symbols))
                    start = i + 1;
            }
        }
    }

    static bool IsRecoverableCBufferBoundary(string code, int start, int newline)
    {
        int end = newline - 1;
        while(end >= start && char.IsWhiteSpace(code[end]))
            end--;
        if(end < start || !(HlsxIdentifierSyntax.IsPart(code[end]) || code[end] is ')' or ']'))
            return false;
        int next = HlsxSourceFunctionFacts.SkipWhitespace(code, newline + 1);
        return next < code.Length && (code[next] == '}' || HlsxIdentifierSyntax.IsStart(code[next]));
    }

    static bool AddVariableStatement(string text, List<HlsxSourceSymbol> symbols)
    {
        string statement = text.Trim();
        if(statement.Length == 0 || statement.StartsWith("return ", StringComparison.Ordinal) || statement.StartsWith("for(", StringComparison.Ordinal) || statement.StartsWith("for (", StringComparison.Ordinal))
            return false;
        if(!Hlsx.Language.Analysis.HlsxSourceFunctionFacts.TryReadParameter(statement, out Hlsx.Language.Analysis.HlsxSourceFunctionParameter parameter))
            return false;
        if(parameter.Type.Contains('('))
            return false;
        AddVariable(parameter, symbols);
        return true;
    }

    static void AddVariable(Hlsx.Language.Analysis.HlsxSourceFunctionParameter parameter, List<HlsxSourceSymbol> symbols) => symbols.Add(new HlsxSourceSymbol(parameter.Name, parameter.Type, HlsxCompletionKind.Variable, parameter.Type + " " + parameter.Name));

    static string SubstituteGenericTypeParameter(string declaringType, string memberType, HlsxSourceSnapshot snapshot)
    {
        string definition = HlsxEditorTypeText.GetGenericTypeDefinition(declaringType);
        if(!HlsxSourceStructReader.TryFindTypeBody(snapshot.CodeMask, definition, out _, out _, out IReadOnlyList<string> parameters))
            return memberType;
        IReadOnlyList<string> arguments = HlsxSourceStructReader.ParseGenericArguments(declaringType);
        if(arguments.Count != parameters.Count)
            return memberType;
        for(int i = 0; i < parameters.Count; i++)
            if(string.Equals(memberType, parameters[i], StringComparison.Ordinal))
                return arguments[i];
        return memberType;
    }

}
