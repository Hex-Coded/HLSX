using Hlsx.Language.Materials;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;

namespace Hlsx.Language.ShaderLanguage;

public static class HlsxAnnotationParser
{
    public static HlsxParamMetadata Parse(string source)
    {
        if(string.IsNullOrWhiteSpace(source))
            return default;

        List<HlsxAnnotationTag> tags = HlsxAnnotationReader.ReadTags(source);
        if(tags.Count == 0)
            return default;

        bool isColor = HlsxAnnotationReader.HasTagIn(tags, C.Annotation.Color);
        bool isBool = HlsxAnnotationReader.HasTagIn(tags, C.Annotation.Bool);
        bool isLog = HlsxAnnotationReader.HasTagIn(tags, C.Annotation.Log) || HlsxAnnotationReader.HasTagIn(tags, C.Annotation.LogScale);
        bool hidden = HlsxAnnotationReader.HasTagIn(tags, C.Annotation.Hide);

        bool hasRange = false;
        float min = 0f;
        float max = 0f;
        float step = 0f;

        if(HlsxAnnotationReader.TryGetFirstTwoArgsFromTags(tags, C.Annotation.Range, out string minRaw, out string maxRaw))
        {
            bool minOk = TryParseInvariantFloat(minRaw, out float parsedMin);
            bool maxOk = TryParseInvariantFloat(maxRaw, out float parsedMax);

            if(minOk && maxOk && parsedMax > parsedMin)
            {
                min = parsedMin;
                max = parsedMax;
                hasRange = true;
            }
        }

        if(HlsxAnnotationReader.TryGetFirstArgsFromTags(tags, C.Annotation.Step, out string stepRaw) && TryParseInvariantFloat(stepRaw, out float parsedStep))
            step = parsedStep;

        string? group = ParseGroup(tags);
        List<string>? vectorLabels = ParseVectorLabels(tags);
        List<string>? enumOptions = ParseEnumOptions(tags);
        string? tooltip = ParseTooltip(tags);
        HideIfNode? hideIf = ParseHideIf(tags);
        ShaderParameterUnit unit = ParseUnit(tags);

        return new HlsxParamMetadata(isColor, isBool, isLog, hidden, hasRange, min, max, step, group, vectorLabels, enumOptions, tooltip, hideIf, unit);
    }

    public static void ApplyToShaderParameter(ShaderParameter parameter, string annotationSource)
    {
        if(parameter == null)
            throw new ArgumentNullException(nameof(parameter));

        HlsxParamMetadata meta = Parse(annotationSource);

        if(meta.IsColor)
            parameter.IsColor = true;

        if(meta.IsBool)
            parameter.IsBool = true;

        if(meta.IsLog)
            parameter.IsLog = true;

        if(meta.Hidden)
            parameter.Hidden = true;

        if(meta.HideIf != null)
        {
            HideIfNode incoming = meta.HideIf.DeepClone();

            parameter.HideIf = parameter.HideIf == null
                ? incoming
                : new HideIfOr
                {
                    Left = parameter.HideIf.DeepClone(),
                    Right = incoming
                };
        }

        if(meta.HasRange)
        {
            parameter.MinValue = meta.Min;
            parameter.MaxValue = meta.Max;
            parameter.HasExplicitRangeHint = true;
        }

        if(meta.Step > 0f)
            parameter.Step = meta.Step;

        if(meta.Group != null)
            parameter.Group = meta.Group;

        if(meta.VectorLabels != null)
            parameter.VectorLabels = Hlsx.Language.Collections.HlsxCollectionSnapshot.CloneList(meta.VectorLabels);

        if(meta.EnumOptions != null)
            parameter.EnumOptions = Hlsx.Language.Collections.HlsxCollectionSnapshot.CloneList(meta.EnumOptions);

        if(!string.IsNullOrWhiteSpace(meta.Tooltip))
            parameter.Tooltip = meta.Tooltip;

        if(meta.Unit != ShaderParameterUnit.None)
            parameter.Unit = meta.Unit;
    }

