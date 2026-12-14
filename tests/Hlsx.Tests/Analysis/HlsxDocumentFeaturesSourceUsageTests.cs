using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.Materials;
using Xunit;

namespace Hlsx.Language.Tests.Analysis;

public sealed class HlsxDocumentFeaturesSourceUsageTests
{
    [Fact]
    public void FromDocument_DetectsRuntimeMetricsFromSource()
    {
        string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float x = Metrics.Cpu.Usage + Metrics.Ram.Self + Metrics.Net.Down;
    return float4(x.xxx, 1.0);
}
""";

        HlsxDocumentFeatures features = HlsxDocumentFeatures.FromDocument(source, [], []);

        Assert.True(features.RequiresRuntimeMetrics);
        Assert.True((features.RuntimeMetrics & HlsxRuntimeMetricMask.Cpu) != 0);
        Assert.True((features.RuntimeMetrics & HlsxRuntimeMetricMask.ProcessSelf) != 0);
        Assert.True((features.RuntimeMetrics & HlsxRuntimeMetricMask.Network) != 0);
    }

    [Fact]
    public void FromDocument_IgnoresRuntimeMetricsInsideCommentsAndDeclarations()
    {
        string source = """
// Metrics.Cpu.Usage

cbuffer Params : register(b0)
{
    float fake = Metrics.Ram.Usage;
};

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float real = Metrics.Gpu.Usage;
    return float4(real.xxx, 1.0);
}
""";

        HlsxDocumentFeatures features = HlsxDocumentFeatures.FromDocument(source, [], []);

        Assert.Equal(HlsxRuntimeMetricMask.Gpu, features.RuntimeMetrics);
    }

	[Fact]
	public void FromDocument_DetectsCoreSourceProvidedGlobals()
	{
		string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = pos.xy / Size;
    float pulse = sin(Time) + Time.Dt + Time.Fps + Time.Frame;
    float2 m = Mouse.Position + Mouse.Delta;
    return float4(uv, pulse + m.x, 1.0);
}
""";

		HlsxDocumentFeatures features = HlsxDocumentFeatures.FromDocument(source, [], []);

		Assert.True(features.UsesResolution);
		Assert.True(features.UsesTime);
		Assert.True(features.UsesDt);
		Assert.True(features.UsesFps);
		Assert.True(features.UsesFrame);
		Assert.True(features.UsesMouse);
		Assert.True(features.UsesMouseDelta);
		Assert.True(features.RequiresMouseRuntime);
	}

	[Fact]
    public void FromDocument_DoesNotTreatDeclarationsAsUsage()
    {
        string source = """
cbuffer Params : register(b0)
{
    float time;
    float2 mouseDelta;
};

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(1, 0, 1, 1);
}
""";

        HlsxDocumentFeatures features = HlsxDocumentFeatures.FromDocument(source, [], []);

        Assert.False(features.UsesTime);
        Assert.False(features.UsesMouseDelta);
        Assert.False(features.RequiresMouseRuntime);
    }

    [Fact]
    public void FromDocument_PreservesResourceFeatureDetection()
    {
        ShaderResourceDeclaration resource = new ShaderResourceDeclaration
        {
            Name = "audioTex",
            Kind = ShaderResourceKind.LiveAudio,
            DefaultAssetPath = "song.mp3",
            Hidden = true
        };

        HlsxDocumentFeatures features = HlsxDocumentFeatures.FromDocument("", [], [resource]);

        Assert.True(features.UsesLiveAudioTexture);
        Assert.True(features.UsesDefaultAssetPaths);
        Assert.True(features.HasHiddenResources);
        Assert.True(features.RequiresTextureRuntime);
        Assert.True(features.RequiresAudioRuntime);
    }

    [Fact]
    public void FromDocument_PreservesParameterVisibilityFeatureDetection()
    {
        ShaderParameter parameter = new ShaderParameter
        {
            Name = "amount",
            Type = "float",
            Hidden = true,
            HideIf = HideIfConstant.True
        };

        HlsxDocumentFeatures features = HlsxDocumentFeatures.FromDocument("", [parameter], []);

        Assert.True(features.HasHiddenParameters);
        Assert.True(features.HasConditionalParameters);
        Assert.True(features.HasDynamicVisibility);
    }

    [Fact]
    public void Analyze_FeaturesDetectRuntimeMetricsFromNestedSourcePath()
    {
        string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float x = Metrics.Cpu.Usage + Metrics.Ram.Self;
    return float4(x.xxx, 1.0);
}
""";

        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);

        Assert.True(document.Features.RequiresRuntimeMetrics);
        Assert.True((document.Features.RuntimeMetrics & HlsxRuntimeMetricMask.Cpu) != 0);
        Assert.True((document.Features.RuntimeMetrics & HlsxRuntimeMetricMask.ProcessSelf) != 0);
    }

    [Fact]
    public void Analyze_FeaturesIgnoreMetricsInCommentsAndDeclarations()
    {
        string source = """
// Metrics.Cpu.Usage

cbuffer Params : register(b0)
{
    float fake = Metrics.Ram.Usage;
};

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float real = Metrics.Gpu.Usage;
    return float4(real.xxx, 1.0);
}
""";

        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);

        Assert.Equal(HlsxRuntimeMetricMask.Gpu, document.Features.RuntimeMetrics);
    }
}