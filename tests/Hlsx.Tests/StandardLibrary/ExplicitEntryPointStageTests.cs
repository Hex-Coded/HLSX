using Hlsx.Language.Analysis;
using Hlsx.Language.Compilation;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.StandardLibrary;
using Xunit;

namespace Hlsx.Tests.StandardLibrary;

public sealed class ExplicitEntryPointStageTests
{
    const string Source = "float ResolveMask(float distance) { return AA.Fill(distance); } float4 main(float4 position : SV_POSITION) : SV_TARGET { return float4(ResolveMask(position.x), 0, 0, 1); } float4 alternative(float4 position : POSITION) : SV_POSITION { return position * ResolveMask(position.x); }";

    [Fact]
    public void SelectedRootsDoNotInheritDefaultPixelStage()
    {
        Assert.DoesNotContain(HlsxDocumentAnalyzer.Analyze(Source).Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable);
        Assert.Empty(HlsxStandardLibraryTransform.ValidateEntryPointStage(Source, "main", HlsxShaderStageMask.Pixel));
        HlsxDiagnostic diagnostic = Assert.Single(HlsxStandardLibraryTransform.ValidateEntryPointStage(Source, "alternative", HlsxShaderStageMask.Vertex));
        Assert.Equal(HlsxDiagnosticCodes.StandardLibraryStageUnavailable, diagnostic.Code);
        Assert.Equal("AA.Fill", diagnostic.TargetName);
        Assert.Equal("AA.Fill", Source.Substring(diagnostic.StartIndex, diagnostic.Length));
        Assert.Contains("Vertex", diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PreparationUsesTheSameSelectedStageAsValidation()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => HlsxSourcePreparation.PrepareForFlatStorageBackend(Source, true, "alternative", HlsxShaderStageMask.Vertex));
        Assert.Contains(HlsxDiagnosticCodes.StandardLibraryStageUnavailable, error.Message, StringComparison.Ordinal);
        string rewritten = HlsxSourcePreparation.PrepareForFlatStorageBackend(Source.Replace("AA.Fill(distance)", "AA.Fill(distance, 0.1)"), true, "alternative", HlsxShaderStageMask.Vertex).Source;
        Assert.Contains("float _AA_Fill(float distance, float softness)", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("fwidth(distance)", rewritten, StringComparison.Ordinal);
    }

    [Fact]
    public void UnreachableHelpersDoNotAcquireTheSelectedStage()
    {
        const string source = "float ResolveMask(float distance) { return AA.Fill(distance); } float4 main(float4 position : SV_POSITION) : SV_TARGET { return float4(ResolveMask(position.x), 0, 0, 1); } float4 alternative(float4 position : POSITION) : SV_POSITION { return position; }";
        Assert.Empty(HlsxStandardLibraryTransform.ValidateEntryPointStage(source, "alternative", HlsxShaderStageMask.Vertex));
        Assert.Empty(HlsxStandardLibraryTransform.ValidateEntryPointStage(source, "main", HlsxShaderStageMask.Pixel));
        Assert.Throws<ArgumentOutOfRangeException>(() => HlsxStandardLibraryTransform.ValidateEntryPointStage(source, "main", HlsxShaderStageMask.AllStages));
    }
}
