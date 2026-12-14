using Hlsx.Language.AutoParams;
using Hlsx.Language.Binding;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Materials;
using Hlsx.Language.Mesh;
using Hlsx.Language.Multipass;
using Hlsx.Language.Vertex;
namespace Hlsx.Language.Analysis;
internal static class HlsxDocumentSnapshotFactory
{
    public static HlsxDocument Create(string source, IReadOnlyList<ShaderParameter>? parameters, IReadOnlyList<ShaderResourceDeclaration>? resources, IReadOnlyList<HlsxSamplerDeclaration>? samplers, IReadOnlyList<HlsxDiagnostic>? diagnostics, HlsxParameterRestoreHints? restoreHints, HlsxSourceUsageIndex? usage, HlsxPassGraph? passGraph = null, HlsxVertexDeclaration? vertexStage = null, HlsxMeshDeclaration? meshStage = null)
    {
        IReadOnlyList<HlsxParameterSnapshot> parameterSnapshots = HlsxMaterialSnapshotFactory.SnapshotParameters(parameters);
        IReadOnlyList<HlsxResourceSnapshot> resourceSnapshots = HlsxMaterialSnapshotFactory.SnapshotResources(resources);
        IReadOnlyList<HlsxSamplerDeclaration> samplerSnapshots = Hlsx.Language.Collections.HlsxCollectionSnapshot.Freeze(samplers);
        IReadOnlyList<HlsxDiagnostic> diagnosticSnapshots = SnapshotDiagnostics(diagnostics);
        HlsxParameterRestoreHints immutableRestoreHints = restoreHints ?? HlsxParameterRestoreHints.Empty;
        HlsxPassGraph immutablePassGraph = passGraph ?? HlsxPassGraph.Empty;
        HlsxDocumentFeatures features = HlsxDocumentFeatures.FromSnapshots(usage, parameterSnapshots, resourceSnapshots, immutablePassGraph, vertexStage);
        HlsxBindingMap bindings = HlsxBindingMap.BuildFromSnapshots(parameterSnapshots, resourceSnapshots);
        return new HlsxDocument(source ?? "", parameterSnapshots, resourceSnapshots, samplerSnapshots, diagnosticSnapshots, immutableRestoreHints, features, usage ?? HlsxSourceUsageIndex.Empty, bindings, immutablePassGraph, vertexStage, meshStage);
    }

    static IReadOnlyList<HlsxDiagnostic> SnapshotDiagnostics(IReadOnlyList<HlsxDiagnostic>? source)
    {
        if(source == null || source.Count == 0)
            return Array.Empty<HlsxDiagnostic>();

        List<HlsxDiagnostic> result = new(source.Count);
        for(int i = 0; i < source.Count; i++)
        {
            HlsxDiagnostic? diagnostic = source[i];
            if(diagnostic != null)
                result.Add(diagnostic);
        }

        return Hlsx.Language.Collections.HlsxCollectionSnapshot.Freeze(result);
    }
}
