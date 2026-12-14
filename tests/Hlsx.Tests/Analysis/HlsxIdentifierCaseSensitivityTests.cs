using System;
using System.Collections.Generic;
using System.Globalization;
using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.Materials;
using Hlsx.Language.ShaderLanguage;
using Xunit;

namespace Hlsx.Language.Tests.Analysis;

public sealed class HlsxIdentifierCaseSensitivityTests
{
    public static TheoryData<string> SupportedCultures => new()
    {
        "en-US",
        "de-DE",
        "fr-FR",
        "tr-TR"
    };

    [Fact]
    public void SourceReflection_PreservesDifferentlyCasedParameterNames()
    {
        AssertSourceReflectionContract();
    }

    [Fact]
    public void ParameterMetadata_AppliesOnlyToExactIdentifierCase()
    {
        AssertMetadataContract();
    }

    [Fact]
    public void HideIfLookup_DoesNotResolveDifferentlyCasedParameter()
    {
        AssertHideIfContract();
    }

    [Fact]
    public void EnginePaths_AreCaseSensitiveAndLegacyMetricsAreExplicit()
    {
        AssertEnginePathContract();
    }

    [Fact]
    public void DeclarationResourceAndSamplerIdentity_IsExactCase()
    {
        AssertDeclarationResourceAndSamplerContract();
    }

    [Theory]
    [MemberData(nameof(SupportedCultures))]
    public void IdentifierAndNumericResults_AreCultureInvariant(string cultureName)
    {
        using CultureScope _ = new(cultureName);

        ShaderDefaultsParser.EvictParseCache();

        AssertSourceReflectionContract();
        AssertMetadataContract();
        AssertHideIfContract();
        AssertEnginePathContract();
        AssertDeclarationResourceAndSamplerContract();
    }

    static void AssertSourceReflectionContract()
    {
        const string hlsl = """
cbuffer ShaderParams : register(b0)
{
    float amount = 0.25;
    float Amount = 2.0;
};
""";

        List<ShaderParameter> reflected = HlsxSourceParameterReflector.ReflectParameters(hlsl);

        Assert.Equal(2, reflected.Count);

        ShaderParameter lower = Assert.Single(reflected, parameter => string.Equals(parameter.Name, "amount", StringComparison.Ordinal));
        ShaderParameter upper = Assert.Single(reflected, parameter => string.Equals(parameter.Name, "Amount", StringComparison.Ordinal));

        Assert.Equal(0.25f, Assert.IsType<float>(lower.Value));
        Assert.Equal(2.0f, Assert.IsType<float>(upper.Value));
    }

    static void AssertMetadataContract()
    {
        const string hlsl = """
cbuffer ShaderParams : register(b0)
{
    float amount = 0.25; // [Range(0, 1)] [Step(0.05)] [Tooltip("lower amount")]
    float Amount = 2.0;
};
""";

        ShaderDefaultsParser.EvictParseCache();

        ShaderDefaultsParser.ParsedCBufferB0 parsed = ShaderDefaultsParser.GetOrParseCBufferB0(hlsl);
        List<ShaderParameter> reflected = HlsxSourceParameterReflector.ReflectParameters(hlsl);

        ShaderDefaultsParser.ApplyToReflectedParameters(reflected, parsed);

        ShaderParameter lower = Assert.Single(reflected, parameter => string.Equals(parameter.Name, "amount", StringComparison.Ordinal));
        ShaderParameter upper = Assert.Single(reflected, parameter => string.Equals(parameter.Name, "Amount", StringComparison.Ordinal));

        Assert.True(lower.HasExplicitRangeHint);
        Assert.Equal(0f, lower.MinValue);
        Assert.Equal(1f, lower.MaxValue);
        Assert.Equal(0.05f, lower.Step);
        Assert.Equal("lower amount", lower.Tooltip);
        Assert.Equal(0.25f, Assert.IsType<float>(lower.Value));

        Assert.False(upper.HasExplicitRangeHint);
        Assert.Equal(0f, upper.Step);
        Assert.Null(upper.Tooltip);
        Assert.Equal(2.0f, Assert.IsType<float>(upper.Value));

        HlsxParameterRestoreHints restoreHints = HlsxParameterRestoreHints.FromParsedCBuffer(parsed);

        Assert.True(restoreHints.HasDeclaredRange("amount"));
        Assert.False(restoreHints.HasDeclaredRange("Amount"));
    }

