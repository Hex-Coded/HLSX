using Hlsx.Language.Compilation;
using Hlsx.Language.ShaderLanguage;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;

namespace Hlsx.Language.Materials;

public static class ShaderDefaultsParser
{
    public sealed class ParsedCBufferB0
    {
        public Dictionary<string, object> Defaults { get; } = new(StringComparer.Ordinal);
        public HashSet<string> BoolParams { get; } = new(StringComparer.Ordinal);
        public HashSet<string> ColorParams { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, List<string>> EnumParams { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, (float Min, float Max)> RangeParams { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, float> StepParams { get; } = new(StringComparer.Ordinal);
        public HashSet<string> LogParams { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, string> GroupParams { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, List<string>> VectorLabelParams { get; } = new(StringComparer.Ordinal);
        public HashSet<string> ExplicitRangeParams { get; } = new(StringComparer.Ordinal);
        public HashSet<string> ExplicitDefaultParams { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, string> TooltipParams { get; } = new(StringComparer.Ordinal);
        public HashSet<string> HideParams { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, HideIfNode> HideIfParams { get; } = new(StringComparer.Ordinal);

        public ParsedCBufferB0 DeepClone()
        {
            ParsedCBufferB0 clone = new();

            foreach(KeyValuePair<string, object> pair in Defaults)
                clone.Defaults[pair.Key] = HlsxMaterialValueClone.Clone(pair.Value);

            foreach(string name in BoolParams)
                _ = clone.BoolParams.Add(name);

            foreach(string name in ColorParams)
                _ = clone.ColorParams.Add(name);

            foreach(KeyValuePair<string, List<string>> pair in EnumParams)
                clone.EnumParams[pair.Key] = Hlsx.Language.Collections.HlsxCollectionSnapshot.CloneList(pair.Value)!;

            foreach(KeyValuePair<string, (float Min, float Max)> pair in RangeParams)
                clone.RangeParams[pair.Key] = pair.Value;

            foreach(KeyValuePair<string, float> pair in StepParams)
                clone.StepParams[pair.Key] = pair.Value;

            foreach(string name in LogParams)
                _ = clone.LogParams.Add(name);

            foreach(KeyValuePair<string, string> pair in GroupParams)
                clone.GroupParams[pair.Key] = pair.Value;

            foreach(KeyValuePair<string, List<string>> pair in VectorLabelParams)
                clone.VectorLabelParams[pair.Key] = Hlsx.Language.Collections.HlsxCollectionSnapshot.CloneList(pair.Value)!;

            foreach(string name in ExplicitRangeParams)
                _ = clone.ExplicitRangeParams.Add(name);

            foreach(string name in ExplicitDefaultParams)
                _ = clone.ExplicitDefaultParams.Add(name);

            foreach(KeyValuePair<string, string> pair in TooltipParams)
                clone.TooltipParams[pair.Key] = pair.Value;

            foreach(string name in HideParams)
                _ = clone.HideParams.Add(name);

            foreach(KeyValuePair<string, HideIfNode> pair in HideIfParams)
                clone.HideIfParams[pair.Key] = pair.Value.DeepClone();

            return clone;
        }

    }

    const int ParseCacheCapacity = 256;

    static readonly HlsxParseCache<ParsedCBufferB0> ParseCache = new(static parsed => parsed.DeepClone(), ParseCacheCapacity);

    public static ParsedCBufferB0 GetOrParseCBufferB0(string hlsl) => ParseCache.GetOrParse(hlsl ?? "", ParseCBufferB0);

    public static void EvictParseCache() => ParseCache.Evict();

    static void ParseHints(string comment, string paramName, ParsedCBufferB0 parsed)
    {
        if(string.IsNullOrWhiteSpace(comment) || string.IsNullOrWhiteSpace(paramName))
            return;

        HlsxParamMetadata metadata = HlsxAnnotationParser.Parse(comment);
        ApplySharedAnnotationMetadata(metadata, paramName, parsed);
    }

    static void ApplySharedAnnotationMetadata(HlsxParamMetadata metadata, string paramName, ParsedCBufferB0 parsed)
    {
        if(metadata.IsBool)
            _ = parsed.BoolParams.Add(paramName);

        if(metadata.IsColor)
            _ = parsed.ColorParams.Add(paramName);

        if(metadata.IsLog)
            _ = parsed.LogParams.Add(paramName);

        if(metadata.Hidden)
            _ = parsed.HideParams.Add(paramName);

        if(metadata.HasRange && metadata.Min < metadata.Max)
        {
            parsed.RangeParams[paramName] = (metadata.Min, metadata.Max);
            _ = parsed.ExplicitRangeParams.Add(paramName);
        }

        if(metadata.Step > 0f)
            parsed.StepParams[paramName] = metadata.Step;

        if(!string.IsNullOrWhiteSpace(metadata.Group))
            parsed.GroupParams[paramName] = metadata.Group!;

        if(metadata.VectorLabels != null && metadata.VectorLabels.Count > 0)
            parsed.VectorLabelParams[paramName] = Hlsx.Language.Collections.HlsxCollectionSnapshot.CloneList(metadata.VectorLabels)!;

        if(metadata.EnumOptions != null && metadata.EnumOptions.Count > 0)
            parsed.EnumParams[paramName] = Hlsx.Language.Collections.HlsxCollectionSnapshot.CloneList(metadata.EnumOptions)!;

        if(!string.IsNullOrWhiteSpace(metadata.Tooltip))
            parsed.TooltipParams[paramName] = metadata.Tooltip!;

        if(metadata.HideIf != null)
        {
            HideIfNode incoming = metadata.HideIf.DeepClone();

            parsed.HideIfParams[paramName] = parsed.HideIfParams.TryGetValue(paramName, out HideIfNode? existing)
                ? new HideIfOr
                {
                    Left = existing.DeepClone(),
                    Right = incoming
                }
                : incoming;
        }
    }

    public static void ApplyToReflectedParameters(List<ShaderParameter> reflected, ParsedCBufferB0 parsed)
    {
        if(reflected == null || parsed == null)
            return;

        for(int i = 0; i < reflected.Count; i++)
        {
            ShaderParameter? p = reflected[i];

            if(p == null)
                continue;

            p.IsBool = parsed.BoolParams.Contains(p.Name);
            p.IsColor = parsed.ColorParams.Contains(p.Name);
            p.EnumOptions = parsed.EnumParams.TryGetValue(p.Name, out List<string>? options) ? Hlsx.Language.Collections.HlsxCollectionSnapshot.CloneList(options) : null;
            p.HasExplicitRangeHint = parsed.ExplicitRangeParams.Contains(p.Name);
            p.HasExplicitDefaultHint = parsed.ExplicitDefaultParams.Contains(p.Name);
            p.Group = parsed.GroupParams.TryGetValue(p.Name, out string? group) ? group : null;
            p.IsLog = parsed.LogParams.Contains(p.Name);
            p.Step = parsed.StepParams.TryGetValue(p.Name, out float step) ? step : 0f;
            p.VectorLabels = parsed.VectorLabelParams.TryGetValue(p.Name, out List<string>? labels) ? Hlsx.Language.Collections.HlsxCollectionSnapshot.CloneList(labels) : null;

            if(parsed.RangeParams.TryGetValue(p.Name, out (float Min, float Max) range) && range.Min < range.Max)
            {
                p.MinValue = range.Min;
                p.MaxValue = range.Max;
            }

            p.Tooltip = parsed.TooltipParams.TryGetValue(p.Name, out string? tooltip) ? tooltip : null;
            p.Hidden = parsed.HideParams.Contains(p.Name);
            p.HideIf = parsed.HideIfParams.TryGetValue(p.Name, out HideIfNode? tree) ? tree.DeepClone() : null;

            if(p.IsAutomatic)
                continue;

            if(parsed.Defaults.TryGetValue(p.Name, out object? parsedValue) && HlslValueParser.TryCoerceToParameterType(p.Type, parsedValue, out object? coerced))
                p.Value = HlsxMaterialValueClone.Clone(coerced);
        }
    }

    public static ParsedCBufferB0 ParseCBufferB0(string hlsl)
    {
        ParsedCBufferB0 parsed = new();

        if(string.IsNullOrWhiteSpace(hlsl))
            return parsed;

        if(!HlslCBufferReader.TryFindCBufferByRegister(hlsl, C.CBuffer.UserRegister, out HlslCBufferBody body))
            return parsed;

        List<HlslCBufferDeclaration> declarations = HlslCBufferReader.ReadDeclarations(body.Body);

        for(int i = 0; i < declarations.Count; i++)
        {
            HlslCBufferDeclaration declaration = declarations[i];

            ParseHints(declaration.Comment, declaration.Name, parsed);

            if(declaration.HasInitializer)
                TryApplyInitializerDefault(declaration.Type, declaration.Name, declaration.Initializer!, parsed);
        }

        return parsed;
    }

    static void TryApplyInitializerDefault(string type, string name, string initializer, ParsedCBufferB0 parsed)
    {
        if(!HlslValueParser.TryParseInitializer(type, initializer, out object? value))
            return;

        parsed.Defaults[name] = HlsxMaterialValueClone.Clone(value);
        _ = parsed.ExplicitDefaultParams.Add(name);
    }

}