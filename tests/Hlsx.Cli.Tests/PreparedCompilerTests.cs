using System.Diagnostics;
using Hlsx.Compiler;
using Hlsx.Language.Compilation.Spirv;
using Hlsx.Slang;
using Hlsx.SpirvCross;
using ShaderUI.Core.Compilation.Slang;
using Xunit;
using Xunit.Abstractions;

namespace Hlsx.Cli.Tests;

public sealed class PreparedCompilerTests
{
    const string Source = "cbuffer ShaderParams : register(b0) { float4 tint; }; float4 main(float4 pos : SV_POSITION) : SV_TARGET { return tint; }";
    readonly ITestOutputHelper output;
    public PreparedCompilerTests(ITestOutputHelper output) => this.output = output;

    [NativeSlangFact]
    public void PreparedSpirvRetainsNativeResourceCoordinatesAndEntryPoint()
    {
        var direct = SlangNativeRuntime.GetRequiredRuntime().EmitPixelSpirv(Source, "main", SlangNativeSourceLanguage.Slang);
        Assert.True(direct.Succeeded, direct.Diagnostics);
        var result = HlsxCompiler.CompilePrepared(Source, ShaderTarget.Spirv, "main", ShaderStage.Pixel, true);
        Assert.True(result.Succeeded, result.NativeDiagnostics);
        var expected = HlsxSpirvReflection.ReadModule(direct.Code!);
        var actual = HlsxSpirvReflection.ReadModule(result.Code!);
        Assert.Equal(expected.EntryPoints.Select(entry => entry.Name), actual.EntryPoints.Select(entry => entry.Name));
        Assert.NotEmpty(actual.Resources);
        Assert.Equal(expected.Resources.Select(resource => (resource.Name, resource.DescriptorSet, resource.Binding, resource.Kind)), actual.Resources.Select(resource => (resource.Name, resource.DescriptorSet, resource.Binding, resource.Kind)));
        Assert.NotNull(result.Reflection);
        Assert.Null(HlsxCompiler.CompilePrepared(Source, ShaderTarget.Spirv, "main", ShaderStage.Pixel).Reflection);
    }

    [NativeSlangFact]
    public void RepeatedNativeCompilationPreservesSessionOwnership()
    {
        var runtime = SlangNativeRuntime.GetRequiredRuntime();
        const int samples = 5;
        double[] spirvTimes = new double[samples], wgslTimes = new double[samples];
        for(int i = 0; i < samples; i++)
        {
            var watch = Stopwatch.StartNew();
            var spirv = runtime.EmitPixelSpirv(Source, "main", SlangNativeSourceLanguage.Slang);
            spirvTimes[i] = watch.Elapsed.TotalMilliseconds;
            Assert.True(spirv.Succeeded, spirv.Diagnostics);
            Assert.NotEmpty(spirv.Code!);
            var missing = runtime.EmitPixelSpirv(Source, "MissingEntryPoint", SlangNativeSourceLanguage.Slang);
            Assert.False(missing.Succeeded);
            Assert.False(string.IsNullOrWhiteSpace(missing.Diagnostics));
            watch.Restart();
            var wgsl = runtime.EmitPixelWgsl(Source, "main", SlangNativeSourceLanguage.Slang);
            wgslTimes[i] = watch.Elapsed.TotalMilliseconds;
            Assert.True(wgsl.Succeeded, wgsl.Diagnostics);
            Assert.False(string.IsNullOrWhiteSpace(wgsl.GeneratedSource));
        }
        Array.Sort(spirvTimes);
        Array.Sort(wgslTimes);
        output.WriteLine($"Repeated native compilation: SPIR-V median={spirvTimes[samples / 2]:F3} ms, WGSL median={wgslTimes[samples / 2]:F3} ms");
    }

    [Fact]
    public void FailedPreparedCompilationDoesNotPublishReflection()
    {
        var result = HlsxCompiler.CompilePrepared(" ", ShaderTarget.Spirv, "main", ShaderStage.Pixel, true);
        Assert.False(result.Succeeded);
        Assert.Null(result.Reflection);
        Assert.Throws<ArgumentException>(() => HlsxCompiler.CompilePrepared(Source, ShaderTarget.GlslEs, "main", ShaderStage.Pixel));
    }

