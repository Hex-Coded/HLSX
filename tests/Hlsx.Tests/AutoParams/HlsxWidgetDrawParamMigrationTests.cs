using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.Materials;
using Xunit;

namespace Hlsx.Tests;

public sealed class HlsxWidgetDrawParamMigrationTests
{
    [Theory]
    [InlineData("Widget.IsHovered", DrawParamId.IsHovered)]
    [InlineData("Widget.IsPressed", DrawParamId.IsPressed)]
    [InlineData("Widget.IsSelected", DrawParamId.IsSelected)]
    [InlineData("Widget.TimeHovered", DrawParamId.TimeHovered)]
    [InlineData("Widget.ViewportPosition", DrawParamId.ViewportPos)]
    public void Registry_ResolvesOnlyCanonicalWidgetPaths(string path, DrawParamId expected)
    {
        Assert.True(ShaderDrawParamRegistry.TryGetShaderSpec(path, out DrawParamSpec spec));
        Assert.Equal(expected, spec.Id);
        Assert.False(ShaderDrawParamRegistry.TryGetShaderSpec(path.ToLowerInvariant(), out _));
    }

    [Fact]
    public void OldBareNames_HaveNoEngineMeaning()
    {
        Assert.False(ShaderDrawParamRegistry.TryGetShaderSpec("IsSelected", out _));
        Assert.False(ShaderDrawParamRegistry.TryGetShaderSpec("timeHovered", out _));
    }

    [Fact]
    public void UsageIndex_RecognizesWhitespaceAroundWidgetPathDots()
    {
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build("float x = Widget . TimeHovered + Widget.IsSelected;");
        Assert.True(usage.ReferencesDraw(DrawParamId.TimeHovered));
        Assert.True(usage.ReferencesDraw(DrawParamId.IsSelected));
        Assert.True(usage.RequiresContinuousRendering);
    }

    [Fact]
    public void UsageIndex_IgnoresCommentsAndDeclarations()
    {
        const string source = @"
// Widget.TimeHovered
/* Widget.TimeHovered */
cbuffer Params : register(b0) { float WidgetTimeHovered; }
float4 main(float4 p : SV_POSITION) : SV_TARGET { return 0; }";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        Assert.False(usage.ReferencesDraw(DrawParamId.TimeHovered));
    }

    [Fact]
    public void Analyzer_InjectsWidgetDrawValueWithoutB0Declaration()
    {
        const string source = "float4 main(float4 p : SV_POSITION) : SV_TARGET { return Widget.TimeHovered + Widget.IsSelected; }";
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        Assert.Contains(document.Parameters, p => p.Name == ShaderDrawParamRegistry.StorageName(DrawParamId.TimeHovered) && p.Role == ShaderParamRole.Draw && p.IsAutomatic);
        Assert.Contains(document.Parameters, p => p.Name == ShaderDrawParamRegistry.StorageName(DrawParamId.IsSelected) && p.Role == ShaderParamRole.Draw && p.IsAutomatic);
    }

    [Fact]
    public void OldB0AutoName_IsAnOrdinaryUserParameter()
    {
        const string source = "cbuffer ShaderParams : register(b0) { float timeHovered = 2.0; }; float4 main(float4 p : SV_POSITION) : SV_TARGET { return timeHovered; }";
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        HlsxParameterSnapshot parameter = Assert.Single(document.Parameters.Where(p => p.Name == "timeHovered"));
        Assert.Equal(ShaderParamRole.User, parameter.Role);
        Assert.False(parameter.IsAutomatic);
        Assert.False(document.Features.UsesWidgetState);
    }

    [Fact]
    public void FlatStorageBackend_RewritesWidgetPaths()
    {
        HlsxBackendSource result = HlsxBackendSourceTransform.ForFlatStorageBackend("float x = Widget.TimeHovered + Widget.IsSelected;");
        Assert.Contains(ShaderDrawParamRegistry.StorageName(DrawParamId.TimeHovered), result.Source, StringComparison.Ordinal);
        Assert.Contains(ShaderDrawParamRegistry.StorageName(DrawParamId.IsSelected), result.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("Widget.TimeHovered", result.Source, StringComparison.Ordinal);
    }
}
