namespace Hlsx.Language.Materials;

public enum HlsxSamplerFilter
{
    Point = 0,
    Linear,
    Anisotropic
}

public enum HlsxSamplerAddressMode
{
    Wrap = 0,
    Mirror,
    Clamp,
    Border,
    MirrorOnce
}

public enum HlsxSamplerComparisonFunction
{
    Never = 0,
    Less,
    Equal,
    LessEqual,
    Greater,
    NotEqual,
    GreaterEqual,
    Always
}

public sealed record HlsxSamplerSettings
{
    public static HlsxSamplerSettings Default { get; } = new();

    public HlsxSamplerFilter Filter { get; init; } = HlsxSamplerFilter.Linear;

    public HlsxSamplerAddressMode AddressU { get; init; } = HlsxSamplerAddressMode.Clamp;
    public HlsxSamplerAddressMode AddressV { get; init; } = HlsxSamplerAddressMode.Clamp;
    public HlsxSamplerAddressMode AddressW { get; init; } = HlsxSamplerAddressMode.Clamp;

    public int MaxAnisotropy { get; init; } = 1;
    public float MipLodBias { get; init; }
    public float MinLod { get; init; }
    public float MaxLod { get; init; } = float.MaxValue;

    public HlsxSamplerComparisonFunction ComparisonFunction { get; init; } = HlsxSamplerComparisonFunction.Never;
}