    public static bool HasAttribute(string source, string name) => HlsxAnnotationReader.HasTag(source, name);

    public static bool TryParseInvariantFloat(string value, out float result) => HlsxAnnotationReader.TryParseFloat(value, out result);

    static string? ParseGroup(IReadOnlyList<HlsxAnnotationTag> tags)
    {
        if(!HlsxAnnotationReader.TryGetFirstArgsFromTags(tags, C.Annotation.Group, out string raw))
            return null;

        string group = HlsxAnnotationReader.TrimOptionalQuotes(raw);

        return string.IsNullOrWhiteSpace(group) ? null : group;
    }

    static List<string>? ParseVectorLabels(IReadOnlyList<HlsxAnnotationTag> tags)
    {
        List<string>? vectorLabels = null;

        if(HlsxAnnotationReader.TryGetFirstArgsFromTags(tags, C.Annotation.Labels, out string labelsRaw))
            vectorLabels = HlsxAnnotationReader.SplitCsvItems(labelsRaw);
        else if(HlsxAnnotationReader.TryGetFirstArgsFromTags(tags, C.Annotation.VectorLabel, out string vectorLabelRaw))
            vectorLabels = HlsxAnnotationReader.SplitCsvItems(vectorLabelRaw);

        return vectorLabels != null && vectorLabels.Count > 0 ? vectorLabels : null;
    }

    static List<string>? ParseEnumOptions(IReadOnlyList<HlsxAnnotationTag> tags)
    {
        if(!HlsxAnnotationReader.TryGetFirstArgsFromTags(tags, C.Annotation.Enum, out string enumRaw))
            return null;

        List<string> items = HlsxAnnotationReader.SplitCsvItems(enumRaw);

        return items.Count > 0 ? items : null;
    }

    static string? ParseTooltip(IReadOnlyList<HlsxAnnotationTag> tags)
    {
        if(!HlsxAnnotationReader.TryGetFirstArgsFromTags(tags, C.Annotation.Tooltip, out string tooltipRaw))
            return null;

        string tooltip = HlsxAnnotationReader.UnescapeString(tooltipRaw);

        return string.IsNullOrWhiteSpace(tooltip) ? null : tooltip;
    }

    /// <summary>Reads only the layout-unit annotation, without constructing
    /// inspector metadata or evaluating unrelated annotation expressions.</summary>
    public static ShaderParameterUnit ParseUnit(string? source)
    {
        if(string.IsNullOrEmpty(source) || source.IndexOf(C.Annotation.LayoutUnit, StringComparison.OrdinalIgnoreCase) < 0)
            return ShaderParameterUnit.None;

        return ParseUnit(HlsxAnnotationReader.ReadTags(source));
    }

    static ShaderParameterUnit ParseUnit(IReadOnlyList<HlsxAnnotationTag> tags)
    {
        if(!HlsxAnnotationReader.TryGetFirstArgsFromTags(tags, C.Annotation.LayoutUnit, out string raw))
            return ShaderParameterUnit.None;

        string name = HlsxAnnotationReader.TrimOptionalQuotes(raw).Trim();

        return Enum.TryParse(name, ignoreCase: true, out ShaderParameterUnit unit) ? unit : ShaderParameterUnit.None;
    }

    static HideIfNode? ParseHideIf(IReadOnlyList<HlsxAnnotationTag> tags)
    {
        List<string> expressions = HlsxAnnotationReader.GetArgsFromTags(tags, C.Annotation.HideIf);
        HideIfNode? result = null;

        for(int i = 0; i < expressions.Count; i++)
        {
            HideIfNode? parsed = HideIfParser.Parse(expressions[i]);

            if(parsed == null)
                continue;

            result = result == null ? parsed : new HideIfOr { Left = result, Right = parsed };
        }

        return result;
    }
}