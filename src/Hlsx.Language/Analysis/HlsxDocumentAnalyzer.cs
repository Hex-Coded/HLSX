using Hlsx.Language.AutoParams;
using Hlsx.Language.Text;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Materials;
using Hlsx.Language.Mesh;
using Hlsx.Language.Multipass;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.StandardLibrary;
using Hlsx.Language.Vertex;
namespace Hlsx.Language.Analysis;
public static class HlsxDocumentAnalyzer
{
    public static HlsxDocument Analyze(string? hlsl)
    {
        hlsl ??= "";
        List<HlsxDiagnostic> diagnostics = [];
        List<ShaderParameter> parameters = HlsxAnalysisStageRunner.Run(hlsl, diagnostics, HlsxDiagnosticCodes.ParameterReflectionFailed, "Source parameter reflection failed", new List<ShaderParameter>(), () => HlsxSourceParameterReflector.ReflectParameters(hlsl, diagnostics));
        return CompleteAnalysis(hlsl, parameters, diagnostics);
    }
    public static HlsxDocument Analyze(string? hlsl, Func<string, List<ShaderParameter>>? reflectParameters)
    {
        hlsl ??= "";
        List<HlsxDiagnostic> diagnostics = [];
        List<ShaderParameter> parameters = [];
        if(reflectParameters == null)
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.NoParameterReflector, "No parameter reflector was supplied.", hlsl));
        else
            parameters = HlsxAnalysisStageRunner.Run(hlsl, diagnostics, HlsxDiagnosticCodes.ParameterReflectionFailed, "Parameter reflection failed", new List<ShaderParameter>(), () => reflectParameters(hlsl) ?? []);
        return CompleteAnalysis(hlsl, parameters, diagnostics);
    }
    static HlsxDocument CompleteAnalysis(string hlsl, List<ShaderParameter> parameters, List<HlsxDiagnostic> diagnostics)
    {
        HlsxParameterRestoreHints restoreHints = HlsxAnalysisStageRunner.Run(
            hlsl,
            diagnostics,
            HlsxDiagnosticCodes.ParameterMetadataParsingFailed,
            "Parameter metadata parsing failed",
            HlsxParameterRestoreHints.Empty,
            () =>
            {
                ShaderDefaultsParser.ParsedCBufferB0 parsed = ShaderDefaultsParser.GetOrParseCBufferB0(hlsl);
                ShaderDefaultsParser.ApplyToReflectedParameters(parameters, parsed);
                return HlsxParameterRestoreHints.FromParsedCBuffer(parsed);
            });
        IReadOnlyList<ShaderResourceDeclaration> resources = hlsl.IndexOf("Texture", StringComparison.OrdinalIgnoreCase) >= 0
            ? HlsxAnalysisStageRunner.Run(hlsl, diagnostics, HlsxDiagnosticCodes.ResourceMetadataParsingFailed, "Resource metadata parsing failed", Array.Empty<ShaderResourceDeclaration>(), () => ShaderResourceParser.GetOrParse(hlsl))
            : Array.Empty<ShaderResourceDeclaration>();
        bool mayContainSampler = HlsxSourceFastPrefilter.ContainsIdentifier(hlsl, "SamplerState", ignoreCase: true) || HlsxSourceFastPrefilter.ContainsIdentifier(hlsl, "SamplerComparisonState", ignoreCase: true);
        IReadOnlyList<HlsxSamplerDeclaration> samplers = mayContainSampler
            ? HlsxAnalysisStageRunner.Run(hlsl, diagnostics, HlsxDiagnosticCodes.SamplerMetadataParsingFailed, "Sampler metadata parsing failed", Array.Empty<HlsxSamplerDeclaration>(), () => HlsxSamplerParser.Parse(hlsl, diagnostics))
            : Array.Empty<HlsxSamplerDeclaration>();
        HlsxAnalysisStageRunner.Run(hlsl, diagnostics, HlsxDiagnosticCodes.AnnotationValidationFailed, "Annotation validation failed", () => HlsxAnnotationDiagnostics.Validate(hlsl, diagnostics));
        HlsxAnalysisStageRunner.Run(hlsl, diagnostics, HlsxDiagnosticCodes.StandardLibraryValidationFailed, "Standard-library validation failed", () => HlsxStandardLibraryTransform.Validate(hlsl, diagnostics));
        if(HlsxTextPlan.MayUseText(hlsl) || hlsl.IndexOf("string", StringComparison.Ordinal) >= 0)
            HlsxAnalysisStageRunner.Run(hlsl, diagnostics, HlsxDiagnosticCodes.InvalidTextExpression,
                "Text validation failed", () => { _ = HlsxTextPlan.Create(hlsl); });
        HlsxSourceDeclarationIndex declarations = HlsxSourceDeclarationIndex.Build(hlsl);
        HlsxDocumentDeclarationValidator.ValidateParameters(hlsl, parameters, declarations, diagnostics);
        HlsxDocumentDeclarationValidator.ValidateResources(hlsl, resources, declarations, diagnostics);
        bool mayContainPassMetadata = HlsxSourceFastPrefilter.ContainsIdentifier(hlsl, "Pass", ignoreCase: true) || HlsxSourceFastPrefilter.ContainsIdentifier(hlsl, "PassTexture", ignoreCase: true);
        HlsxPassGraph passGraph = mayContainPassMetadata
            ? HlsxAnalysisStageRunner.Run(hlsl, diagnostics, HlsxDiagnosticCodes.PassGraphParsingFailed, "Pass graph parsing failed", HlsxPassGraph.Empty, () => HlsxPassGraphParser.Parse(hlsl, diagnostics))
            : HlsxPassGraph.Empty;
        HlsxMeshDeclaration? meshStage = HlsxSourceFastPrefilter.ContainsIdentifier(hlsl, "MeshPixelData") || HlsxSourceFastPrefilter.ContainsIdentifier(hlsl, "MeshVertexData")
            ? HlsxAnalysisStageRunner.Run<HlsxMeshDeclaration?>(hlsl, diagnostics, HlsxDiagnosticCodes.VertexMetadataParsingFailed, "Mesh stage parsing failed", null, () => HlsxMeshDeclarationParser.Parse(hlsl, diagnostics))
            : null;
        HlsxVertexDeclaration? vertexStage = HlsxSourceFastPrefilter.ContainsIdentifier(hlsl, "Vertex", ignoreCase: true)
            ? HlsxAnalysisStageRunner.Run<HlsxVertexDeclaration?>(hlsl, diagnostics, HlsxDiagnosticCodes.VertexMetadataParsingFailed, "Vertex metadata parsing failed", null, () => HlsxVertexDeclarationParser.Parse(hlsl, diagnostics))
            : null;
        HlsxAnalysisStageRunner.Run(hlsl, diagnostics, HlsxDiagnosticCodes.StandardLibraryValidationFailed, "Standard-library stage validation failed", () => HlsxStandardLibraryStageValidator.Validate(hlsl, passGraph, vertexStage, diagnostics));
        HlsxSourceUsageIndex usage = HlsxAnalysisStageRunner.Run(hlsl, diagnostics, HlsxDiagnosticCodes.SourceUsageAnalysisFailed, "Source usage analysis failed", HlsxSourceUsageIndex.Empty, () => HlsxSourceUsageIndex.Build(hlsl));
        IEnumerable<string> declaredNames = parameters.Select(p => p.Name);
        parameters.AddRange(EngineParamSet.CreateReferencedImplicitParameters(usage, declaredNames));
        if(meshStage != null && vertexStage != null)
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.DuplicateVertexStage, "Generated geometry and supplied-mesh stages cannot be mixed in one shader.", hlsl));
        return HlsxDocumentSnapshotFactory.Create(hlsl, parameters, resources, samplers, diagnostics, restoreHints, usage, passGraph, vertexStage, meshStage);
    }
}