    static void AssertHideIfContract()
    {
        const string hlsl = """
cbuffer ShaderParams : register(b0)
{
    float amount = 0.0;
    float Amount = 1.0;
    float detail = 1.0; // [HideIf(amount > 0.5)]
};
""";

        ShaderDefaultsParser.EvictParseCache();

        ShaderDefaultsParser.ParsedCBufferB0 parsed = ShaderDefaultsParser.GetOrParseCBufferB0(hlsl);
        HideIfNode hideIf = parsed.HideIfParams["detail"];

        List<ShaderParameter> wrongCaseOnly =
        [
            new ShaderParameter
            {
                Name = "Amount",
                Type = "float",
                Value = 1.0f
            }
        ];

        Assert.Null(ShaderParameterVisibilityEvaluator.LookupParameterValue(wrongCaseOnly, "amount"));

        bool hiddenByWrongCase = ShaderParameterVisibilityEvaluator.ShouldHide(false, hideIf, name => ShaderParameterVisibilityEvaluator.LookupParameterValue(wrongCaseOnly, name));

        Assert.False(hiddenByWrongCase);

        List<ShaderParameter> exactCase =
        [
            new ShaderParameter
            {
                Name = "amount",
                Type = "float",
                Value = 1.0f
            }
        ];

        bool hiddenByExactCase = ShaderParameterVisibilityEvaluator.ShouldHide(false, hideIf, name => ShaderParameterVisibilityEvaluator.LookupParameterValue(exactCase, name));

        Assert.True(hiddenByExactCase);
        Assert.True(ShaderParameterVisibilityEvaluator.ReferencesParameter(hideIf, "amount"));
        Assert.False(ShaderParameterVisibilityEvaluator.ReferencesParameter(hideIf, "Amount"));
    }

    static void AssertDeclarationResourceAndSamplerContract()
    {
        const string hlsl = """
cbuffer ShaderParams : register(b0)
{
    float amount = 0.25;
    float Amount = 2.0;
};

cbuffer shaderParams : register(b4)
{
    float other = 1.0;
};

Texture2D inputTex : register(t0);
Texture2D InputTex : register(t1);
SamplerState linearSampler : register(s0);
SamplerState LinearSampler : register(s1);
""";

        HlsxSourceDeclarationIndex index = HlsxSourceDeclarationIndex.Build(hlsl);
        Assert.True(index.FindParameterDeclarationIndex("amount") >= 0);
        Assert.True(index.FindParameterDeclarationIndex("Amount") >= 0);
        Assert.Equal(-1, index.FindParameterDeclarationIndex("AMOUNT"));
        Assert.True(index.FindResourceDeclarationIndex("inputTex") >= 0);
        Assert.True(index.FindResourceDeclarationIndex("InputTex") >= 0);
        Assert.Equal(-1, index.FindResourceDeclarationIndex("INPUTTEX"));

        Assert.True(HlsxSourceDeclarationFinder.FindNameIndex(hlsl, "amount") >= 0);
        Assert.True(HlsxSourceDeclarationFinder.FindNameIndex(hlsl, "Amount") >= 0);
        Assert.Equal(-1, HlsxSourceDeclarationFinder.FindNameIndex(hlsl, "AMOUNT"));

        IReadOnlyList<HlsxSamplerDeclaration> samplers = HlsxSamplerParser.Parse(hlsl);
        Assert.Contains(samplers, sampler => string.Equals(sampler.Name, "linearSampler", StringComparison.Ordinal));
        Assert.Contains(samplers, sampler => string.Equals(sampler.Name, "LinearSampler", StringComparison.Ordinal));

        Assert.True(HlslCBufferReader.TryFindCBufferByName(hlsl, "ShaderParams", out HlslCBufferBody upperBuffer));
        Assert.Equal(0, upperBuffer.RegisterIndex);
        Assert.True(HlslCBufferReader.TryFindCBufferByName(hlsl, "shaderParams", out HlslCBufferBody lowerBuffer));
        Assert.Equal(4, lowerBuffer.RegisterIndex);
        Assert.False(HlslCBufferReader.TryFindCBufferByName(hlsl, "SHADERPARAMS", out _));

        const string textureSource = "Texture2D inputTex : register(t0);";
        Assert.Equal(textureSource, ShaderResourceAnnotationUpdater.SetLiveAudioAnnotation(textureSource, "InputTex", 0, "Input"));
        Assert.Contains("[AudioTexture", ShaderResourceAnnotationUpdater.SetLiveAudioAnnotation(textureSource, "inputTex", 0, "Input"), StringComparison.Ordinal);
    }

    static void AssertEnginePathContract()
    {
        Assert.True(HlsxEngineValuePaths.IsEngineValueNameOrPath("Time"));
        Assert.False(HlsxEngineValuePaths.IsEngineValueNameOrPath("time"));
        Assert.False(HlsxEngineValuePaths.IsEngineValueNameOrPath("TIME"));

        Assert.True(HlsxEngineValuePaths.IsEngineValueNameOrPath("Metrics.Cpu.Usage"));
        Assert.False(HlsxEngineValuePaths.IsEngineValueNameOrPath("metrics.cpu.usage"));
        Assert.False(HlsxEngineValuePaths.IsEngineValueNameOrPath("METRICS.CPU.USAGE"));
        Assert.False(HlsxEngineValuePaths.IsEngineValueNameOrPath("MeTrIcS.Cpu.Usage"));

        Assert.Equal("float x = _time;", HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames("float x = Time;"));
        Assert.Equal("float x = time;", HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames("float x = time;"));
        Assert.Equal("float x = TIME;", HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames("float x = TIME;"));

        Assert.Equal("float x = _cpu;", HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames("float x = Metrics.Cpu.Usage;"));
        Assert.Equal("float x = metrics.cpu.usage;", HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames("float x = metrics.cpu.usage;"));
        Assert.Equal("float x = METRICS.CPU.USAGE;", HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames("float x = METRICS.CPU.USAGE;"));
        Assert.Equal("float x = MeTrIcS.Cpu.Usage;", HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames("float x = MeTrIcS.Cpu.Usage;"));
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