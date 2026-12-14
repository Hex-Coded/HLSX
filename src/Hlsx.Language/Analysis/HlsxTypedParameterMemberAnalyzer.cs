using System.Text.RegularExpressions;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Analysis;

/// <summary>Shared, conservative member-usage analysis for authored typed shader parameters.</summary>
internal sealed class HlsxTypedParameterMemberAnalyzer
{
    readonly string code;
    readonly Dictionary<string, List<HlsxSourceFunctionDeclaration>> functions;

    public HlsxTypedParameterMemberAnalyzer(HlsxSourceSnapshot snapshot)
    {
        code = snapshot.CodeMask;
        functions = ReadFunctions(snapshot);
    }

    public bool TryGetParameterName(string functionName, string expectedType, out string parameterName)
    {
        parameterName = "";
        if(!functions.TryGetValue(functionName, out List<HlsxSourceFunctionDeclaration>? overloads))
            return false;
        HlsxSourceFunctionDeclaration[] matching = overloads.Where(x => x.Parameters.Any(p => p.Type == expectedType)).ToArray();
        if(matching.Length != 1)
            return false;
        parameterName = matching[0].Parameters.First(p => p.Type == expectedType).Name;
        return true;
    }

    public void Visit(string functionName, string expectedType, string parameterName, HashSet<string> required, IReadOnlyList<string> fields)
    {
        VisitCore(functionName, expectedType, parameterName, required, fields, new HashSet<string>(StringComparer.Ordinal));
    }

    static Dictionary<string, List<HlsxSourceFunctionDeclaration>> ReadFunctions(HlsxSourceSnapshot snapshot)
    {
        Dictionary<string, List<HlsxSourceFunctionDeclaration>> result = new(StringComparer.Ordinal);
        string code = snapshot.CodeMask;
        for(int open = code.IndexOf('('); open >= 0; open = code.IndexOf('(', open + 1))
        {
            if(!HlsxSourceFunctionFacts.TryReadDeclaration(code, open, out HlsxSourceFunctionDeclaration? function) || function == null)
                continue;
            int nameStart = function.OpenParen - 1;
            while(nameStart >= 0 && char.IsWhiteSpace(code[nameStart]))
                nameStart--;
            nameStart -= function.Name.Length - 1;
            if(!snapshot.IsTopLevelPosition(nameStart))
                continue;
            if(!result.TryGetValue(function.Name, out List<HlsxSourceFunctionDeclaration>? overloads))
                result.Add(function.Name, overloads = []);
            overloads.Add(function);
            open = Math.Max(open, function.BodyOpen - 1);
        }
        return result;
    }

    void VisitCore(string functionName, string expectedType, string parameterName, HashSet<string> required, IReadOnlyList<string> fields, HashSet<string> visiting)
    {
        if(!functions.TryGetValue(functionName, out List<HlsxSourceFunctionDeclaration>? overloads))
        {
            required.UnionWith(fields);
            return;
        }
        HlsxSourceFunctionDeclaration[] matching = overloads.Where(x => x.Parameters.Any(p => p.Type == expectedType && p.Name == parameterName)).ToArray();
        if(matching.Length > 1) { required.UnionWith(fields); return; }
        HlsxSourceFunctionDeclaration? function = matching.FirstOrDefault();
        if(function == null)
        {
            required.UnionWith(fields);
            return;
        }
        string visitKey = function.BodyOpen.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + parameterName;
        if(!visiting.Add(visitKey))
            return;
        string body = code[(function.BodyOpen + 1)..function.BodyClose];
        string escaped = Regex.Escape(parameterName);
        foreach(Match match in Regex.Matches(body, @"\b" + escaped + @"\s*\.\s*([A-Za-z_]\w*)"))
        {
            string field = match.Groups[1].Value;
            if(fields.Contains(field, StringComparer.Ordinal))
                required.Add(field);
            else required.UnionWith(fields); // An unsupported/ambiguous access must not lose requirements.
        }

        // A parameter may be forwarded to ordinary helpers, which use their own parameter names.
        // Track exactly which parameter tokens are forwarded. Recording entire call spans
        // would hide other uses of the same parameter in sibling arguments.
        HashSet<int> forwardedParameterPositions = [];
        foreach(Match match in Regex.Matches(body, @"\b([A-Za-z_]\w*)\s*\("))
        {
            string called = match.Groups[1].Value;
            int openParen = match.Index + match.Length - 1;
            int closeParen = HlsxTextStructure.FindMatchingForward(body, openParen, '(', ')');
            if(closeParen < 0) { required.UnionWith(fields); continue; }
            IReadOnlyList<string> arguments = HlsxTextStructure.SplitTopLevel(body[(openParen + 1)..closeParen], ',');
            int argumentStart = openParen + 1;
            for(int i = 0; i < arguments.Count; i++)
            {
                string argument = arguments[i];
                int parameterPosition = argumentStart + argument.Length - argument.TrimStart().Length;
                argumentStart += argument.Length + 1;
                if(argument.Trim() != parameterName)
                {
                    // The final bare-parameter scan handles genuinely untracked expressions.
                    // Checking here would mistake nested calls such as float4(Helper(pixel), 1)
                    // for an escape of the entire pixel value.
                    continue;
                }
                forwardedParameterPositions.Add(parameterPosition);
                if(functions.TryGetValue(called, out List<HlsxSourceFunctionDeclaration>? candidates))
                {
                    HlsxSourceFunctionDeclaration[] compatible = candidates.Where(x => x.ParameterCount == arguments.Count && x.Parameters.Count == arguments.Count && x.Parameters[i].Type == expectedType).ToArray();
                    if(compatible.Length > 1) { required.UnionWith(fields); continue; }
                    HlsxSourceFunctionDeclaration? target = compatible.FirstOrDefault();
                    if(target != null)
                    {
                        VisitCore(target.Name, expectedType, target.Parameters[i].Name, required, fields, visiting);
                        continue;
                    }
                }
                required.UnionWith(fields);
            }
        }
        // Copying or otherwise escaping a whole value can hide member accesses behind an alias.
        // Widen rather than silently dropping an input. Returning the ordinary vertex parameter
        // is an established safe pattern and does not imply reads of all its members.
        foreach(Match use in Regex.Matches(body, @"\b" + escaped + @"\b"))
        {
            int after = HlsxSourceFunctionFacts.SkipWhitespace(body, use.Index + use.Length);
            if(after < body.Length && body[after] == '.')
                continue;
            string before = body[..use.Index].TrimEnd();
            if(expectedType == "MeshVertexData" && Regex.IsMatch(before, @"\breturn\s*$"))
                continue;
            if(forwardedParameterPositions.Contains(use.Index))
                continue;
            required.UnionWith(fields);
        }
        visiting.Remove(visitKey);
    }
}
