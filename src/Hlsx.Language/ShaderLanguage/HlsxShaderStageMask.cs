namespace Hlsx.Language.ShaderLanguage;

[Flags]
public enum HlsxShaderStageMask
{
    None = 0,
    Vertex = 1 << 0,
    Pixel = 1 << 1,
    AllGraphics = Vertex | Pixel,
    Compute = 1 << 2,
    AllStages = AllGraphics | Compute
}
