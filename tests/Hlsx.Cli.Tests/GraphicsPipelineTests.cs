using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;
using Hlsx.Compiler;
using Hlsx.Language.Diagnostics;
using Xunit;

namespace Hlsx.Cli.Tests;

public sealed class GraphicsPipelineTests
{
    const string Source = """
        cbuffer ShaderParams : register(b0) { float4 tint; };
        struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
        Varyings vertexMain(float4 pos : POSITION) { Varyings result; result.position = pos; result.uv = pos.xy * tint.xy; return result; }
        float4 pixelMain(Varyings input) : SV_TARGET { return float4(input.uv, tint.zw); }
        """;
    const int ChunkCountOffset = 28;
    const int ChunkTableOffset = 32;
    const int ChunkHeaderSize = 8;
    const uint VertexProgramType = 1;
    const uint PixelProgramType = 0;

    [NativeSlangFact]
    public void LinkedTextTargetsEmitBothGraphicsStages()
    {
        foreach((ShaderTarget target, string vertexPattern, string fragmentPattern) in new[]
        {
            (ShaderTarget.Hlsl, @"\bSV_POSITION\b", @"\bSV_TARGET\d*\b"),
            (ShaderTarget.Glsl, @"\bgl_Position\b", @"\bout\s+\w+\s+\w+"),
            (ShaderTarget.Metal, @"\bvertex\b", @"\bfragment\b"),
            (ShaderTarget.Wgsl, @"@vertex\b", @"@fragment\b")
        })
        {
            HlsxGraphicsPipeline pipeline = Compile(target);
            string vertex = Encoding.UTF8.GetString(pipeline.VertexCode);
            string fragment = Encoding.UTF8.GetString(pipeline.FragmentCode);
            Assert.Matches(new Regex(vertexPattern, RegexOptions.IgnoreCase), vertex);
            Assert.Matches(new Regex(fragmentPattern, RegexOptions.IgnoreCase), fragment);
            Assert.DoesNotContain('\0', vertex);
            Assert.DoesNotContain('\0', fragment);
            Assert.Null(pipeline.WebGl);
        }
    }

    [NativeDxbcFact]
    public void LinkedDxbcEmitsVertexAndPixelBytecode()
    {
        HlsxGraphicsPipeline pipeline = Compile(ShaderTarget.Dxbc);
        AssertProgramType(pipeline.VertexCode, VertexProgramType, false);
        AssertProgramType(pipeline.FragmentCode, PixelProgramType, false);
    }

    [NativeDxilFact]
    public void LinkedDxilEmitsVertexAndPixelBytecode()
    {
        HlsxGraphicsPipeline pipeline = Compile(ShaderTarget.Dxil);
        Hlsx.Slang.SlangDxilContainer.Validate(pipeline.VertexCode);
        Hlsx.Slang.SlangDxilContainer.Validate(pipeline.FragmentCode);
        AssertProgramType(pipeline.VertexCode, VertexProgramType, true);
        AssertProgramType(pipeline.FragmentCode, PixelProgramType, true);
    }

    [NativeSlangFact]
    public void UnifiedWebGlResultPreservesTypedBindingMetadata()
    {
        HlsxGraphicsPipeline pipeline = Compile(ShaderTarget.GlslEs);
        HlsxWebGlPipeline webGl = Assert.IsType<HlsxWebGlPipeline>(pipeline.WebGl);
        Assert.Equal(webGl.VertexSource, Encoding.UTF8.GetString(pipeline.VertexCode));
        Assert.Equal(webGl.FragmentSource, Encoding.UTF8.GetString(pipeline.FragmentCode));
        HlsxWebGlUniformBlock block = Assert.Single(webGl.UniformBlocks.Where(block => block.SourceName == "ShaderParams"));
        Assert.Equal(0, block.SourceRegister);
        Assert.Contains("tint", block.Members);
    }

