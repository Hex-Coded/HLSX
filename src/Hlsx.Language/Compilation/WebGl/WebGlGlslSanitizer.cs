using System.Text.RegularExpressions;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Compilation.WebGl;

public static class WebGlGlslSanitizer
{
    const string FragmentCoordinateBridgeName = "HlslxTopLeftFragCoord";

    public static string NormalizeFragment(string source) => NormalizeFragmentCoordinates(NormalizeUniformLayouts(source));

    public static (string VertexSource, string FragmentSource) NormalizeVertexFragment(string vertexSource, string fragmentSource)
    {
        string vertex = NormalizeVertexBuiltins(NormalizeUniformLayouts(vertexSource));
        string fragment = NormalizeFragment(fragmentSource);
        IReadOnlyList<StageVarying> outputs = ReadStageVaryings(vertex, "out");
        IReadOnlyList<StageVarying> inputs = ReadStageVaryings(fragment, "in");
        HashSet<string> claimedOutputs = new(StringComparer.Ordinal);

        foreach(StageVarying input in inputs)
        {
            StageVarying[] candidates = outputs.Where(output => input.Location is not null && output.Location == input.Location || input.Location is null && output.Name == input.Name).ToArray();
            if(candidates.Length == 0)
                throw new InvalidOperationException($"Fragment varying '{input.Name}' has no matching vertex output (location {input.Location?.ToString() ?? "unspecified"}).");
            if(candidates.Length != 1)
                throw new InvalidOperationException($"Fragment varying '{input.Name}' matches multiple vertex outputs.");
            StageVarying output = candidates[0];
            if(!claimedOutputs.Add(output.Name))
                throw new InvalidOperationException($"Vertex varying '{output.Name}' was matched to more than one fragment input.");
            if(output.Type != input.Type || output.Array != input.Array || output.Interpolation != input.Interpolation)
                throw new InvalidOperationException($"Vertex varying '{output.Name}' and fragment varying '{input.Name}' have incompatible type or interpolation.");
            if(output.Name == input.Name)
                continue;
            if(Regex.IsMatch(vertex, $@"\b{Regex.Escape(input.Name)}\b", RegexOptions.CultureInvariant))
                throw new InvalidOperationException($"Cannot reconcile varying '{output.Name}' because '{input.Name}' already exists in the vertex shader.");
            vertex = Regex.Replace(vertex, $@"\b{Regex.Escape(output.Name)}\b", _ => input.Name, RegexOptions.CultureInvariant);
        }

        return (StripVaryingLocations(vertex, "out"), StripVaryingLocations(fragment, "in"));
    }

    static string NormalizeUniformLayouts(string? source)
    {
        return UniformLayoutRegex.Replace(source ?? "", match =>
        {
            string[] retainedItems = match.Groups["items"].Value.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(item => item.Trim()).Where(item => item.Length != 0).Where(item => !item.StartsWith("binding", StringComparison.OrdinalIgnoreCase) && !item.StartsWith("set", StringComparison.OrdinalIgnoreCase)).ToArray();

            return retainedItems.Length == 0 ? "uniform" : $"layout({string.Join(", ", retainedItems)}) uniform";
        });
    }

    static string NormalizeVertexBuiltins(string source)
    {
        // Generated HLSX geometry uses zero-based WebGL drawArrays/drawArraysInstanced.
        // Rewrite only complete index/base expressions; isolated base offsets are not
        // representable by the current WebGL draw contract and remain errors.
        string normalized = SpirvCrossBaseInstanceShimRegex.Replace(source, "");
        normalized = VulkanVertexIndexRegex.Replace(normalized, "gl_VertexID");
        normalized = VulkanInstanceIndexRegex.Replace(normalized, "gl_InstanceID");
        normalized = SpirvCrossInstanceIndexRegex.Replace(normalized, "gl_InstanceID");
        normalized = DirectBaseInstanceIndexRegex.Replace(normalized, "gl_InstanceID");

        normalized = Regex.Replace(normalized, @"\bgl_VertexIndex\b", "gl_VertexID", RegexOptions.CultureInvariant);
        normalized = Regex.Replace(normalized, @"\bgl_InstanceIndex\b", "gl_InstanceID", RegexOptions.CultureInvariant);
        Match unsupported = UnsupportedVertexBuiltinRegex.Match(normalized);
        if(unsupported.Success)
        {
            int lineStart = normalized.LastIndexOf('\n', unsupported.Index) + 1;
            int lineEnd = normalized.IndexOf('\n', unsupported.Index);
            if(lineEnd < 0)
                lineEnd = normalized.Length;
            string offendingLine = normalized[lineStart..lineEnd].Trim();
            if(offendingLine.Length > 180)
                offendingLine = offendingLine[..180] + "...";
            throw new InvalidOperationException($"Vertex shader uses '{unsupported.Value}', which is not supported by the current WebGL 2 draw contract. Generated GLSL: {offendingLine}");
        }
        // Only remove extension guards with a recognized, inert body. An
        // unrecognized guard must not silently become valid GLSL ES 3.00.
        normalized = SpirvCrossDrawParametersExtensionBlockRegex.Replace(normalized, "");
        if(SpirvCrossDrawParametersExtensionConditionRegex.IsMatch(normalized))
            throw new InvalidOperationException("Vertex shader contains an unrecognized draw-parameters extension guard, which is not supported by WebGL 2.");
        normalized = SpirvCrossDrawParametersExtensionRegex.Replace(normalized, "");
        return normalized;
    }