    [NativeDxbcFact]
    public void ResourceOnlyDxbcReflectionMatchesFullArtifactReflection()
    {
        byte[] code = SlangDxbcCompiler.CompileHlsl(Source, "main", "ps_5_0", 0).ToArray();
        var full = DirectXReflectionReader.ReadDxbc(code);
        var resourceOnly = DirectXReflectionReader.ReadDxbcResources(code);
        Assert.NotEmpty(resourceOnly.Buffers);
        Assert.Equal(full.InstructionCount, resourceOnly.InstructionCount);
        Assert.Equal(full.Resources.ToArray(), resourceOnly.Resources.ToArray());
        Assert.Equal(full.Buffers.Select(buffer => (buffer.Name, buffer.Size, buffer.Flags)), resourceOnly.Buffers.Select(buffer => (buffer.Name, buffer.Size, buffer.Flags)));
        Assert.Equal(full.Buffers.SelectMany(buffer => buffer.Variables).Select(variable => (variable.Name, variable.Offset, variable.Size, variable.Flags)), resourceOnly.Buffers.SelectMany(buffer => buffer.Variables).Select(variable => (variable.Name, variable.Offset, variable.Size, variable.Flags)));
        double[] resources = new double[5], complete = new double[5];
        const int repetitions = 100;
        for(int i = 0; i < resources.Length; i++)
        {
            if(i % 2 == 0) { resources[i] = Measure(() => DirectXReflectionReader.ReadDxbcResources(code)); complete[i] = Measure(() => DirectXReflectionReader.ReadDxbc(code)); }
            else { complete[i] = Measure(() => DirectXReflectionReader.ReadDxbc(code)); resources[i] = Measure(() => DirectXReflectionReader.ReadDxbcResources(code)); }
        }
        Array.Sort(resources); Array.Sort(complete);
        output.WriteLine($"DXBC reflection: resource-only={resources[2]:F3} us, full={complete[2]:F3} us per operation");
        static double Measure(Action read)
        {
            var watch = Stopwatch.StartNew();
            for(int i = 0; i < repetitions; i++) read();
            return watch.Elapsed.TotalMilliseconds * 1000 / repetitions;
        }
    }

