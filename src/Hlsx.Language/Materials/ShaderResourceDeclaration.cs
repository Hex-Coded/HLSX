namespace Hlsx.Language.Materials;
public class ShaderResourceDeclaration
{
    public string Name { get; set; } = "";
    public int Slot { get; set; }
    public ShaderResourceKind Kind { get; set; }
    public string DisplayName { get; set; } = "";
    public string Group { get; set; } = "";
    public string OriginalComment { get; set; } = "";
    public string DefaultAssetPath { get; set; } = "";
    public bool Hidden { get; set; }
    public HideIfNode? HideIf { get; set; }
    public int SourceOrder { get; set; } = int.MaxValue;
    public int BindPoint
    {
        get => Slot;
        set => Slot = value;
    }
    public bool IsMediaFile => Kind == ShaderResourceKind.MediaFile;
    public bool IsLiveAudio => Kind == ShaderResourceKind.LiveAudio;
    public bool IsAudioFile => Kind == ShaderResourceKind.AudioFile;
    public bool IsAudioTexture => Kind is ShaderResourceKind.LiveAudio or ShaderResourceKind.AudioFile;
    public bool HasDefaultAssetPath => !string.IsNullOrWhiteSpace(DefaultAssetPath);
    public ShaderResourceDeclaration DeepClone() => new()
    {
        Name = Name,
        Slot = Slot,
        Kind = Kind,
        DisplayName = DisplayName,
        Group = Group,
        OriginalComment = OriginalComment,
        DefaultAssetPath = DefaultAssetPath,
        Hidden = Hidden,
        HideIf = HideIf?.DeepClone(),
        SourceOrder = SourceOrder
    };
}

