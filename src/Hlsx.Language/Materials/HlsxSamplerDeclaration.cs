namespace Hlsx.Language.Materials;

public sealed record HlsxSamplerDeclaration
{
    public string Name { get; init; } = "";
    public int Slot { get; init; }
    public bool IsComparisonSampler { get; init; }
    public HlsxSamplerSettings Settings { get; init; } = HlsxSamplerSettings.Default;
    public string OriginalComment { get; init; } = "";
    public int SourceOrder { get; init; } = int.MaxValue;

    public int BindPoint
    {
        get => Slot;
        init => Slot = value;
    }


    public override string ToString() => $"{Name} s{Slot} ({(IsComparisonSampler ? "comparison" : "regular")})";
}
