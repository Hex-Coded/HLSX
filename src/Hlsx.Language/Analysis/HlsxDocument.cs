using Hlsx.Language.AutoParams;
using Hlsx.Language.Binding;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Materials;
using Hlsx.Language.Mesh;
using Hlsx.Language.Multipass;
using Hlsx.Language.Vertex;
namespace Hlsx.Language.Analysis;
public sealed class HlsxDocument
{
    public string Source { get; }
    public HlsxValidForDeclaration ValidFor { get; }
    public IReadOnlyList<HlsxParameterSnapshot> Parameters { get; }
    public IReadOnlyList<HlsxResourceSnapshot> Resources { get; }
    public IReadOnlyList<HlsxSamplerDeclaration> Samplers { get; }
    public IReadOnlyList<HlsxDiagnostic> Diagnostics { get; }
    public HlsxParameterRestoreHints RestoreHints { get; }
    public HlsxDocumentFeatures Features { get; }
    public HlsxSourceUsageIndex Usage { get; }
    public HlsxBindingMap Bindings { get; }
    public HlsxPassGraph PassGraph { get; }
    public HlsxVertexDeclaration? VertexStage { get; }
    public HlsxMeshDeclaration? MeshStage { get; }
    public bool HasErrors => Diagnostics.Any(diagnostic => diagnostic.Severity == HlsxDiagnosticSeverity.Error);
    public bool HasWarnings => Diagnostics.Any(diagnostic => diagnostic.Severity == HlsxDiagnosticSeverity.Warning);
    internal HlsxDocument(
        string source,
        IReadOnlyList<HlsxParameterSnapshot> parameters,
        IReadOnlyList<HlsxResourceSnapshot> resources,
        IReadOnlyList<HlsxSamplerDeclaration> samplers,
        IReadOnlyList<HlsxDiagnostic> diagnostics,
        HlsxParameterRestoreHints restoreHints,
        HlsxDocumentFeatures features,
        HlsxSourceUsageIndex usage,
        HlsxBindingMap bindings,
        HlsxPassGraph passGraph,
        HlsxVertexDeclaration? vertexStage,
        HlsxMeshDeclaration? meshStage)
    {
        Source = source ?? "";
        ValidFor = HlsxValidForDeclaration.Parse(Source);
        Parameters = parameters ?? Array.Empty<HlsxParameterSnapshot>();
        Resources = resources ?? Array.Empty<HlsxResourceSnapshot>();
        Samplers = samplers ?? Array.Empty<HlsxSamplerDeclaration>();
        Diagnostics = diagnostics ?? Array.Empty<HlsxDiagnostic>();
        RestoreHints = restoreHints ?? HlsxParameterRestoreHints.Empty;
        Features = features ?? HlsxDocumentFeatures.Empty;
        Usage = usage ?? HlsxSourceUsageIndex.Empty;
        Bindings = bindings ?? HlsxBindingMap.Empty;
        PassGraph = passGraph ?? HlsxPassGraph.Empty;
        VertexStage = vertexStage;
        MeshStage = meshStage;
    }
    public List<ShaderParameter> CreateMutableParameters()
    {
        List<ShaderParameter> result = new(Parameters.Count);
        for(int i = 0; i < Parameters.Count; i++)
            result.Add(Parameters[i].CreateMutableCopy());
        return result;
    }
    public List<ShaderResourceDeclaration> CreateMutableResources()
    {
        List<ShaderResourceDeclaration> result = new(Resources.Count);
        for(int i = 0; i < Resources.Count; i++)
            result.Add(Resources[i].CreateMutableCopy());
        return result;
    }
}