    static IReadOnlyList<StageVarying> ReadStageVaryings(string source, string direction)
    {
        List<StageVarying> result = [];
        foreach(Match match in StageVaryingRegex.Matches(source))
        {
            if(match.Groups["direction"].Value != direction)
                continue;
            Match location = VaryingLocationRegex.Match(match.Groups["layouts"].Value);
            int? slot = location.Success ? int.Parse(location.Groups["location"].Value, System.Globalization.CultureInfo.InvariantCulture) : null;
            string qualifiers = match.Groups["qualifiers"].Value + match.Groups["postQualifiers"].Value;
            string type = match.Groups["type"].Value;
            string interpolation = Regex.IsMatch(qualifiers, @"\bflat\b") || IsIntegralVarying(type) ? "flat" : Regex.IsMatch(qualifiers, @"\bnoperspective\b") ? "noperspective" : "smooth";
            string array = Regex.Replace(match.Groups["array"].Value, @"\s+", "");
            result.Add(new StageVarying(match.Groups["name"].Value, type, array, slot, interpolation));
        }
        return result;
    }

    static bool IsIntegralVarying(string type) => type is "int" or "uint" or "bool" or "ivec2" or "ivec3" or "ivec4" or "uvec2" or "uvec3" or "uvec4" or "bvec2" or "bvec3" or "bvec4";

    static string StripVaryingLocations(string source, string direction)
    {
        return StageVaryingRegex.Replace(source, match =>
        {
            if(match.Groups["direction"].Value != direction)
                return match.Value;
            List<string> retainedLayouts = [];
            foreach(Match layout in VaryingLayoutRegex.Matches(match.Groups["layouts"].Value))
            {
                string[] items = layout.Groups["items"].Value.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(item => item.Trim()).Where(item => item.Length != 0).Where(item => !VaryingLocationItemRegex.IsMatch(item)).ToArray();
                if(items.Length > 0)
                    retainedLayouts.Add($"layout({string.Join(", ", items)}) ");
            }
            string qualifiers = match.Groups["qualifiers"].Value;
            string postQualifiers = match.Groups["postQualifiers"].Value;
            if(IsIntegralVarying(match.Groups["type"].Value) && !Regex.IsMatch(qualifiers + postQualifiers, @"\bflat\b"))
                qualifiers = "flat " + qualifiers;
            return $"{match.Groups["indent"].Value}{string.Concat(retainedLayouts)}{qualifiers}{direction} {postQualifiers}{match.Groups["type"].Value} {match.Groups["name"].Value}{match.Groups["array"].Value};";
        });
    }

    sealed record StageVarying(string Name, string Type, string Array, int? Location, string Interpolation);

    static string NormalizeFragmentCoordinates(string source)
    {
        if(source.Contains(FragmentCoordinateBridgeName, StringComparison.Ordinal) || !FragmentCoordinateRegex.IsMatch(source))
            return source;

        string rewritten = FragmentCoordinateRegex.Replace(source, $"{FragmentCoordinateBridgeName}()");
        int insertionIndex = FindHeaderEnd(rewritten);
        return rewritten.Insert(insertionIndex, BuildFragmentCoordinateBridge());
    }

    static string BuildFragmentCoordinateBridge()
    {
        string yExpression = HlsxScreenSpaceConvention.ToAuthorPixelYExpression("gl_FragCoord.y", "hlslxViewportHeight", HlsxScreenOrigin.BottomLeft);

        return $$"""
            uniform highp float hlslxViewportHeight;

            highp vec4 HlslxTopLeftFragCoord()
            {
                return vec4(gl_FragCoord.x, {{yExpression}}, gl_FragCoord.zw);
            }

            """;
    }

