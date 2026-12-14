using System.Text.Json;
using Hlsx.Compiler;
using Hlsx.Language.Materials;
using Hlsx.Language.Mesh;
using Xunit;

namespace Hlsx.Cli.Tests;

public sealed class WebGlSampledImageTests
{
    const string Resources = """
        Texture2D<float4> photo : register(t2); // [Media("Photo")]
        SamplerState photoNearest : register(s4); // [Sampler(Filter=Point, Address=Clamp)]
        SamplerState photoSmooth : register(s5); // [Sampler(Filter=Linear, Address=Wrap)]
        """;

    [NativeSlangFact]
    public void FragmentBundlePreservesTwoSamplerIdentitiesForOneTexture()
    {
        string source = Resources + "\nfloat4 main(float4 pos : SV_POSITION) : SV_TARGET { return photo.Sample(photoNearest, pos.xy * 0.01) + photo.Sample(photoSmooth, pos.xy * 0.02); }";
        HlsxCompilationResult result = HlsxCompiler.Compile(source, ShaderTarget.GlslEs);
        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message)) + Environment.NewLine + result.NativeDiagnostics);
        HlsxWebGlFragment fragment = Assert.IsType<HlsxWebGlFragment>(result.WebGl);
        Assert.Equal(2, fragment.SampledImages.Count);
        HlsxWebGlSampledImage nearest = Assert.Single(fragment.SampledImages.Where(image => image.SamplerName == "photoNearest"));
        HlsxWebGlSampledImage smooth = Assert.Single(fragment.SampledImages.Where(image => image.SamplerName == "photoSmooth"));
        Assert.Equal<int?>(4, nearest.SamplerRegister);
        Assert.Equal<int?>(5, smooth.SamplerRegister);
        Assert.Equal(HlsxSamplerFilter.Point, nearest.SamplerSettings!.Filter);
        Assert.Equal(HlsxSamplerFilter.Linear, smooth.SamplerSettings!.Filter);
        Assert.All(fragment.SampledImages, image =>
        {
            Assert.Equal("photo", image.TextureName);
            Assert.Equal(2, image.TextureRegister);
            Assert.Contains(image.Name, fragment.FragmentSource);
            Assert.Equal(ShaderStage.Pixel, Assert.Single(image.StageBindings).Stage);
        });
        Assert.Equal(nearest.StageBindings[0].TextureBinding, smooth.StageBindings[0].TextureBinding);
        Assert.NotEqual(nearest.StageBindings[0].SamplerBinding, smooth.StageBindings[0].SamplerBinding);
        using JsonDocument bundle = JsonDocument.Parse(result.Code!);
        Assert.Equal(2, bundle.RootElement.GetProperty("sampledImages").GetArrayLength());
    }

    [NativeSlangFact]
    public void TextureLoadDoesNotInventAuthoredSampler()
    {
        const string source = "Texture2D<float4> photo : register(t2); // [Media(\"Photo\")]\nfloat4 main() : SV_TARGET { return photo.Load(int3(0, 0, 0)); }";
        HlsxCompilationResult result = HlsxCompiler.Compile(source, ShaderTarget.GlslEs);
        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message)) + Environment.NewLine + result.NativeDiagnostics);
        HlsxWebGlSampledImage image = Assert.Single(result.WebGl!.SampledImages);
        Assert.Equal("photo", image.TextureName);
        Assert.Null(image.SamplerName);
        Assert.Null(image.SamplerRegister);
        Assert.Null(image.SamplerSettings);
        Assert.Null(Assert.Single(image.StageBindings).SamplerBinding);
    }

    [NativeSlangFact]
    public void LinkedMeshRetainsTransformLayoutAndTextureBindings()
    {
        const string matrices = "cbuffer HostMatrices : register(b12) { float4x4 HostObjectToWorld; float4x4 HostWorldToClip; float3x3 HostNormalMatrix; };";
        const string source = "float4 main(MeshPixelData pixel) : SV_TARGET { return photo.Sample(photoNearest, pixel.UV0); }";
        HlsxGraphicsPipelineCompilationResult result = HlsxCompiler.CompileMeshPipeline(matrices + "\n" + Resources + "\n" + source, ShaderTarget.GlslEs, new HlsxMeshTransformBindings("HostObjectToWorld", "HostWorldToClip", "HostNormalMatrix"));
        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message)) + Environment.NewLine + result.NativeDiagnostics);
        HlsxGraphicsPipeline pipeline = result.Pipeline!;
        HlsxWebGlSampledImage image = Assert.Single(pipeline.WebGl!.SampledImages);
        Assert.Equal("photoNearest", image.SamplerName);
        Assert.Equal(ShaderStage.Pixel, Assert.Single(image.StageBindings).Stage);
        Assert.Contains(pipeline.Mesh!.WebGlVertexBindings!, input => input.Binding.Input.Name == "UV0");
        Assert.Contains(pipeline.Mesh.WebGlUniformLayouts!, layout => layout.Block.SourceName == "HostMatrices");
    }

    [Fact]
    public void AnnotatedTextureDoesNotAdmitAnUnregisteredTexture()
    {
        string source = Resources + "\nTexture2D other; float4 main() : SV_TARGET { return other.Load(int3(0, 0, 0)); }";
        HlsxCompilationResult result = HlsxCompiler.Compile(source, ShaderTarget.GlslEs);
        Assert.Equal(HlsxCompilationStatus.ShaderError, result.Status);
        Assert.Null(result.Code);
        Assert.Null(result.NativeDiagnostics);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "UNSUPPORTED_WEBGL_BUNDLE");
    }
}
