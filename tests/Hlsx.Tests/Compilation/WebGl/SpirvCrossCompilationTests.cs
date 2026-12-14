using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.Compilation.WebGl;
using Hlsx.Language.Compilation.Spirv;
using Hlsx.Language.ShaderLanguage;
using Hlsx.SpirvCross;
using ShaderUI.Core.Compilation.Slang;
using Xunit;

namespace Hlsx.Language.Tests.Compilation.WebGl;

public sealed class SpirvCrossCompilationTests
{
    // Match the existing website resource namespace separation for this proof.
    const int TextureBindingShift = 128;
    const int SamplerBindingShift = TextureBindingShift * 2;

    [NativeWebGlFact]
    public void NativeFragmentTranslationPreservesUniformBlockBinding()
    {
        const string source = """
            cbuffer ShaderParams : register(b0) { float4 tint; };
            float4 main(float4 position : SV_POSITION) : SV_TARGET { return tint; }
            """;

        SlangNativeWebGlEmissionResult emitted = SlangNativeRuntime.GetRequiredRuntime()
            .EmitWebGlSpirv(source, "main", null, TextureBindingShift, SamplerBindingShift);
        Assert.True(emitted.Succeeded, emitted.Diagnostics);
        Assert.NotNull(emitted.FragmentSpirv);

        SpirvToWebGlTranslation translated = new SpirvCrossSampledImageTranslator()
            .TranslateFragment(emitted.FragmentSpirv!);
        Assert.Empty(translated.FragmentSampledImages);
        Assert.Empty(translated.VertexSampledImages);

        Assert.Contains("#version 300 es", translated.FragmentSource, StringComparison.Ordinal);
        Assert.Null(translated.VertexSource);
        TranslatedUniformBlock block = Assert.Single(translated.UniformBlocks);
        Assert.Equal("ShaderParams", block.SourceName);
        Assert.Contains("tint", block.Members);
        var reflected = Assert.Single(HlsxSpirvReflection.ReadResources(emitted.FragmentSpirv!).Where(resource => resource.Name == "ShaderParams"));
        Assert.Equal((int)reflected.Binding, block.BindingPoint);
        Assert.Contains($"uniform {block.Name}", translated.FragmentSource, StringComparison.Ordinal);
        Assert.DoesNotContain("binding =", translated.FragmentSource, StringComparison.Ordinal);
    }

    [NativeWebGlFact]
    public void CapturedFragmentPreservesSpirvBindingWithoutEsslBindingQualifier()
    {
        // Captured Slang module: OpDecorate %9 Binding 3; %9 is the
        // ShaderParams uniform variable. The authored register was b0.
        byte[] spirv = Convert.FromBase64String(
            "AwIjBwADAQAAACgAEwAAAAAAAAARAAIAAQAAAA4AAwAAAAAAAQAAAA8ABgAEAAAAAgAAAG1haW4AAAAAEAAAABAAAwACAAAABwAAAAMAAwALAAAAAQAAAAUADQAFAAAAU0xBTkdfUGFyYW1ldGVyR3JvdXBfU2hhZGVyUGFyYW1zX3N0ZDE0MAAAAAAGAAUABQAAAAAAAAB0aW50AAAAAAUABgAJAAAAU2hhZGVyUGFyYW1zAAAAAAUACAAQAAAAZW50cnlQb2ludFBhcmFtX21haW4AAAAABQAEAAIAAABtYWluAAAAAEcAAwAFAAAAAgAAAEgABQAFAAAAAAAAACMAAAAAAAAARwAEAAkAAAAhAAAAAwAAAEcABAAJAAAAIgAAAAAAAABHAAQAEAAAAB4AAAAAAAAAEwACAAEAAAAhAAMAAwAAAAEAAAAWAAMABgAAACAAAAAXAAQABwAAAAYAAAAEAAAAHgADAAUAAAAHAAAAIAAEAAgAAAACAAAABQAAABUABAAKAAAAIAAAAAEAAAArAAQACgAAAAsAAAAAAAAAIAAEAAwAAAACAAAABwAAACAABAAPAAAAAwAAAAcAAAA7AAQACAAAAAkAAAACAAAAOwAEAA8AAAAQAAAAAwAAADYABQABAAAAAgAAAAAAAAADAAAA+AACAAQAAABBAAUADAAAAA0AAAAJAAAACwAAAD0ABAAHAAAADgAAAA0AAAA+AAMAEAAAAA4AAAD9AAEAOAABAA==");
        SpirvToWebGlTranslation translated = new SpirvCrossSampledImageTranslator().TranslateFragment(spirv);
        Assert.Empty(translated.FragmentSampledImages);
        Assert.Empty(translated.VertexSampledImages);

        TranslatedUniformBlock block = Assert.Single(translated.UniformBlocks);
        Assert.Equal(3, block.BindingPoint);
        Assert.Equal("ShaderParams", block.SourceName);
        Assert.Equal("SLANG_ParameterGroup_ShaderParams_std140", block.Name);
        Assert.Equal("tint", Assert.Single(block.Members));
        Assert.DoesNotContain("binding =", translated.FragmentSource, StringComparison.Ordinal);
    }

    [NativeWebGlFact]
    public void GeneratedGeometryTranslatesThroughTheSharedLinkedStagePipeline()
    {
        const string source = """
            VertexData Build(VertexData vertex) // [Vertex(Topology=Quad)]
            {
                vertex.Color = float4(vertex.UV, 0.5, 1.0);
                return vertex;
            }
            float4 main(PixelData pixel) : SV_TARGET { return pixel.Color; }
            """;
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        Assert.NotNull(document.VertexStage);
        HlsxBackendSource prepared = HlsxWebGlSourcePreparation.PrepareBackend(source, document);
        string injected = HlsxWebGlRuntimeCBufferInjector.InjectMissingRuntimeCBuffers(prepared.Source, prepared.Usage);
        string lowered = HlsxWebGlSourcePreparation.LowerForCompilation(injected, document.VertexStage);

        SlangNativeWebGlEmissionResult emitted = SlangNativeRuntime.GetRequiredRuntime()
            .EmitWebGlSpirv(lowered, "main", HlsxConventions.Vertex.GeneratedEntryPoint,
                TextureBindingShift, SamplerBindingShift);
        Assert.True(emitted.Succeeded, emitted.Diagnostics);
        Assert.NotNull(emitted.VertexSpirv);
        Assert.NotNull(emitted.FragmentSpirv);

        SpirvToWebGlTranslation translated = new SpirvCrossSampledImageTranslator()
            .TranslateVertexFragment(emitted.VertexSpirv!, emitted.FragmentSpirv!);
        Assert.Empty(translated.FragmentSampledImages);
        Assert.Empty(translated.VertexSampledImages);

        Assert.NotNull(translated.VertexSource);
        Assert.Contains("#version 300 es", translated.VertexSource!, StringComparison.Ordinal);
        Assert.Contains("#version 300 es", translated.FragmentSource, StringComparison.Ordinal);
        Assert.Contains("gl_Position", translated.VertexSource!, StringComparison.Ordinal);
        Assert.DoesNotContain("gl_BaseInstanceARB", translated.VertexSource!, StringComparison.Ordinal);
        Assert.DoesNotContain("SPIRV_Cross_BaseInstance", translated.VertexSource!, StringComparison.Ordinal);
    }
}
