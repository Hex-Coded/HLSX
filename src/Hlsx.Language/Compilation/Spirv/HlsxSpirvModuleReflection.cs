namespace Hlsx.Language.Compilation.Spirv;

/// <summary>Detailed module-local descriptor and entry-point metadata captured in one instruction scan.</summary>
public sealed record HlsxSpirvModuleReflection(IReadOnlyList<HlsxSpirvResource> Resources, IReadOnlyList<HlsxSpirvEntryPointInterface> EntryPoints)
{
    /// <summary>Number of module instructions, excluding the five-word header.</summary>
    public int InstructionCount { get; internal init; }
    public IReadOnlyList<HlsxSpirvPushConstant> PushConstants { get; internal init; } = Array.Empty<HlsxSpirvPushConstant>();
}
