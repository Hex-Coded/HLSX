using Hlsx.Language.Analysis;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.StandardLibrary;

internal sealed class HlsxSourceCallResolver
{
    readonly Dictionary<FunctionKey, List<HlsxStandardLibraryStageFunction>> byKey = [];
    readonly Dictionary<FunctionKey, List<HlsxStandardLibraryStageFunction>> byQualifiedKey = [];
    readonly Dictionary<string, List<HlsxStandardLibraryStageFunction>> byName = new(StringComparer.Ordinal);
    readonly Dictionary<string, List<HlsxStandardLibraryStageFunction>> byQualifiedName = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, List<HlsxStandardLibraryStageFunction>> ByName => byName;
    public IReadOnlyDictionary<string, List<HlsxStandardLibraryStageFunction>> ByQualifiedName => byQualifiedName;

    public HlsxSourceCallResolver(IReadOnlyList<HlsxStandardLibraryStageFunction> functions)
    {
        foreach(HlsxStandardLibraryStageFunction function in functions)
        {
            AddIndex(byKey, new FunctionKey(function.Name, function.ParameterCount), function);
            AddIndex(byName, function.Name, function);
            AddIndex(byQualifiedKey, new FunctionKey(function.QualifiedName, function.ParameterCount), function);
            AddIndex(byQualifiedName, function.QualifiedName, function);
        }
    }

    static void AddIndex<TKey>(Dictionary<TKey, List<HlsxStandardLibraryStageFunction>> index, TKey key, HlsxStandardLibraryStageFunction function) where TKey : notnull
    {
        if(!index.TryGetValue(key, out List<HlsxStandardLibraryStageFunction>? functions))
            index[key] = functions = [];
        functions.Add(function);
    }

    public void BuildCallEdges(string code, HlsxStandardLibraryStageFunction caller, bool includeUnresolvedOverloads)
    {
        int i = caller.BodyOpen + 1;
        while(i < caller.BodyClose)
        {
            if(!HlsxIdentifierSyntax.IsStart(code[i]))
            {
                i++;
                continue;
            }
            int nameStart = i++;
            while(i < caller.BodyClose && HlsxIdentifierSyntax.IsPart(code[i]))
                i++;
            int cursor = i;
            while(cursor < caller.BodyClose && char.IsWhiteSpace(code[cursor]))
                cursor++;
            if(cursor < caller.BodyClose && code[cursor] == '<')
            {
                int genericClose = HlsxTextStructure.FindMatchingForward(code, cursor, '<', '>');
                if(genericClose < 0 || genericClose >= caller.BodyClose)
                    continue;
                cursor = genericClose + 1;
                while(cursor < caller.BodyClose && char.IsWhiteSpace(code[cursor]))
                    cursor++;
            }
            if(cursor >= caller.BodyClose || code[cursor] != '(')
                continue;

            string name = code[nameStart..i];
            int argumentCount = HlsxStandardLibraryTransform.CountCallArguments(code, cursor);
            if(argumentCount < 0)
                continue;

            if(TryReadQualifiedCallName(code, nameStart, name, out string qualifiedName, out string qualifiedRoot))
            {
                if(!HlsxSourceValueDeclarationFacts.IsDeclaredBefore(code, nameStart, caller.Parameters, caller.BodyOpen, caller.BodyClose, qualifiedRoot))
                {
                    if(TryResolveCall(code, cursor, caller, qualifiedName, argumentCount, byQualifiedKey, byQualifiedName, out HlsxStandardLibraryStageFunction? qualifiedCallee))
                        AddCallee(caller, qualifiedCallee);
                    else if(includeUnresolvedOverloads)
                        AddPossibleCallees(caller, qualifiedName, byQualifiedName);
                }
                continue;
            }

            if(caller.NamespaceName.Length > 0)
            {
                string localQualifiedName = caller.NamespaceName + "." + name;
                if(TryResolveCall(code, cursor, caller, localQualifiedName, argumentCount, byQualifiedKey, byQualifiedName, out HlsxStandardLibraryStageFunction? localCallee, out bool hadLocalCandidates))
                {
                    AddCallee(caller, localCallee);
                    continue;
                }
                if(hadLocalCandidates)
                {
                    if(includeUnresolvedOverloads)
                        AddPossibleCallees(caller, localQualifiedName, byQualifiedName);
                    continue;
                }
            }

            if(TryResolveCall(code, cursor, caller, name, argumentCount, byKey, byName, out HlsxStandardLibraryStageFunction? callee))
                AddCallee(caller, callee);
            else if(includeUnresolvedOverloads)
                AddPossibleCallees(caller, name, byName);
        }
    }

    // Preserve ambiguous overload dependencies.
    static void AddPossibleCallees(HlsxStandardLibraryStageFunction caller, string name, IReadOnlyDictionary<string, List<HlsxStandardLibraryStageFunction>> byName)
    {
        if(byName.TryGetValue(name, out List<HlsxStandardLibraryStageFunction>? candidates))
            foreach(HlsxStandardLibraryStageFunction candidate in candidates)
                AddCallee(caller, candidate);
    }

