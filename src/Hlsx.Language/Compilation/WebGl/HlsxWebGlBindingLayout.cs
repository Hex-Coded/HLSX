namespace Hlsx.Language.Compilation.WebGl;

/// <summary>Shared WebGL SPIR-V register namespace separation. These are compiler coordinates, not GL texture units.</summary>
public static class HlsxWebGlBindingLayout
{
    public const int ResourceRegisterSlotCount = 128;
    public const int TextureBindingShift = ResourceRegisterSlotCount;
    public const int SamplerBindingShift = ResourceRegisterSlotCount * 2;
}