    static int FindHeaderEnd(string source)
    {
        int index = 0;

        while(index < source.Length)
        {
            int lineEnd = source.IndexOf('\n', index);
            int nextIndex = lineEnd < 0 ? source.Length : lineEnd + 1;
            int contentLength = lineEnd < 0 ? source.Length - index : lineEnd - index;
            string line = source.Substring(index, contentLength).Trim();

            if(line.Length != 0 && !line.StartsWith('#') && !line.StartsWith("precision ", StringComparison.Ordinal))
                break;

            index = nextIndex;
        }

        return index;
    }

    static readonly Regex StageVaryingRegex = new(@"^(?<indent>[ \t]*)(?<layouts>(?:layout\s*\([^()\r\n]*\)\s*)*)(?<qualifiers>(?:(?:flat|smooth|noperspective|centroid|sample|invariant|precise|highp|mediump|lowp)\s+)*)(?<direction>in|out)\s+(?<postQualifiers>(?:(?:flat|smooth|noperspective|centroid|sample|highp|mediump|lowp)\s+)*)(?<type>[A-Za-z_]\w*)\s+(?<name>[A-Za-z_]\w*)(?<array>(?:\s*\[\s*\d*\s*\])*)\s*;", RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    static readonly Regex VaryingLayoutRegex = new(@"layout\s*\((?<items>[^)]*)\)", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    static readonly Regex VaryingLocationRegex = new(@"\blocation\s*=\s*(?<location>\d+)\b", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    static readonly Regex VaryingLocationItemRegex = new(@"^location\s*=", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    static readonly Regex UnsupportedVertexBuiltinRegex = new(@"\b(?:gl_(?:BaseVertex|BaseInstance|DrawID)(?:ARB)?|SPIRV_Cross_(?:BaseInstance|BaseVertex))\b", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    static readonly Regex SpirvCrossBaseInstanceShimRegex = new(@"^[ \t]*#(?:ifdef[ \t]+GL_ARB_shader_draw_parameters|if[ \t]+defined[ \t]*\([ \t]*GL_ARB_shader_draw_parameters[ \t]*\))[ \t]*\r?\n(?:[ \t]*(?://[^\r\n]*)?\r?\n)*[ \t]*#define[ \t]+SPIRV_Cross_BaseInstance[ \t]+gl_BaseInstanceARB[ \t]*\r?\n(?:[ \t]*(?://[^\r\n]*)?\r?\n)*[ \t]*#else[ \t]*\r?\n(?:[ \t]*(?://[^\r\n]*)?\r?\n)*[ \t]*uniform[ \t]+int[ \t]+SPIRV_Cross_BaseInstance[ \t]*;[ \t]*\r?\n(?:[ \t]*(?://[^\r\n]*)?\r?\n)*[ \t]*#endif[ \t]*(?:\r?\n)?", RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    static readonly Regex SpirvCrossInstanceIndexRegex = new(@"\(\s*gl_InstanceID\s*\+\s*SPIRV_Cross_BaseInstance\s*\)", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    static readonly Regex VulkanVertexIndexRegex = new(@"\bgl_VertexIndex\s*-\s*gl_BaseVertex(?:ARB)?\b", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    static readonly Regex VulkanInstanceIndexRegex = new(@"\bgl_InstanceIndex\s*-\s*gl_BaseInstance(?:ARB)?\b", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    static readonly Regex DirectBaseInstanceIndexRegex = new(@"\bgl_InstanceID\s*\+\s*gl_BaseInstanceARB\b", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    static readonly Regex SpirvCrossDrawParametersExtensionConditionRegex = new(@"^[ \t]*#(?:ifdef|ifndef|if)[ \t]+(?:defined[ \t]*\([ \t]*)?GL_ARB_shader_draw_parameters\b", RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    static readonly Regex SpirvCrossDrawParametersExtensionBlockRegex = new(@"^[ \t]*#ifdef[ \t]+GL_ARB_shader_draw_parameters[ \t]*\r?\n[ \t]*#extension[ \t]+GL_ARB_shader_draw_parameters[ \t]*:[ \t]*(?:enable|require)[ \t]*\r?\n[ \t]*#endif[ \t]*(?:\r?\n)?", RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    static readonly Regex SpirvCrossDrawParametersExtensionRegex = new(@"^[ \t]*#extension[ \t]+GL_ARB_shader_draw_parameters[ \t]*:[ \t]*(?:enable|require)[ \t]*(?:\r?\n)?", RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    static readonly Regex UniformLayoutRegex = new(@"layout\s*\((?<items>[^)]*)\)\s*uniform", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    static readonly Regex FragmentCoordinateRegex = new(@"\bgl_FragCoord\b", RegexOptions.CultureInvariant | RegexOptions.Compiled);
}
