namespace Hlsx.Language.Materials;

public sealed class HlsxParameterSnapshot
{
    readonly object value;

    public string Name { get; }
    public string Type { get; }
    public object Value => HlsxMaterialValueClone.Clone(value);
    public bool IsAutomatic { get; }
    public int ByteOffset { get; }
    public int SizeInBytes { get; }
    public float MinValue { get; }
    public float MaxValue { get; }
    public bool IsBool { get; }
    public bool IsColor { get; }
    public IReadOnlyList<string>? EnumOptions { get; }
    public float Step { get; }
    public bool IsLog { get; }
    public string? Group { get; }
    public IReadOnlyList<string>? VectorLabels { get; }
    public bool HasExplicitRangeHint { get; }
    public bool HasExplicitDefaultHint { get; }
    public string? Tooltip { get; }
    public bool Hidden { get; }
    public HlsxHideIfExpression? HideIf { get; }
    public IReadOnlyList<int>? EnumOptionValues { get; }
    public ShaderParamRole Role { get; }
    public bool IsUsed { get; }
    public ShaderParameterUnit Unit { get; }
    public Hlsx.Language.ShaderLanguage.HlsxAuthoringResolution AuthoringResolution { get; }

    internal HlsxParameterSnapshot(ShaderParameter source)
    {
        if(source == null)
            throw new ArgumentNullException(nameof(source));

        Name = source.Name ?? "";
        Type = source.Type ?? "";
        value = HlsxMaterialValueClone.Clone(source.Value ?? 0f);
        IsAutomatic = source.IsAutomatic;
        ByteOffset = source.ByteOffset;
        SizeInBytes = source.SizeInBytes;
        MinValue = source.MinValue;
        MaxValue = source.MaxValue;
        IsBool = source.IsBool;
        IsColor = source.IsColor;
        EnumOptions = Hlsx.Language.Collections.HlsxCollectionSnapshot.FreezeNullable(source.EnumOptions);
        Step = source.Step;
        IsLog = source.IsLog;
        Group = source.Group;
        VectorLabels = Hlsx.Language.Collections.HlsxCollectionSnapshot.FreezeNullable(source.VectorLabels);
        HasExplicitRangeHint = source.HasExplicitRangeHint;
        HasExplicitDefaultHint = source.HasExplicitDefaultHint;
        Tooltip = source.Tooltip;
        Hidden = source.Hidden;
        HideIf = HlsxHideIfExpression.Create(source.HideIf);
        EnumOptionValues = Hlsx.Language.Collections.HlsxCollectionSnapshot.FreezeNullable(source.EnumOptionValues);
        Role = source.Role;
        IsUsed = source.IsUsed;
        Unit = source.Unit;
        AuthoringResolution = source.AuthoringResolution;
    }

    public ShaderParameter CreateMutableCopy()
    {
        return new ShaderParameter
        {
            Name = Name,
            Type = Type,
            Value = HlsxMaterialValueClone.Clone(value),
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
            HideIf = HideIf?.CreateMutableCopy(),
            EnumOptionValues = Hlsx.Language.Collections.HlsxCollectionSnapshot.CloneList(EnumOptionValues),
            Role = Role,
            IsUsed = IsUsed,
            Unit = Unit,
            AuthoringResolution = AuthoringResolution
        };
    }

    public override string ToString()
    {
        return $"{Type} {Name}";
    }
}
