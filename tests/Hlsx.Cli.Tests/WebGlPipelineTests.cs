using Hlsx.Compiler;
using Hlsx.Language.Diagnostics;
using Xunit;

namespace Hlsx.Cli.Tests;

public sealed class WebGlPipelineTests
{
    const string Source = """
        cbuffer ShaderParams : register(b0) { float4 tint; };
        struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
        Varyings vertexMain(float4 pos : POSITION) { Varyings result; result.position = pos; result.uv = pos.xy * tint.xy; return result; }
        float4 pixelMain(Varyings input) : SV_TARGET { return float4(input.uv, tint.zw); }
        """;

    [NativeSlangFact]
    public void LinkedProgramEmitsBothStagesAndSharedBinding()
    {
        HlsxWebGlPipelineCompilationResult result = HlsxCompiler.CompileWebGlPipeline(Source, "vertexMain", "pixelMain");
        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message)) + Environment.NewLine + result.NativeDiagnostics);
        HlsxWebGlPipeline pipeline = Assert.IsType<HlsxWebGlPipeline>(result.Pipeline);
        Assert.Equal("vertexMain", pipeline.VertexEntryPoint);
        Assert.Equal("pixelMain", pipeline.FragmentEntryPoint);
        Assert.Contains("#version 300 es", pipeline.VertexSource);
        Assert.Contains("#version 300 es", pipeline.FragmentSource);
        Assert.Contains("gl_Position", pipeline.VertexSource);
        HlsxWebGlUniformBlock block = Assert.Single(pipeline.UniformBlocks.Where(block => block.SourceName == "ShaderParams"));
        Assert.Equal(0, block.SourceRegister);
        Assert.Contains("tint", block.Members);
        Assert.Contains("uniform " + block.Name, pipeline.VertexSource);
        Assert.Contains("uniform " + block.Name, pipeline.FragmentSource);
    }

    [Fact]
    public void VertexStageValidationRejectsDerivativeOverloadBeforeNativeCompilation()
    {
        string source = Source.Replace("pos.xy * tint.xy", "pos.xy * AA.Fill(pos.x)", StringComparison.Ordinal);
        HlsxWebGlPipelineCompilationResult result = HlsxCompiler.CompileWebGlPipeline(source, "vertexMain", "pixelMain");
        Assert.Equal(HlsxCompilationStatus.ShaderError, result.Status);
        Assert.Null(result.Pipeline);
        Assert.Null(result.NativeDiagnostics);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable);
    }

    [NativeSlangFact]
    public void MissingEntryReturnsNoPartialPipeline()
    {
        HlsxWebGlPipelineCompilationResult result = HlsxCompiler.CompileWebGlPipeline(Source, "missingVertex", "pixelMain");
        Assert.False(result.Succeeded);
        Assert.Null(result.Pipeline);
        Assert.False(string.IsNullOrWhiteSpace(result.NativeDiagnostics));
    }

    [Fact]
    public void UnannotatedTextureIsRejectedBeforeSingleStageNativeCompilation()
    {
        const string source = "Texture2D image : register(t0); float4 main() : SV_TARGET { return float4(1, 0, 0, 1); }";
        HlsxCompilationResult result = HlsxCompiler.Compile(source, ShaderTarget.GlslEs);
        Assert.Equal(HlsxCompilationStatus.ShaderError, result.Status);
        Assert.Null(result.Code);
        Assert.Null(result.WebGl);
        Assert.Null(result.NativeDiagnostics);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "UNSUPPORTED_WEBGL_BUNDLE");
    }

    [NativeSlangFact]
    public void CommentedTextureDeclarationDoesNotRejectLinkedPipeline()
    {
        HlsxWebGlPipelineCompilationResult result = HlsxCompiler.CompileWebGlPipeline("// Texture2D image : register(t0);\n" + Source, "vertexMain", "pixelMain");
        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message)) + Environment.NewLine + result.NativeDiagnostics);
        Assert.NotNull(result.Pipeline);
    }

    [Fact]
    public void InvalidArgumentsAndUnsupportedResourcesDoNotLoadCompiler()
    {
        Assert.Throws<ArgumentException>(() => HlsxCompiler.CompileWebGlPipeline(Source, "vertexMain", "vertexMain"));
        HlsxWebGlPipelineCompilationResult result = HlsxCompiler.CompileWebGlPipeline("Texture2D image : register(t0); " + Source, "vertexMain", "pixelMain");
        Assert.False(result.Succeeded);
        Assert.Null(result.Pipeline);
        Assert.Null(result.NativeDiagnostics);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "UNSUPPORTED_WEBGL_BUNDLE");
    }
}