    [Fact]
    public void AllTargetsRejectInvalidVertexStageBeforeNativeCompilation()
    {
        string source = Source.Replace("pos.xy * tint.xy", "pos.xy * AA.Fill(pos.x)", StringComparison.Ordinal);
        foreach(ShaderTarget target in Enum.GetValues<ShaderTarget>())
        {
            HlsxGraphicsPipelineCompilationResult result = HlsxCompiler.CompileGraphicsPipeline(source, target, "vertexMain", "pixelMain");
            Assert.Equal(target, result.Target);
            Assert.Equal(HlsxCompilationStatus.ShaderError, result.Status);
            Assert.Null(result.Pipeline);
            Assert.Null(result.NativeDiagnostics);
            Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable);
        }
    }

    [Fact]
    public void TypedAndUnifiedPipelinesPreserveStageDiagnostics()
    {
        string source = Source.Replace("pos.xy * tint.xy", "pos.xy * AA.Fill(pos.x)", StringComparison.Ordinal);
        HlsxGraphicsPipelineCompilationResult spirv = HlsxCompiler.CompileGraphicsPipeline(source, ShaderTarget.Spirv, "vertexMain", "pixelMain", true);
        HlsxSpirvPipelineCompilationResult typedSpirv = HlsxCompiler.CompileSpirvPipeline(source, "vertexMain", "pixelMain", true);
        HlsxGraphicsPipelineCompilationResult webGl = HlsxCompiler.CompileGraphicsPipeline(source, ShaderTarget.GlslEs, "vertexMain", "pixelMain", true);
        HlsxWebGlPipelineCompilationResult typedWebGl = HlsxCompiler.CompileWebGlPipeline(source, "vertexMain", "pixelMain", true);
        Assert.Equal(HlsxCompilationStatus.ShaderError, spirv.Status);
        Assert.Equal(spirv.Status, typedSpirv.Status);
        Assert.Equal(spirv.Diagnostics.ToArray(), typedSpirv.Diagnostics.ToArray());
        Assert.Equal(spirv.Diagnostics.ToArray(), webGl.Diagnostics.ToArray());
        Assert.Equal(webGl.Status, typedWebGl.Status);
        Assert.Equal(webGl.Diagnostics.ToArray(), typedWebGl.Diagnostics.ToArray());
        Assert.Contains(spirv.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable);
        Assert.Null(typedSpirv.Pipeline);
        Assert.Null(typedWebGl.Pipeline);
        Assert.Null(typedSpirv.Reflection);
        Assert.Null(typedWebGl.Reflection);
        Assert.Null(typedSpirv.NativeDiagnostics);
        Assert.Null(typedWebGl.NativeDiagnostics);
    }

    [Fact]
    public void GraphicsEntryValidationPrecedesSourceAnalysis()
    {
        Assert.Equal("fragmentEntryPoint", Assert.Throws<ArgumentException>(() => HlsxCompiler.CompileGraphicsPipeline("", ShaderTarget.Spirv, "same", "same")).ParamName);
        Assert.Equal("fragmentEntryPoint", Assert.Throws<ArgumentException>(() => HlsxCompiler.CompileWebGlPipeline("", "same", "same")).ParamName);
        Assert.Equal("fragmentEntryPoint", Assert.Throws<ArgumentException>(() => HlsxCompiler.CompileSpirvPipeline("", "same", "same")).ParamName);
        Assert.Equal("target", Assert.Throws<ArgumentOutOfRangeException>(() => HlsxCompiler.CompileGraphicsPipeline("", (ShaderTarget)int.MaxValue, "same", "same")).ParamName);
    }

    [NativeSlangFact]
    public void MissingEntryDoesNotPublishHalfAProgram()
    {
        foreach(ShaderTarget target in new[] { ShaderTarget.Hlsl, ShaderTarget.Spirv, ShaderTarget.Glsl, ShaderTarget.GlslEs, ShaderTarget.Metal, ShaderTarget.Wgsl })
        {
            HlsxGraphicsPipelineCompilationResult result = HlsxCompiler.CompileGraphicsPipeline(Source, target, "vertexMain", "missingFragment");
            Assert.Equal(HlsxCompilationStatus.ShaderError, result.Status);
            Assert.Null(result.Pipeline);
            Assert.False(string.IsNullOrWhiteSpace(result.NativeDiagnostics));
        }
    }

    static HlsxGraphicsPipeline Compile(ShaderTarget target)
    {
        HlsxGraphicsPipelineCompilationResult result = HlsxCompiler.CompileGraphicsPipeline(Source, target, "vertexMain", "pixelMain");
        Assert.True(result.Succeeded, $"{target}: {string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message))}\n{result.NativeDiagnostics}");
        Assert.Equal(target, result.Target);
        HlsxGraphicsPipeline pipeline = Assert.IsType<HlsxGraphicsPipeline>(result.Pipeline);
        Assert.Equal("vertexMain", pipeline.VertexEntryPoint);
        Assert.Equal("pixelMain", pipeline.FragmentEntryPoint);
        Assert.NotEmpty(pipeline.VertexCode);
        Assert.NotEmpty(pipeline.FragmentCode);
        return pipeline;
    }

    static uint ReadWord(byte[] code, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(code.AsSpan(offset, sizeof(uint)));

    static void AssertProgramType(byte[] code, uint expected, bool dxil)
    {
        Assert.Equal("DXBC", Encoding.ASCII.GetString(code, 0, 4));
        uint count = ReadWord(code, ChunkCountOffset);
        List<uint> programTypes = [];
        for(int index = 0; index < count; index++)
        {
            int offset = checked((int)ReadWord(code, ChunkTableOffset + index * sizeof(uint)));
            string tag = Encoding.ASCII.GetString(code, offset, 4);
            if(dxil ? tag == "DXIL" : tag is "SHDR" or "SHEX") programTypes.Add(ReadWord(code, offset + ChunkHeaderSize) >> 16);
        }
        Assert.Equal(expected, Assert.Single(programTypes));
    }
}
