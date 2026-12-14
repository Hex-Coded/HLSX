using System.Buffers.Binary;
using Hlsx.Slang;
using ShaderUI.Core.Compilation.Slang;
using Xunit;

namespace Hlsx.Cli.Tests;

public sealed class NativeCompilerOwnershipTests
{
    const string PixelSource = "float4 main(float4 position : SV_POSITION) : SV_TARGET { return float4(0.25, 0.5, 0.75, 1); }";
    const string VertexSource = "float4 main(float4 position : POSITION) : SV_POSITION { return position; }";
    const string ComputeSource = "RWStructuredBuffer<uint> values : register(u0); [numthreads(1, 1, 1)] void main(uint3 id : SV_DispatchThreadID) { values[id.x] = 42; }";
    const uint SpirvMagic = 0x07230203;
    const int DefaultD3dCompilerFlags = 0;

    [Fact]
    public void RejectsMismatchedDxbcStageProfilesBeforeLoadingNativeRuntime()
    {
        Assert.Throws<InvalidOperationException>(() => { SlangDxbcCompiler.CompilePixel(PixelSource, "main", "vs_5_0", DefaultD3dCompilerFlags); });
        Assert.Throws<InvalidOperationException>(() => { SlangDxbcCompiler.CompileVertex(VertexSource, "main", "cs_5_0", DefaultD3dCompilerFlags); });
        Assert.Throws<InvalidOperationException>(() => { SlangDxbcCompiler.CompileCompute(ComputeSource, "main", "ps_5_0", DefaultD3dCompilerFlags); });
    }

    [Fact]
    public void SpirvValidationRejectsMalformedHeaderAndByteLength()
    {
        byte[] validHeader = new byte[5 * sizeof(uint)];
        BinaryPrimitives.WriteUInt32LittleEndian(validHeader, SpirvMagic);
        SlangNativeRuntime.ValidateSpirv(validHeader);
        Assert.Throws<InvalidOperationException>(() => SlangNativeRuntime.ValidateSpirv(new byte[4]));
        Assert.Throws<InvalidOperationException>(() => SlangNativeRuntime.ValidateSpirv(new byte[21]));
        Assert.Throws<InvalidOperationException>(() => SlangNativeRuntime.ValidateSpirv(new byte[20]));
    }

    [NativeSlangFact]
    public void MissingLibraryDoesNotPoisonNativeRuntime()
    {
        string missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "missing-native-library");
        if(OperatingSystem.IsWindows())
            Assert.Throws<InvalidOperationException>(() => SlangNativeRuntime.GetOrCreate(missing));
        else
            Assert.Throws<DllNotFoundException>(() => SlangNativeRuntime.GetOrCreate(missing));
        AssertSpirv(SlangNativeRuntime.GetRequiredRuntime().EmitPixelSpirv(PixelSource, "main", SlangNativeSourceLanguage.Slang));
    }

    [NativeSlangFact]
    public void CanonicalRuntimeEmitsRealPixelAndVertexSpirv()
    {
        SlangNativeRuntime runtime = SlangNativeRuntime.GetRequiredRuntime();
        Assert.Same(runtime, SlangNativeRuntime.GetRequiredRuntime());
        AssertSpirv(runtime.EmitPixelSpirv(PixelSource, "main", SlangNativeSourceLanguage.Slang));
        AssertSpirv(runtime.EmitVertexSpirv(VertexSource, "main", SlangNativeSourceLanguage.Slang));
    }

    [NativeDxbcFact]
    public void CanonicalDxbcCompilerEmitsAllThreeStagesAndRawReferenceHlsl()
    {
        AssertDxbc(SlangDxbcCompiler.CompilePixel(PixelSource, "main", "ps_5_0", DefaultD3dCompilerFlags));
        AssertDxbc(SlangDxbcCompiler.CompileVertex(VertexSource, "main", "vs_5_0", DefaultD3dCompilerFlags));
        AssertDxbc(SlangDxbcCompiler.CompileCompute(ComputeSource, "main", "cs_5_0", DefaultD3dCompilerFlags));
        AssertDxbc(SlangDxbcCompiler.CompileHlsl(PixelSource, "main", "ps_5_0", DefaultD3dCompilerFlags));
        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() =>
        {
            SlangDxbcCompiler.CompilePixel("float4 main() : SV_TARGET { return missingValue; }", "main", "ps_5_0", DefaultD3dCompilerFlags);
        });
        Assert.Contains("Native Slang pixel compilation failed.", failure.Message, StringComparison.Ordinal);
        Assert.Contains("missingValue", failure.Message, StringComparison.Ordinal);
    }

    [NativeDxbcFact]
    public void RawDxbcCompilationRecoversFromNativeCompilerErrors()
    {
        byte[] expected = SlangDxbcCompiler.CompileHlsl(PixelSource, "main", "ps_5_0", DefaultD3dCompilerFlags).ToArray();
        AssertDxbc(expected);
        for(int i = 0; i < 4; i++)
        {
            var failure = Assert.Throws<InvalidOperationException>(() => SlangDxbcCompiler.CompileHlsl("float4 main() : SV_TARGET { return missingValue; }", "main", "ps_5_0", DefaultD3dCompilerFlags));
            Assert.Contains("D3DCompile failed", failure.Message, StringComparison.Ordinal);
            Assert.Contains("missingValue", failure.Message, StringComparison.Ordinal);
            Assert.Equal(expected, SlangDxbcCompiler.CompileHlsl(PixelSource, "main", "ps_5_0", DefaultD3dCompilerFlags).ToArray());
        }
        AssertDxbc(SlangDxbcCompiler.CompileHlsl(VertexSource, "main", "vs_5_0", DefaultD3dCompilerFlags));
        AssertDxbc(SlangDxbcCompiler.CompileHlsl(ComputeSource, "main", "cs_5_0", DefaultD3dCompilerFlags));
    }

    [Fact]
    public void RawDxbcCompilationRejectsNonWindowsBeforeLoadingNativeLibrary()
    {
        if(OperatingSystem.IsWindows())
            return;
        Assert.Throws<PlatformNotSupportedException>(() => SlangDxbcCompiler.CompileHlsl(PixelSource, "main", "ps_5_0", DefaultD3dCompilerFlags));
    }

    static void AssertSpirv(SlangNativeBinaryEmissionResult result)
    {
        Assert.True(result.Succeeded, result.Diagnostics);
        Assert.NotNull(result.Code);
        Assert.True(result.Code!.Length >= 5 * sizeof(uint));
        Assert.Equal(SpirvMagic, BinaryPrimitives.ReadUInt32LittleEndian(result.Code));
    }

    static void AssertDxbc(ReadOnlyMemory<byte> code)
    {
        Assert.True(code.Length > 4);
        Assert.True(code.Span[..4].SequenceEqual("DXBC"u8));
    }
}