    [NativeDxbcFact]
    public void ComputeDxbcReflectionPreservesEmbeddedParameterDefaultsOnlyWhenRequested()
    {
        const string source = """
cbuffer Params : register(b0)
{
    float Scale = 2.5;
    uint Count = 7;
    float2 Bias = float2(3.0, -4.0);
};
RWStructuredBuffer<float4> Destination : register(u0);
[numthreads(1, 1, 1)]
void CSMain(uint3 id : SV_DispatchThreadID)
{
    Destination[id.x] = float4(Scale, float(Count), Bias);
}
""";
        byte[] code = SlangDxbcCompiler.CompileHlsl(source, "CSMain", "cs_5_0", 0).ToArray();
        var plain = DirectXReflectionReader.ReadDxbcResources(code);
        Assert.All(plain.Buffers.SelectMany(buffer => buffer.Variables), variable => Assert.True(variable.DefaultValue.IsEmpty));
        var captured = DirectXReflectionReader.ReadDxbcResources(code, captureDefaultValues: true);
        var binding = Assert.Single(captured.Resources.Where(resource => resource.Kind == DirectXResourceKind.ConstantBuffer && resource.Register == 0));
        var buffer = Assert.Single(captured.Buffers.Where(candidate => candidate.Name == binding.Name));
        Assert.Equal(16u, buffer.Size);
        var scale = Assert.Single(buffer.Variables.Where(variable => variable.Name == "Scale"));
        var count = Assert.Single(buffer.Variables.Where(variable => variable.Name == "Count"));
        var bias = Assert.Single(buffer.Variables.Where(variable => variable.Name == "Bias"));
        Assert.Equal(0u, scale.Offset);
        Assert.Equal(4u, count.Offset);
        Assert.Equal(8u, bias.Offset);
        Assert.Equal(4, scale.DefaultValue.Length);
        Assert.Equal(4, count.DefaultValue.Length);
        Assert.Equal(8, bias.DefaultValue.Length);
        Assert.Equal(2.5f, BitConverter.ToSingle(scale.DefaultValue.Span));
        Assert.Equal(7u, BitConverter.ToUInt32(count.DefaultValue.Span));
        Assert.Equal(3.0f, BitConverter.ToSingle(bias.DefaultValue.Span));
        Assert.Equal(-4.0f, BitConverter.ToSingle(bias.DefaultValue.Span[4..]));

        double[] ordinary = new double[5], defaults = new double[5];
        const int repetitions = 100;
        for(int i = 0; i < ordinary.Length; i++)
        {
            if(i % 2 == 0) { ordinary[i] = Measure(false); defaults[i] = Measure(true); }
            else { defaults[i] = Measure(true); ordinary[i] = Measure(false); }
        }
        Array.Sort(ordinary); Array.Sort(defaults);
        output.WriteLine($"Compute DXBC reflection: resource-only={ordinary[2]:F3} us, with defaults={defaults[2]:F3} us per operation");
        double Measure(bool captureDefaultValues)
        {
            var watch = Stopwatch.StartNew();
            for(int i = 0; i < repetitions; i++) DirectXReflectionReader.ReadDxbcResources(code, captureDefaultValues);
            return watch.Elapsed.TotalMilliseconds * 1000 / repetitions;
        }
    }

    [NativeSlangFact]
    public void PreparedWebGlAcceptsOmittedAndNullVertexEntryPoint()
    {
        var omitted = HlsxPreparedWebGlCompiler.CompileSpirv(Source, "main");
        var explicitNull = HlsxPreparedWebGlCompiler.CompileSpirv(Source, "main", null);
        Assert.True(omitted.Succeeded, omitted.Diagnostics);
        Assert.True(explicitNull.Succeeded, explicitNull.Diagnostics);
        Assert.NotEmpty(omitted.FragmentSpirv!);
        Assert.NotEmpty(explicitNull.FragmentSpirv!);
        Assert.Null(omitted.VertexSpirv);
        Assert.Null(explicitNull.VertexSpirv);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void PreparedWebGlRejectsNonNullBlankVertexEntryPoint(string vertexEntryPoint)
    {
        var exception = Assert.Throws<ArgumentException>(() => HlsxPreparedWebGlCompiler.CompileSpirv(Source, "main", vertexEntryPoint));
        Assert.Equal("vertexEntryPoint", exception.ParamName);
    }

    [Fact]
    public void PreparedTranslationPreservesStageOrderAndRequiresEs300()
    {
        byte[] fragment = [1], vertex = [2];
        var translator = new RecordingTranslator(vertex, fragment);
        Assert.Same(translator.Translation, HlsxPreparedWebGlCompiler.TranslateSpirv(fragment, vertex, translator));
        translator.Translation = translator.Translation with { VertexSource = "#version 450" };
        Assert.Throws<InvalidOperationException>(() => HlsxPreparedWebGlCompiler.TranslateSpirv(fragment, vertex, translator));
    }

    sealed class RecordingTranslator(byte[] vertex, byte[] fragment) : ISpirvToWebGlTranslator
    {
        public SpirvToWebGlTranslation Translation { get; set; } = new("#version 300 es", Array.Empty<TranslatedUniformBlock>()) { VertexSource = "#version 300 es" };
        public SpirvToWebGlTranslation TranslateFragment(byte[] fragmentSpirv) => throw new InvalidOperationException();
        public SpirvToWebGlTranslation TranslateVertexFragment(byte[] vertexSpirv, byte[] fragmentSpirv)
        {
            Assert.Same(vertex, vertexSpirv);
            Assert.Same(fragment, fragmentSpirv);
            return Translation;
        }
    }
}
