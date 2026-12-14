namespace Hlsx.Slang;

/// <summary>Resource coordinate units from the pinned Slang target layout, not interchangeable register classes.</summary>
public enum SlangResourceBindingCategory : uint
{
    ConstantBuffer = 2,
    ShaderResource = 3,
    UnorderedAccess = 4,
    Sampler = 7,
    DescriptorTableSlot = 9
}
