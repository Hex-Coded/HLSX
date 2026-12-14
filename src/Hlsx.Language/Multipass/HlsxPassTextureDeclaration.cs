namespace Hlsx.Language.Multipass;

public sealed class HlsxPassTextureDeclaration
{
    public const int MaximumDimension = 16384;
    public string Name { get; }
    public bool Persistent { get; }
    public float Scale { get; }
    public int? Width { get; }
    public int? Height { get; }
    public HlsxPassTextureFormat Format { get; }
    public int Slot { get; }
    public int SourceOrder { get; }
    internal int SemicolonIndex { get; }
    public bool UsesFixedSize => Width.HasValue && Height.HasValue;

    internal HlsxPassTextureDeclaration(string name, bool persistent, float scale, int? width, int? height, HlsxPassTextureFormat format, int slot, int sourceOrder, int semicolonIndex)
    {
        Name = name ?? "";
        Persistent = persistent;
        Scale = scale;
        Width = width;
        Height = height;
        Format = format;
        Slot = slot;
        SourceOrder = sourceOrder;
        SemicolonIndex = semicolonIndex;
    }

    public int ResolveWidth(int surfaceWidth) => UsesFixedSize ? Math.Clamp(Width!.Value, 1, MaximumDimension) : ResolveScaledDimension(surfaceWidth);
    public int ResolveHeight(int surfaceHeight) => UsesFixedSize ? Math.Clamp(Height!.Value, 1, MaximumDimension) : ResolveScaledDimension(surfaceHeight);

    int ResolveScaledDimension(int surfaceDimension)
    {
        double scaled = Math.Max(1, surfaceDimension) * (double)Scale;
        if(double.IsNaN(scaled) || scaled <= 1.0)
            return 1;
        if(scaled >= MaximumDimension)
            return MaximumDimension;
        return Math.Clamp((int)Math.Round(scaled, MidpointRounding.AwayFromZero), 1, MaximumDimension);
    }
    public override string ToString() => $"{Name} t{Slot} {Format} {(Persistent ? "persistent" : "transient")}";
}
