using Hlsx.Language.Materials;

namespace Hlsx.Language.Binding;

public sealed class HlsxParameterBinding
{
    public HlsxParameterSnapshot? Parameter { get; }
    public string HlsxName { get; }
    public string Dx11Name { get; }
    public bool IsAutomatic { get; }
    public ShaderParamRole Role => Parameter?.Role ?? ShaderParamRole.User;
    public string Type => Parameter?.Type ?? "";
    public bool IsUserParameter => Role == ShaderParamRole.User && !IsAutomatic;

    internal HlsxParameterBinding(HlsxParameterSnapshot? parameter, string hlsxName, string dx11Name, bool isAutomatic)
    {
        Parameter = parameter;
        HlsxName = hlsxName ?? "";
        Dx11Name = dx11Name ?? "";
        IsAutomatic = isAutomatic;
    }

    public override string ToString()
    {
        return $"{HlsxName} -> {Dx11Name}";
    }
}
