using System.Text.RegularExpressions;

namespace Hlsx.Compiler;

// SPIRV-Cross may spell an effective precision explicitly in one stage and
// inherit the same precision from the default declaration in the other.
// Normalize only shared blocks; never change their effective member precision.
internal static class WebGlUniformBlockCompatibility
{
    static readonly Regex BlockDeclaration = new(@"(?<header>\b(?:layout\s*\([^)]*\)\s*)*uniform\s+(?:(?:lowp|mediump|highp)\s+)?(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*\{)(?<body>[^}]*)(?<tail>\}\s*(?:(?<instance>[A-Za-z_][A-Za-z0-9_]*)\s*)?(?<array>(?:\[[^\]]*\]\s*)*);)", RegexOptions.CultureInvariant);
    static readonly Regex DefaultPrecision = new(@"\bprecision\s+(?<precision>lowp|mediump|highp)\s+(?<type>float|int)\s*;", RegexOptions.CultureInvariant);
    static readonly Regex NumericMember = new(@"(?<prefix>(?:^|(?<=;))\s*(?:layout\s*\([^)]*\)\s*)*)(?:(?<precision>lowp|mediump|highp)\s+)?(?<type>float|vec[234]|mat[234](?:x[234])?|int|uint|ivec[234]|uvec[234])(?=\s+[A-Za-z_])", RegexOptions.CultureInvariant);
    static readonly Regex DeclarationToken = new(@"[A-Za-z_][A-Za-z0-9_]*|[0-9]+|[^\s]", RegexOptions.CultureInvariant);

    public static bool TryNormalize(string vertex, string fragment, out string vertexSource, out string fragmentSource, out string diagnostic)
    {
        vertexSource = vertex;
        fragmentSource = fragment;
        diagnostic = "";
        HashSet<string> vertexNames = BlockDeclaration.Matches(vertex).Select(match => match.Groups["name"].Value).ToHashSet(StringComparer.Ordinal);
        HashSet<string> fragmentNames = BlockDeclaration.Matches(fragment).Select(match => match.Groups["name"].Value).ToHashSet(StringComparer.Ordinal);
        vertexNames.IntersectWith(fragmentNames);
        if(vertexNames.Count == 0)
            return true;

        string normalizedVertex = NormalizeBlocks(vertex, vertexNames, true);
        string normalizedFragment = NormalizeBlocks(fragment, vertexNames, false);
        Dictionary<string, Match> declarations = new(StringComparer.Ordinal);
        foreach(Match match in BlockDeclaration.Matches(normalizedVertex))
        {
            string name = match.Groups["name"].Value;
            if(!vertexNames.Contains(name))
                continue;
            if(!declarations.TryAdd(name, match))
            {
                diagnostic = $"Vertex stage declares uniform block '{name}' more than once.";
                return false;
            }
        }
        HashSet<string> matched = new(StringComparer.Ordinal);
        foreach(Match match in BlockDeclaration.Matches(normalizedFragment))
        {
            string name = match.Groups["name"].Value;
            if(!declarations.TryGetValue(name, out Match? vertexBlock))
                continue;
            if(!matched.Add(name) || !string.Equals(DeclarationSignature(vertexBlock), DeclarationSignature(match), StringComparison.Ordinal))
            {
                diagnostic = $"Linked stages disagree on uniform block '{name}'.\nVertex: {vertexBlock.Value}\nFragment: {match.Value}";
                return false;
            }
        }
        if(!matched.SetEquals(vertexNames))
        {
            diagnostic = "Linked stages could not reconcile every shared uniform block declaration.";
            return false;
        }
        vertexSource = normalizedVertex;
        fragmentSource = normalizedFragment;
        return true;
    }

    static string NormalizeBlocks(string source, HashSet<string> sharedNames, bool vertexStage)
    {
        return BlockDeclaration.Replace(source, match =>
        {
            if(!sharedNames.Contains(match.Groups["name"].Value))
                return match.Value;
            string? floatPrecision = vertexStage ? "highp" : null;
            string intPrecision = vertexStage ? "highp" : "mediump";
            foreach(Match precision in DefaultPrecision.Matches(source[..match.Index]))
            {
                if(precision.Groups["type"].Value == "float")
                    floatPrecision = precision.Groups["precision"].Value;
                else
                    intPrecision = precision.Groups["precision"].Value;
            }
            string body = NumericMember.Replace(match.Groups["body"].Value, member =>
            {
                if(member.Groups["precision"].Success)
                    return member.Value;
                string type = member.Groups["type"].Value;
                string? effectivePrecision = type == "float" || type.StartsWith("vec", StringComparison.Ordinal) || type.StartsWith("mat", StringComparison.Ordinal) ? floatPrecision : intPrecision;
                return effectivePrecision == null ? member.Value : member.Groups["prefix"].Value + effectivePrecision + " " + type;
            });
            return match.Groups["header"].Value + body + match.Groups["tail"].Value;
        });
    }

    static string DeclarationSignature(Match match)
    {
        // Instance identifiers can differ between stages, but named/unnamed
        // instances and their array shapes must agree. Layout, member types,
        // names, order, dimensions and effective precision remain significant.
        return Tokens(match.Groups["header"].Value + match.Groups["body"].Value) + "|" + match.Groups["instance"].Success + "|" + Tokens(match.Groups["array"].Value);
    }

    static string Tokens(string declaration) => string.Join(" ", DeclarationToken.Matches(declaration).Select(token => token.Value));
}
