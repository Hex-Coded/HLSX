namespace Hlsx.Language.Materials;
public sealed class HlsxResourceSnapshot
{
    public string Name { get; }
    public int Slot { get; }
    public ShaderResourceKind Kind { get; }
    public string DisplayName { get; }
    public string Group { get; }
    public string OriginalComment { get; }
    public string DefaultAssetPath { get; }
    public bool Hidden { get; }
    public HlsxHideIfExpression? HideIf { get; }
    public int SourceOrder { get; }
    public int BindPoint => Slot;
    public bool IsMediaFile => Kind == ShaderResourceKind.MediaFile;
    public bool IsLiveAudio => Kind == ShaderResourceKind.LiveAudio;
    public bool IsAudioFile => Kind == ShaderResourceKind.AudioFile;
    public bool IsAudioTexture => Kind is ShaderResourceKind.LiveAudio or ShaderResourceKind.AudioFile;
    public bool HasDefaultAssetPath => !string.IsNullOrWhiteSpace(DefaultAssetPath);
    internal HlsxResourceSnapshot(ShaderResourceDeclaration source)
    {
        if(source == null)
            throw new ArgumentNullException(nameof(source));
        Name = source.Name ?? "";
        Slot = source.Slot;
        Kind = source.Kind;
        DisplayName = source.DisplayName ?? "";
        Group = source.Group ?? "";
        OriginalComment = source.OriginalComment ?? "";
        DefaultAssetPath = source.DefaultAssetPath ?? "";
        Hidden = source.Hidden;
        HideIf = HlsxHideIfExpression.Create(source.HideIf);
        SourceOrder = source.SourceOrder;
    }
    public ShaderResourceDeclaration CreateMutableCopy()
    {
        return new ShaderResourceDeclaration
        {
            Name = Name,
            Slot = Slot,
            Kind = Kind,
            DisplayName = DisplayName,
            Group = Group,
            OriginalComment = OriginalComment,
            DefaultAssetPath = DefaultAssetPath,
            Hidden = Hidden,
            HideIf = HideIf?.CreateMutableCopy(),
            SourceOrder = SourceOrder
        };
    }
    public override string ToString()
    {
        return $"{Name} t{Slot} ({Kind})";
    }
}

