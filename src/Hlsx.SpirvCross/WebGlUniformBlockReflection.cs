using System.Text.RegularExpressions;

namespace Hlsx.SpirvCross;

internal static class WebGlUniformBlockReflection
{
    internal static IReadOnlyList<TranslatedUniformBlock> ReadUniformBlocks(string source, byte[] spirv)
    {
        var nativeBlocks = SpirvUniformBlockReader.Read(spirv);
        List<TranslatedUniformBlock> result = [];
        foreach(Match match in UniformBlockRegex.Matches(source ?? ""))
        {
            string name = match.Groups["name"].Value;
            string instance = match.Groups["instance"].Value;
            // Several variables may share a struct type; match by variable identity.
            var candidates = nativeBlocks.Where(block => instance.Length != 0 && block.VariableName == instance).ToArray();
            if(candidates.Length == 0)
                candidates = nativeBlocks.Where(block => block.TypeName == name || block.VariableName == name).ToArray();

            int bindingPoint;
            string? sourceName = null;
            if(candidates.Length == 1)
            {
                bindingPoint = candidates[0].Binding;
                sourceName = candidates[0].VariableName;
            }
            else
            {
                // Retain explicit GLSL metadata when a compiler renames the binary
                // resource. Never guess an absent binding from declaration order.
                Match bindingMatch = BindingRegex.Match(match.Groups["layout"].Value);
                if(!bindingMatch.Success || !int.TryParse(bindingMatch.Groups["binding"].Value, out bindingPoint))
                    continue;
            }
            IReadOnlyList<string> members = ReadUniformBlockMembers(match.Groups["body"].Value);
            result.Add(new TranslatedUniformBlock(name, bindingPoint, members) { SourceName = sourceName });
        }
        return result;
    }

    static IReadOnlyList<string> ReadUniformBlockMembers(string body)
    {
        List<string> result = [];
        MatchCollection matches = UniformMemberRegex.Matches(body ?? "");
        for(int i = 0; i < matches.Count; i++)
        {
            string name = matches[i].Groups["name"].Value;
            if(!string.IsNullOrWhiteSpace(name))
                result.Add(name);
        }
        return result;
    }

    static readonly Regex UniformBlockRegex = new(@"layout\s*\((?<layout>[^)]*)\)\s*uniform\s+(?:(?:lowp|mediump|highp)\s+)?(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*\{(?<body>.*?)\}\s*(?:(?<instance>[A-Za-z_][A-Za-z0-9_]*)\s*)?;", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);

    static readonly Regex BindingRegex = new(@"\bbinding\s*=\s*(?<binding>\d+)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static readonly Regex UniformMemberRegex = new(@"(?:layout\s*\([^)]*\)\s*)?(?:(?:lowp|mediump|highp)\s+)?[A-Za-z_][A-Za-z0-9_]*\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)(?:\s*\[[^\]]+\])?\s*;", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
