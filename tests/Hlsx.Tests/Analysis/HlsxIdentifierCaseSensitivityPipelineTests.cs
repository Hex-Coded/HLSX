using System.Globalization;
using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.Binding;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Materials;
using Xunit;

namespace Hlsx.Language.Tests.Analysis;

public sealed class HlsxIdentifierCaseSensitivityPipelineTests
{
    [Fact]
    public void DocumentAnalyzer_PreservesCaseDistinctParameterAndResourceNames()
    {
        AssertDocumentAnalysisContract("fact");
    }

    [Fact]
    public void EngineParamSet_DifferentlyCasedStorageDeclarationDoesNotSuppressReferencedGlobal()
    {
        AssertEngineParameterContract();
    }

    [Fact]
    public void Registries_RequireExactEngineAndRuntimeNameCasing()
    {
        AssertRegistryContract();
    }

    [Fact]
    public void BindingMap_PreservesCaseDistinctSourceNames()
    {
        AssertBindingContract();
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("tr-TR")]
    public void IdentifierPipeline_IsCultureInvariant(string cultureName)
    {
        using CultureScope _ = new(cultureName);

        AssertDocumentAnalysisContract(cultureName);
        AssertEngineParameterContract();
        AssertRegistryContract();
        AssertBindingContract();
    }

    static void AssertDocumentAnalysisContract(string sourceTag)
    {
        string hlsl = """
Texture2D mediaTex : register(t0); // [Media("Lower Media")]
Texture2D MediaTex : register(t1); // [Media("Upper Media")]

cbuffer ShaderParams : register(b0)
{
    float amount = 0.25;
    float Amount = 0.75;
};

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float4 a = mediaTex.Load(int3(0, 0, 0));
    float4 b = MediaTex.Load(int3(0, 0, 0));
    return a + b + float4((amount + Amount).xxx, 1.0);
}
""" + "\n// " + sourceTag;

        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(hlsl);

        Assert.Equal(2, document.Parameters.Count(parameter => parameter.Name is "amount" or "Amount"));
        Assert.Contains(document.Parameters, parameter => string.Equals(parameter.Name, "amount", StringComparison.Ordinal));
        Assert.Contains(document.Parameters, parameter => string.Equals(parameter.Name, "Amount", StringComparison.Ordinal));

        Assert.Equal(2, document.Resources.Count(resource => resource.Name is "mediaTex" or "MediaTex"));
        Assert.Contains(document.Resources, resource => string.Equals(resource.Name, "mediaTex", StringComparison.Ordinal));
        Assert.Contains(document.Resources, resource => string.Equals(resource.Name, "MediaTex", StringComparison.Ordinal));

        Assert.DoesNotContain(document.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.DuplicateParameterName);
        Assert.DoesNotContain(document.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.DuplicateResourceName);
    }

    static void AssertEngineParameterContract()
    {
        string canonicalStorageName = ShaderGlobalParamRegistry.StorageName(GlobalParamId.Time);

        List<ShaderParameter> generated = EngineParamSet.CreateReferencedImplicitParameters("float x = Time;", ["_TIME"]).ToList();

        ShaderParameter time = Assert.Single(generated, parameter => string.Equals(parameter.Name, canonicalStorageName, StringComparison.Ordinal));

        Assert.Equal(ShaderParamRole.Global, time.Role);
        Assert.True(time.IsAutomatic);
    }

    static void AssertRegistryContract()
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec("Time", out GlobalParamSpec time));
        Assert.Equal(GlobalParamId.Time, time.Id);

        Assert.False(ShaderGlobalParamRegistry.TryGetShaderSpec("time", out _));
        Assert.False(ShaderGlobalParamRegistry.TryGetShaderSpec("TIME", out _));

        Assert.True(ShaderGlobalParamRegistry.TryGetStorageSpec("_time", out GlobalParamSpec storage));
        Assert.Equal(GlobalParamId.Time, storage.Id);

        Assert.False(ShaderGlobalParamRegistry.TryGetStorageSpec("_TIME", out _));

        Assert.True(ShaderRuntimeParamRegistry.IsRuntimeOnlyName("_time"));
        Assert.False(ShaderRuntimeParamRegistry.IsRuntimeOnlyName("_TIME"));

        Assert.True(ShaderRuntimeParamRegistry.IsKnownRuntimeName("Time"));
        Assert.False(ShaderRuntimeParamRegistry.IsKnownRuntimeName("time"));
    }

    static void AssertBindingContract()
    {
        List<ShaderParameter> parameters =
        [
            new ShaderParameter { Name = "amount", Type = "float" },
            new ShaderParameter { Name = "Amount", Type = "float" }
        ];

        List<ShaderResourceDeclaration> resources =
        [
            new ShaderResourceDeclaration { Name = "mediaTex", Slot = 0 },
            new ShaderResourceDeclaration { Name = "MediaTex", Slot = 1 }
        ];

        HlsxBindingMap map = HlsxBindingMap.Build(parameters, resources);

        Assert.True(map.TryGetParameterByHlsxName("amount", out HlsxParameterBinding lowerParameter));
        Assert.True(map.TryGetParameterByHlsxName("Amount", out HlsxParameterBinding upperParameter));
        Assert.False(map.TryGetParameterByHlsxName("AMOUNT", out _));

        Assert.Equal("amount", lowerParameter.Dx11Name);
        Assert.Equal("Amount", upperParameter.Dx11Name);

        Assert.True(map.TryGetResourceByHlsxName("mediaTex", out HlsxResourceBinding lowerResource));
        Assert.True(map.TryGetResourceByHlsxName("MediaTex", out HlsxResourceBinding upperResource));
        Assert.False(map.TryGetResourceByHlsxName("MEDIATEX", out _));

        Assert.Equal("t0", lowerResource.Dx11Register);
        Assert.Equal("t1", upperResource.Dx11Register);
    }

    sealed class CultureScope : IDisposable
    {
        readonly CultureInfo previousCulture;
        readonly CultureInfo previousUiCulture;

        public CultureScope(string cultureName)
        {
            previousCulture = CultureInfo.CurrentCulture;
            previousUiCulture = CultureInfo.CurrentUICulture;

            CultureInfo culture = CultureInfo.GetCultureInfo(cultureName);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
        }

        public void Dispose()
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }
}