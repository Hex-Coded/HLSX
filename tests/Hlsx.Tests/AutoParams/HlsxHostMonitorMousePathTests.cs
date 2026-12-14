using Hlsx.Language.AutoParams;
using Hlsx.Language.ShaderLanguage;
using Xunit;
namespace Hlsx.Language.Tests.AutoParams;
public sealed class HlsxHostMonitorMousePathTests
{
    [Theory]
    [InlineData("Host.Position", GlobalParamId.HostPosition)]
    [InlineData("Host.Size", GlobalParamId.HostSize)]
    [InlineData("Host.Aspect", GlobalParamId.HostAspect)]
    [InlineData("Host.PixelSize", GlobalParamId.HostPixelSize)]
    [InlineData("Monitor.Position", GlobalParamId.MonitorPosition)]
    [InlineData("Monitor.Size", GlobalParamId.MonitorSize)]
    [InlineData("Monitor.Aspect", GlobalParamId.MonitorAspect)]
    [InlineData("Monitor.PixelSize", GlobalParamId.MonitorPixelSize)]
    [InlineData("Mouse.HostPosition", GlobalParamId.MouseHostPosition)]
    [InlineData("Mouse.HostUV", GlobalParamId.MouseHostUV)]
    [InlineData("Mouse.MonitorPosition", GlobalParamId.MouseMonitorPosition)]
    [InlineData("Mouse.MonitorUV", GlobalParamId.MouseMonitorUV)]
    public void GlobalRegistry_ResolvesOnlyCanonicalPaths(string path, GlobalParamId expected)
    {
        Assert.Equal(expected, ShaderGlobalParamRegistry.ResolveShaderPath(path));
        Assert.Equal(GlobalParamId.None, ShaderGlobalParamRegistry.ResolveShaderPath(path.ToLowerInvariant()));
    }
    [Theory]
    [InlineData("Mouse.Position", DrawParamId.MousePosition)]
    [InlineData("Mouse.UV", DrawParamId.MouseUV)]
    [InlineData("Mouse.Delta", DrawParamId.MouseDelta)]
    [InlineData("Mouse.DeltaUV", DrawParamId.MouseDeltaUV)]
    public void DrawRegistry_ResolvesOnlyCanonicalPaths(string path, DrawParamId expected)
    {
        Assert.True(ShaderDrawParamRegistry.TryGetShaderSpec(path, out DrawParamSpec spec));
        Assert.Equal(expected, spec.Id);
        Assert.False(ShaderDrawParamRegistry.TryGetShaderSpec(path.ToLowerInvariant(), out _));
    }
    [Theory]
    [InlineData("hostSize")]
    [InlineData("hostAspect")]
    [InlineData("hostPixelSize")]
    [InlineData("screenPos")]
    [InlineData("screenSize")]
    [InlineData("mouse")]
    [InlineData("mouseUV")]
    [InlineData("mouseDelta")]
    [InlineData("mouseDeltaUV")]
    [InlineData("mouseHost")]
    [InlineData("mouseHostUV")]
    [InlineData("mouseScreen")]
    [InlineData("mouseScreenUV")]
    public void OldFlatPaths_HaveNoEngineMeaning(string oldPath)
    {
        Assert.False(HlsxEngineValuePaths.IsEngineValuePath(oldPath));
        Assert.Equal(GlobalParamId.None, ShaderGlobalParamRegistry.ResolveShaderPath(oldPath));
        Assert.False(ShaderDrawParamRegistry.TryGetShaderSpec(oldPath, out _));
    }
    [Fact]
    public void UsageIndex_RecognizesCanonicalPathsWithWhitespaceAroundDots()
    {
        const string source = "float4 main(float4 p : SV_POSITION) : SV_TARGET { return Host . Size.x + Monitor.Position.x + Mouse . HostPosition.x + Mouse.DeltaUV.x; }";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        Assert.True(usage.ReferencesGlobal(GlobalParamId.HostSize));
        Assert.True(usage.ReferencesGlobal(GlobalParamId.MonitorPosition));
        Assert.True(usage.ReferencesGlobal(GlobalParamId.MouseHostPosition));
        Assert.True(usage.ReferencesDraw(DrawParamId.MouseDeltaUV));
        Assert.True(usage.RequiresContinuousRendering);
    }
    [Theory]
    [InlineData("Widget.VisualScale")]
    [InlineData("Widget.VisualOffset")]
    [InlineData("Widget.VisualOpacity")]
    public void PresentationValues_HaveNoHlsxEngineMeaning(string path)
    {
        Assert.False(HlsxEngineValuePaths.IsEngineValuePath(path));
        Assert.False(ShaderDrawParamRegistry.TryGetShaderSpec(path, out _));
        Assert.False(ShaderDrawParamRegistry.TryGetStorageSpec("_widget" + path["Widget.".Length..], out _));
    }
    [Fact]
    public void UsageIndex_DoesNotTreatOldFlatNamesAsEngineValues()
    {
        const string source = """
float4 main(float4 p : SV_POSITION) : SV_TARGET
{
    return hostSize.x + screenSize.x + mouse.x + mouseDelta.x;
}
""";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        Assert.False(usage.HasAnyReferences);
        Assert.Empty(usage.ReferencedGlobalIds);
        Assert.Empty(usage.ReferencedDrawIds);
    }
    [Fact]
    public void FlatStorageBackend_RewritesCanonicalPaths()
    {
        const string source = "float x = Host.Size.x + Monitor.Position.x + Mouse.Position.x + Mouse.DeltaUV.x;";
        HlsxBackendSource result = HlsxBackendSourceTransform.ForFlatStorageBackend(source);
        Assert.Contains(ShaderGlobalParamRegistry.StorageName(GlobalParamId.HostSize), result.Source, StringComparison.Ordinal);
        Assert.Contains(ShaderGlobalParamRegistry.StorageName(GlobalParamId.MonitorPosition), result.Source, StringComparison.Ordinal);
        Assert.Contains(ShaderDrawParamRegistry.StorageName(DrawParamId.MousePosition), result.Source, StringComparison.Ordinal);
        Assert.Contains(ShaderDrawParamRegistry.StorageName(DrawParamId.MouseDeltaUV), result.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("Host.Size", result.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("Mouse.Position", result.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void ConstantBufferLayouts_MatchCanonicalAbi()
    {
        int globalSize = ShaderGlobalParamRegistry.Layout.SizeInBytes;
        Assert.Equal(HlsxConventions.CBuffer.DrawSizeInBytes, ShaderDrawParamRegistry.Layout.SizeInBytes);
        Assert.Equal(192, ShaderDrawParamRegistry.Layout.SizeInBytes);
        Assert.Equal(HlsxConventions.CBuffer.GlobalSizeInBytes, globalSize);
        Assert.True(globalSize > 0);
        Assert.Equal(0, globalSize % 16);
    }
}
