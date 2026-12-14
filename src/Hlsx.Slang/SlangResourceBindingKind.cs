namespace Hlsx.Slang;

/// <summary>Flat global parameter type kinds from the pinned Slang reflection API.</summary>
public enum SlangResourceBindingKind : uint
{
    Array = 2,
    ConstantBuffer = 6,
    Resource = 7,
    Sampler = 8,
    TextureBuffer = 9,
    StorageBuffer = 10
}