    static bool TryResolveCall(string code, int openParen, HlsxStandardLibraryStageFunction caller, string name, int argumentCount, IReadOnlyDictionary<FunctionKey, List<HlsxStandardLibraryStageFunction>> byKey, IReadOnlyDictionary<string, List<HlsxStandardLibraryStageFunction>> byName, out HlsxStandardLibraryStageFunction? callee)
    {
        return TryResolveCall(code, openParen, caller, name, argumentCount, byKey, byName, out callee, out _);
    }

    static bool TryResolveCall(string code, int openParen, HlsxStandardLibraryStageFunction caller, string name, int argumentCount, IReadOnlyDictionary<FunctionKey, List<HlsxStandardLibraryStageFunction>> byKey, IReadOnlyDictionary<string, List<HlsxStandardLibraryStageFunction>> byName, out HlsxStandardLibraryStageFunction? callee, out bool hadCandidates)
    {
        callee = null;
        hadCandidates = false;
        if(byKey.TryGetValue(new FunctionKey(name, argumentCount), out List<HlsxStandardLibraryStageFunction>? exact))
        {
            hadCandidates = true;
            if(exact.Count == 1)
            {
                callee = exact[0];
                return true;
            }
            callee = TryResolveExactSourceOverload(code, openParen, caller, exact);
            if(callee != null)
                return true;
        }
        if(byName.TryGetValue(name, out List<HlsxStandardLibraryStageFunction>? named))
        {
            hadCandidates = true;
            if(named.Count == 1)
            {
                callee = named[0];
                return true;
            }
        }
        return false;
    }

    static bool TryReadQualifiedCallName(string code, int nameStart, string name, out string qualifiedName, out string rootName)
    {
        qualifiedName = "";
        rootName = "";
        int cursor = nameStart - 1;
        while(cursor >= 0 && char.IsWhiteSpace(code[cursor]))
            cursor--;
        if(cursor < 0 || code[cursor] is not ('.' or ':'))
            return false;

        List<string> parts = [name];
        while(cursor >= 0)
        {
            if(code[cursor] == '.')
                cursor--;
            else if(code[cursor] == ':' && cursor > 0 && code[cursor - 1] == ':')
                cursor -= 2;
            else
                break;

            while(cursor >= 0 && char.IsWhiteSpace(code[cursor]))
                cursor--;
            int end = cursor + 1;
            while(cursor >= 0 && HlsxIdentifierSyntax.IsPart(code[cursor]))
                cursor--;
            int start = cursor + 1;
            if(start >= end)
                return false;
            parts.Add(code[start..end]);
            while(cursor >= 0 && char.IsWhiteSpace(code[cursor]))
                cursor--;
            if(cursor < 0 || code[cursor] is not ('.' or ':'))
                break;
        }

        parts.Reverse();
        if(parts.Count <= 1)
            return false;
        rootName = parts[0];
        qualifiedName = string.Join('.', parts);
        return true;
    }

    // Slang owns general overload resolution. This only follows a same-arity edge when lightweight source facts prove one exact parameter-type match.
    static HlsxStandardLibraryStageFunction? TryResolveExactSourceOverload(string code, int openParen, HlsxStandardLibraryStageFunction caller, IReadOnlyList<HlsxStandardLibraryStageFunction> candidates)
    {
        if(candidates.Count < 2 || caller.Parameters.Count != caller.ParameterCount)
            return null;
        int closeParen = HlsxTextStructure.FindMatchingForward(code, openParen, '(', ')');
        if(closeParen < 0)
            return null;
        IReadOnlyList<string> arguments = HlsxTextStructure.SplitTopLevel(code[(openParen + 1)..closeParen], ',');
        if(arguments.Count == 1 && arguments[0].Trim().Length == 0)
            arguments = [];
        if(arguments.Count == 0 && candidates[0].ParameterCount == 0)
            return null;
        string[] argumentTypes = new string[arguments.Count];
        for(int i = 0; i < arguments.Count; i++)
            if(!TryInferExactArgumentType(arguments[i], code, openParen, caller, out argumentTypes[i]))
                return null;
        HlsxStandardLibraryStageFunction? match = null;
        for(int candidateIndex = 0; candidateIndex < candidates.Count; candidateIndex++)
        {
            HlsxStandardLibraryStageFunction candidate = candidates[candidateIndex];
            if(candidate.Parameters.Count != argumentTypes.Length)
                continue;
            bool exact = true;
            for(int argumentIndex = 0; argumentIndex < argumentTypes.Length; argumentIndex++)
                if(!string.Equals(candidate.Parameters[argumentIndex].Type, argumentTypes[argumentIndex], StringComparison.Ordinal))
                {
                    exact = false;
                    break;
                }
            if(!exact)
                continue;
            if(match != null)
                return null;
            match = candidate;
        }
        return match;
    }

    static bool TryInferExactArgumentType(string expression, string code, int beforeIndex, HlsxStandardLibraryStageFunction caller, out string type) => HlsxSourceExactTypeFacts.TryInferExpressionType(expression, code, beforeIndex, caller.Parameters, caller.BodyOpen, caller.BodyClose, out type);

    static void AddCallee(HlsxStandardLibraryStageFunction caller, HlsxStandardLibraryStageFunction? callee)
    {
        if(callee != null && !ReferenceEquals(caller, callee) && !caller.Callees.Contains(callee))
            caller.Callees.Add(callee);
    }

    readonly record struct FunctionKey(string Name, int ParameterCount);
}
