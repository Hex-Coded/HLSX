using Hlsx.Language.Materials;

namespace Hlsx.Language.Binding;

public sealed class HlsxResourceBinding
{
    public HlsxResourceSnapshot? Resource { get; }
    public string HlsxName { get; }
    public int Dx11Slot { get; }
    public string Dx11Register { get; }
    public ShaderResourceKind Kind => Resource?.Kind ?? ShaderResourceKind.Unknown;
    public bool IsMediaFile => Resource?.IsMediaFile == true;
    public bool IsLiveAudio => Resource?.IsLiveAudio == true;
    public bool IsAudioFile => Resource?.IsAudioFile == true;

    internal HlsxResourceBinding(HlsxResourceSnapshot? resource, string hlsxName, int dx11Slot, string dx11Register)
    {
        Resource = resource;
        HlsxName = hlsxName ?? "";
        Dx11Slot = dx11Slot;
        Dx11Register = dx11Register ?? "";
    }

    public override string ToString()
    {
        return $"{HlsxName} {Dx11Register}";
    }
}
