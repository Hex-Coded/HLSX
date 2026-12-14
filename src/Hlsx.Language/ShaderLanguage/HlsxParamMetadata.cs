using Hlsx.Language.Materials;

namespace Hlsx.Language.ShaderLanguage;

public readonly struct HlsxParamMetadata
{
    public bool IsColor { get; }
    public bool IsBool { get; }
    public bool IsLog { get; }
    public bool Hidden { get; }
    public bool HasRange { get; }
    public float Min { get; }
    public float Max { get; }
    public float Step { get; }
    public string? Group { get; }
    public IReadOnlyList<string>? VectorLabels { get; }
    public IReadOnlyList<string>? EnumOptions { get; }
    public string? Tooltip { get; }
    public HideIfNode? HideIf { get; }
    public ShaderParameterUnit Unit { get; }

    public HlsxParamMetadata(bool isColor, bool isBool, bool isLog, bool hidden, bool hasRange, float min, float max, float step, string? group, IReadOnlyList<string>? vectorLabels, IReadOnlyList<string>? enumOptions, string? tooltip, HideIfNode? hideIf)
        : this(isColor, isBool, isLog, hidden, hasRange, min, max, step, group, vectorLabels, enumOptions, tooltip, hideIf, ShaderParameterUnit.None) { }

    public HlsxParamMetadata(
        bool isColor,
        bool isBool,
        bool isLog,
        bool hidden,
        bool hasRange,
        float min,
        float max,
        float step,
        string? group,
        IReadOnlyList<string>? vectorLabels,
        IReadOnlyList<string>? enumOptions,
        string? tooltip,
        HideIfNode? hideIf,
        ShaderParameterUnit unit)
    {
        IsColor = isColor;
        IsBool = isBool;
        IsLog = isLog;
        Hidden = hidden;
        HasRange = hasRange;
        Min = min;
        Max = max;
        Step = step;
        Group = group;
        VectorLabels = Hlsx.Language.Collections.HlsxCollectionSnapshot.FreezeNullable(vectorLabels);
        EnumOptions = Hlsx.Language.Collections.HlsxCollectionSnapshot.FreezeNullable(enumOptions);
        Tooltip = tooltip;
        HideIf = hideIf?.DeepClone();
        Unit = unit;
    }

    public HlsxParamMetadata DeepClone() => new(
        IsColor,
        IsBool,
        IsLog,
        Hidden,
        HasRange,
        Min,
        Max,
        Step,
        Group,
        VectorLabels,
        EnumOptions,
        Tooltip,
        HideIf,
        Unit);
}