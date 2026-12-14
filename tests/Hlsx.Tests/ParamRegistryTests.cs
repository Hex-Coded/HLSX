using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Materials;
using Hlsx.Language.ShaderLanguage;
namespace Hlsx.Language.Tests.AutoParams;
public class ParamRegistryTests
{
    [Fact]
    public void EveryDrawSpec_HasLayoutOffset()
    {
        CBufferLayout layout = ShaderDrawParamRegistry.Layout;
        foreach(DrawParamSpec spec in ShaderDrawParamRegistry.StorageSpecs)
        {
            int offset = layout.OffsetOf(spec.Name);
            Assert.InRange(offset, 0, layout.SizeInBytes - 4);
        }
    }
    [Fact]
    public void EveryGlobalSpec_HasLayoutOffset()
    {
        CBufferLayout layout = ShaderGlobalParamRegistry.Layout;
        foreach(GlobalParamSpec spec in ShaderGlobalParamRegistry.StorageSpecs)
        {
            int offset = layout.OffsetOf(spec.Name);
            Assert.InRange(offset, 0, layout.SizeInBytes - 4);
        }
    }
    [Fact]
    public void EveryDrawParamId_ExceptNone_HasSpec()
    {
        foreach(DrawParamId id in Enum.GetValues<DrawParamId>())
            if(id != DrawParamId.None)
                Assert.True(ShaderDrawParamRegistry.TryGetSpec(id, out _), $"No spec for {id}");
    }
    [Fact]
    public void EveryGlobalParamId_ExceptNone_HasSpec()
    {
        foreach(GlobalParamId id in Enum.GetValues<GlobalParamId>())
            if(id != GlobalParamId.None)
                Assert.True(ShaderGlobalParamRegistry.TryGetSpec(id, out _), $"No spec for {id}");
    }
    [Theory]
    [MemberData(nameof(AllNameLists))]
    public void Names_AreUnique(string[] names)
    {
        HashSet<string> set = new(StringComparer.Ordinal);
        foreach(string name in names)
            Assert.True(set.Add(name), $"Duplicate param name '{name}'");
    }
    [Theory]
    [InlineData("Time")]
    [InlineData("Host.Size")]
    [InlineData("Mouse.Position")]
    [InlineData("Widget.TimeHovered")]
    [InlineData("Size")]
    public void CanonicalEnginePaths_AreRecognized(string path) => Assert.True(HlsxEngineValuePaths.IsEngineValuePath(path));
    [Theory]
    [InlineData("time")]
    [InlineData("hostSize")]
    [InlineData("mouse")]
    [InlineData("timeHovered")]
    [InlineData("isClicked")]
    public void OldFlatNames_AreNotEnginePaths(string name) => Assert.False(HlsxEngineValuePaths.IsEngineValuePath(name));
    [Theory]
    [InlineData("scrollOffset")]
    [InlineData("isClicked")]
    [InlineData("timeHovered")]
    public void OldFlatNames_DeclaredInB0_AreOrdinaryUserParameters(string name)
    {
        string hlsl = $"cbuffer Params : register(b0) {{ float {name}; }};";
        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(hlsl);
        HlsxParameterSnapshot parameter = Assert.Single(doc.Parameters, x => x.Name == name);
        Assert.False(parameter.IsAutomatic);
        Assert.DoesNotContain(doc.Diagnostics, d => d.Severity == HlsxDiagnosticSeverity.Error);
    }
    [Fact]
    public void BareCanonicalDrawName_DeclaredInB0_IsReserved()
    {
        const string hlsl = "cbuffer Params : register(b0) { float2 Size; };";
        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(hlsl);
        Assert.Contains(doc.Diagnostics, d => d.Severity == HlsxDiagnosticSeverity.Error && d.Code == HlsxDiagnosticCodes.ReservedBuiltinName);
    }
    [Fact]
    public void EngineValueRecognition_SpansGlobalAndDrawRegistriesOnly()
    {
        Assert.True(HlsxEngineValuePaths.IsEngineValuePath("Time"));
        Assert.True(HlsxEngineValuePaths.IsEngineValuePath("Widget.TimeHovered"));
        Assert.True(HlsxEngineValuePaths.IsEngineValuePath("Mouse.Position"));
        Assert.True(HlsxEngineValuePaths.IsEngineValuePath("Size"));
        Assert.False(HlsxEngineValuePaths.IsEngineValuePath("timeHovered"));
        Assert.False(HlsxEngineValuePaths.IsEngineValuePath("myUserColor"));
    }
    [Theory]
    [InlineData("_Size")]
    [InlineData("_mousePosition")]
    [InlineData("_PixelSize")]
    [InlineData("_widgetScrollOffset")]
    public void Draw_storage_names_are_recognized(string storageName)
    {
        Assert.True(ShaderDrawParamRegistry.IsStorageName(storageName));
    }
    [Fact]
    public void Draw_registry_keeps_raster_target_state_storage_only()
    {
        string[] removedPresentationStorageNames = ["_widgetVisualScale", "_widgetVisualOffset", "_widgetVisualOpacity"];
        string[] removedPresentationShaderPaths = ["Widget.VisualScale", "Widget.VisualOffset", "Widget.VisualOpacity"];
        foreach(string name in removedPresentationStorageNames)
            Assert.False(ShaderDrawParamRegistry.TryGetStorageSpec(name, out _));
        foreach(string path in removedPresentationShaderPaths)
            Assert.False(ShaderDrawParamRegistry.TryGetShaderSpec(path, out _));

        Assert.True(ShaderDrawParamRegistry.TryGetStorageSpec("_rasterTargetPosition", out DrawParamSpec position));
        Assert.True(ShaderDrawParamRegistry.TryGetStorageSpec("_rasterTargetSize", out DrawParamSpec size));
        Assert.Equal(DrawParamId.RasterTargetPosition, position.Id);
        Assert.Equal(DrawParamId.RasterTargetSize, size.Id);
        Assert.False(ShaderDrawParamRegistry.TryGetShaderSpec("_rasterTargetPosition", out _));
        Assert.False(ShaderDrawParamRegistry.TryGetShaderSpec("_rasterTargetSize", out _));
        Assert.DoesNotContain("_rasterTargetPosition", ShaderDrawParamRegistry.ShaderPaths);
        Assert.DoesNotContain("_rasterTargetSize", ShaderDrawParamRegistry.ShaderPaths);
        Assert.Equal("c10.z", ShaderDrawParamRegistry.Layout.PackOffsetOf("_rasterTargetPosition"));
        Assert.Equal("c11.x", ShaderDrawParamRegistry.Layout.PackOffsetOf("_rasterTargetSize"));
        Assert.Equal(192, ShaderDrawParamRegistry.Layout.SizeInBytes);
    }
    public static IEnumerable<object[]> AllNameLists()
    {
        yield return new object[] { ShaderDrawParamRegistry.StorageNames };
        yield return new object[] { ShaderDrawParamRegistry.ShaderPaths };
        yield return new object[] { ShaderGlobalParamRegistry.StorageNames };
        yield return new object[] { ShaderGlobalParamRegistry.ShaderPaths };
    }
}
