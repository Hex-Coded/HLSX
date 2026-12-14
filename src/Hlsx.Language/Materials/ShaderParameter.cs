namespace Hlsx.Language.Materials;

public class ShaderParameter
{
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public object Value { get; set; } = 0f;
    public bool IsAutomatic { get; set; }
    public int ByteOffset { get; set; }
    public int SizeInBytes { get; set; }
    public float MinValue { get; set; } = 0f;
    public float MaxValue { get; set; } = 1f;
    public bool IsBool { get; set; }
    public bool IsColor { get; set; }
    public List<string>? EnumOptions { get; set; }
    public float Step { get; set; }
    public bool IsLog { get; set; }
    public string? Group { get; set; }
    public List<string>? VectorLabels { get; set; }
    public bool HasExplicitRangeHint { get; set; }
    public bool HasExplicitDefaultHint { get; set; }
    public string? Tooltip { get; set; }
    public bool Hidden { get; set; }
    public HideIfNode? HideIf { get; set; }
    public List<int>? EnumOptionValues { get; set; }
    public ShaderParamRole Role { get; set; } = ShaderParamRole.User;
    public bool IsUsed { get; set; }
    public ShaderParameterUnit Unit { get; set; } = ShaderParameterUnit.None;
    public Hlsx.Language.ShaderLanguage.HlsxAuthoringResolution AuthoringResolution { get; set; } = Hlsx.Language.ShaderLanguage.HlsxAuthoringResolution.Default;

    public ShaderParameter DeepClone() => new()
    {
        Name = Name,
        Type = Type,
        Value = HlsxMaterialValueClone.Clone(Value),
        IsAutomatic = IsAutomatic,
        ByteOffset = ByteOffset,
        SizeInBytes = SizeInBytes,
        MinValue = MinValue,
        MaxValue = MaxValue,
        IsBool = IsBool,
        IsColor = IsColor,
        EnumOptions = Hlsx.Language.Collections.HlsxCollectionSnapshot.CloneList(EnumOptions),
        Step = Step,
        IsLog = IsLog,
        Group = Group,
        VectorLabels = Hlsx.Language.Collections.HlsxCollectionSnapshot.CloneList(VectorLabels),
        HasExplicitRangeHint = HasExplicitRangeHint,
        HasExplicitDefaultHint = HasExplicitDefaultHint,
        Tooltip = Tooltip,
        Hidden = Hidden,
        HideIf = HideIf?.DeepClone(),
        EnumOptionValues = Hlsx.Language.Collections.HlsxCollectionSnapshot.CloneList(EnumOptionValues),
        Role = Role,
        IsUsed = IsUsed,
        Unit = Unit,
        AuthoringResolution = AuthoringResolution
    };
}