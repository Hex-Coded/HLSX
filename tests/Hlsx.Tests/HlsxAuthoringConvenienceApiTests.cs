using Hlsx.Language.Editor.Intellisense;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.StandardLibrary;
using Xunit;

namespace Hlsx.Tests;

public sealed class HlsxAuthoringConvenienceApiTests
{
    [Fact]
    public void UvCell_IsNotPartOfV1AuthoringSurface()
    {
        Assert.False(HlsxStandardLibraryRegistry.ByPath.ContainsKey("UV.Cell"));
        Assert.False(HlsxAuthoringTypeIntellisenseCatalog.TryGetMembers("UVCell", out _));
        Assert.True(HlsxAuthoringTypeIntellisenseCatalog.TryGetMembers("WorleyResult", out _));
    }

    [Fact]
    public void AutomaticAaConvenienceOverloads_RequirePixelDerivatives_WhileExplicitSoftnessDoesNot()
    {
        AssertAutomaticAndExplicitAa("AA.Step", 2, 3);
        AssertAutomaticAndExplicitAa("AA.InnerOutline", 2, 3);

        HlsxStandardLibraryOverload softness = Assert.Single(HlsxStandardLibraryRegistry.ByPath["AA.Softness"].Overloads);
        Assert.Equal(HlsxShaderStageMask.Pixel, softness.AllowedStages);
        Assert.Equal(HlsxShaderCapability.Derivatives, softness.RequiredCapabilities);
    }

    [Fact]
    public void NormalFromHeight_IsExplicitlyPixelDerivativeBased()
    {
        HlsxStandardLibrarySymbol symbol = HlsxStandardLibraryRegistry.ByPath["Normal.FromHeight"];

        Assert.Equal(new[] { "float3 Normal.FromHeight(float height)", "float3 Normal.FromHeight(float height, float strength)" }, symbol.Signatures);
        Assert.All(symbol.Overloads, overload =>
        {
            Assert.Equal(HlsxShaderStageMask.Pixel, overload.AllowedStages);
            Assert.Equal(HlsxShaderCapability.Derivatives, overload.RequiredCapabilities);
        });
    }

    [Fact]
    public void ArcAndSector_ExposeUnambiguousStartAndSweepContract()
    {
        Assert.Equal(new[] { "float Shapes.Arc(float2 value, float radius, float startAngle, float sweepAngle)" }, HlsxStandardLibraryRegistry.ByPath["Shapes.Arc"].Signatures);
        Assert.Equal(new[] { "float Shapes.Sector(float2 value, float radius, float startAngle, float sweepAngle)" }, HlsxStandardLibraryRegistry.ByPath["Shapes.Sector"].Signatures);
        Assert.Contains(HlsxStandardLibraryRegistry.ByPath["Shapes.Sector"].Documentation.Facts, fact => fact.Label == "Positive sweep" && fact.Value.Contains("clockwise", StringComparison.OrdinalIgnoreCase));
    }

    static void AssertAutomaticAndExplicitAa(string path, int automaticParameterCount, int explicitParameterCount)
    {
        HlsxStandardLibrarySymbol symbol = HlsxStandardLibraryRegistry.ByPath[path];
        HlsxStandardLibraryOverload automatic = Assert.Single(symbol.Overloads.Where(overload => overload.ParameterCount == automaticParameterCount));
        HlsxStandardLibraryOverload explicitSoftness = Assert.Single(symbol.Overloads.Where(overload => overload.ParameterCount == explicitParameterCount));

        Assert.Equal(HlsxShaderStageMask.Pixel, automatic.AllowedStages);
        Assert.Equal(HlsxShaderCapability.Derivatives, automatic.RequiredCapabilities);
        Assert.Equal(HlsxShaderStageMask.AllStages, explicitSoftness.AllowedStages);
        Assert.Equal(HlsxShaderCapability.None, explicitSoftness.RequiredCapabilities);
    }
}
