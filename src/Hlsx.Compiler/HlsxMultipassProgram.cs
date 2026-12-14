using System.Collections.ObjectModel;
using Hlsx.Language.Compilation.Spirv;
using Hlsx.Language.Multipass;

namespace Hlsx.Compiler;

/// <summary>Ordered intermediate pixel artifacts aligned with Graph.Passes, followed by the final pixel artifact. The host owns execution and GPU resources.</summary>
public sealed class HlsxMultipassProgram
{
    public HlsxPassGraph Graph { get; }
    public IReadOnlyList<HlsxCompilationResult> Passes { get; }
    public HlsxCompilationResult FinalPass { get; }

    /// <summary>Module-local descriptors keyed by the compiled pixel entry point. Empty for non-SPIR-V targets.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<HlsxSpirvResource>> SpirvResourcesByEntryPoint { get; }

    internal HlsxMultipassProgram(HlsxPassGraph graph, IReadOnlyList<HlsxCompilationResult> passes, HlsxCompilationResult finalPass, Dictionary<string, IReadOnlyList<HlsxSpirvResource>> spirvResources)
    {
        Graph = graph;
        Passes = Array.AsReadOnly(passes.ToArray());
        FinalPass = finalPass;
        SpirvResourcesByEntryPoint = new ReadOnlyDictionary<string, IReadOnlyList<HlsxSpirvResource>>(new Dictionary<string, IReadOnlyList<HlsxSpirvResource>>(spirvResources, StringComparer.Ordinal));
    }
}
