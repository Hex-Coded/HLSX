using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.AutoParams;

public sealed class ShaderDrawParamRegistryTests
{
    [Theory]
    [InlineData("timeHovered")]
    [InlineData("isClicked")]
    [InlineData("scrollOffset")]
    [InlineData("viewportSize")]
    [InlineData("isDragging")]
    public void LegacyInteractionNames_AreNeitherDrawStorageNamesNorEnginePaths(string name)
    {
        Assert.False(ShaderDrawParamRegistry.IsStorageName(name));
        Assert.False(HlsxEngineValuePaths.IsEngineValueNameOrPath(name));
    }

    [Theory]
    [InlineData("_Size")]
    [InlineData("_mousePosition")]
    [InlineData("_mouseDelta")]
    [InlineData("_widgetTimeHovered")]
    [InlineData("_widgetScrollOffset")]
    public void CanonicalDrawStorageNames_AreRecognized(string name)
    {
        Assert.True(ShaderDrawParamRegistry.IsStorageName(name));
        Assert.True(HlsxEngineValuePaths.IsEngineValueNameOrPath(name));
    }

    [Theory]
    [InlineData("Size")]
    [InlineData("Mouse.Position")]
    [InlineData("Mouse.Delta")]
    [InlineData("Widget.TimeHovered")]
    [InlineData("Widget.ScrollOffset")]
    [InlineData("Rand.Widget")]
    public void CanonicalDrawShaderPaths_AreRecognized(string path)
    {
        Assert.True(ShaderDrawParamRegistry.TryGetShaderSpec(path, out _));
        Assert.True(HlsxEngineValuePaths.IsEngineValueNameOrPath(path));
    }
    [Fact]
    public void Registry_ShaderAndStorageSurfaces_AreExplicitAndAligned()
    {
        Assert.Equal(ShaderDrawParamRegistry.ShaderSpecs.Count, ShaderDrawParamRegistry.ShaderPaths.Length);
        Assert.Equal(ShaderDrawParamRegistry.StorageSpecs.Count, ShaderDrawParamRegistry.StorageNames.Length);

        for(int i = 0; i < ShaderDrawParamRegistry.ShaderSpecs.Count; i++)
            Assert.Equal(ShaderDrawParamRegistry.ShaderSpecs[i].ShaderPath, ShaderDrawParamRegistry.ShaderPaths[i]);

        for(int i = 0; i < ShaderDrawParamRegistry.StorageSpecs.Count; i++)
            Assert.Equal(ShaderDrawParamRegistry.StorageSpecs[i].Name, ShaderDrawParamRegistry.StorageNames[i]);
    }

    [Theory]
    [InlineData("Card.Available")]
    [InlineData("Card.Index")]
    [InlineData("Card.Count")]
    [InlineData("Card.IsSelected")]
    [InlineData("Card.IsHovered")]
    [InlineData("Card.IsPressed")]
    [InlineData("Card.Order")]
    [InlineData("Card.Depth")]
    [InlineData("Card.Window.IsMinimized")]
    [InlineData("Card.Process.Pid")]
    [InlineData("Card.Process.Id")]
    public void AltTabCardShaderPaths_AreNotCoreHlsxDrawValues(string path)
    {
        Assert.False(ShaderDrawParamRegistry.TryGetShaderSpec(path, out _));
        Assert.False(HlsxEngineValuePaths.IsEngineValueNameOrPath(path));
    }

    [Theory]
    [InlineData("_time")]
    [InlineData("_frame")]
    [InlineData("_randomG")]
    [InlineData("Time")]
    [InlineData("Time.Frame")]
    [InlineData("Rand.Global")]
    [InlineData("Host.Size")]
    [InlineData("Monitor.Size")]
    public void CanonicalGlobalStorageNamesAndPaths_RemainEngineProvided(string name)
    {
        Assert.True(HlsxEngineValuePaths.IsEngineValueNameOrPath(name));
    }

    [Theory]
    [InlineData("_sinTime")]
    [InlineData("_cosTime")]
    [InlineData("Time.Sin")]
    [InlineData("Time.Cos")]
    [InlineData("mouse")]
    [InlineData("mouseDelta")]
    [InlineData("screenSize")]
    [InlineData("resolution")]
    [InlineData("timeHovered")]
    [InlineData("isClicked")]
    [InlineData("scrollOffset")]
    [InlineData("viewportSize")]
    [InlineData("isDragging")]
    [InlineData("_mouse")]
    [InlineData("_resolution")]
    public void RemovedRuntimeNames_AreNotRecognized(string name)
    {
        Assert.False(ShaderDrawParamRegistry.IsStorageName(name));
        Assert.False(HlsxEngineValuePaths.IsEngineValueNameOrPath(name));
    }

    [Theory]
    [InlineData("Card.SelectedIndex")]
    [InlineData("Card.HoveredIndex")]
    [InlineData("Card.PressedIndex")]
    public void SwitcherWideCardIndices_AreNotPartOfTheCardContext(string path)
    {
        Assert.False(ShaderDrawParamRegistry.TryGetShaderSpec(path, out _));
        Assert.False(HlsxEngineValuePaths.IsEngineValueNameOrPath(path));
    }

    [Theory]
    [InlineData("color")]
    [InlineData("intensity")]
    [InlineData("customValue")]
    [InlineData("main")]
    [InlineData("time")]
    [InlineData("fps")]
    [InlineData("cpu")]
    public void UserParameterNames_AreNotEngineProvided(string name)
    {
        Assert.False(ShaderDrawParamRegistry.IsStorageName(name));
        Assert.False(HlsxEngineValuePaths.IsEngineValueNameOrPath(name));
    }
}