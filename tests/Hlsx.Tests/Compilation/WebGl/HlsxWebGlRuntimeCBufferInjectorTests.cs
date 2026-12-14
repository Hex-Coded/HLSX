using Hlsx.Language.AutoParams;
using Hlsx.Language.Compilation.WebGl;
using Xunit;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;

namespace Hlsx.Language.Tests.Compilation.WebGl;

public sealed class HlsxWebGlRuntimeCBufferInjectorTests
{
    [Fact]
    public void ReferencedRuntimeFields_AreInjectedWithoutDesktopPackOffsets()
    {
        const string source = "float4 main(float4 pos : SV_POSITION) : SV_TARGET { return float4(Time, Size.x, Mouse.UV.x, 1.0); }";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);

        string result = HlsxWebGlRuntimeCBufferInjector.InjectMissingRuntimeCBuffers(source, usage);

        Assert.Contains($"cbuffer {C.CBuffer.GlobalName} : register(b{C.CBuffer.GlobalRegister})", result, StringComparison.Ordinal);
        Assert.Contains("float _time;", result, StringComparison.Ordinal);
        Assert.Contains($"cbuffer {C.CBuffer.DrawName} : register(b{C.CBuffer.DrawRegister})", result, StringComparison.Ordinal);
        Assert.Contains("float2 _Size;", result, StringComparison.Ordinal);
        Assert.Contains("float2 _mouseUV;", result, StringComparison.Ordinal);
        Assert.DoesNotContain("packoffset(", result, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UnreferencedRuntimeFields_AreNotInjected()
    {
        const string source = "float4 main(float4 pos : SV_POSITION) : SV_TARGET { return Time.xxxx; }";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);

        string result = HlsxWebGlRuntimeCBufferInjector.InjectMissingRuntimeCBuffers(source, usage);

        Assert.Contains($"cbuffer {C.CBuffer.GlobalName} : register(b{C.CBuffer.GlobalRegister})", result, StringComparison.Ordinal);
        Assert.Contains("float _time;", result, StringComparison.Ordinal);
        Assert.DoesNotContain("_dt", result, StringComparison.Ordinal);
        Assert.DoesNotContain($"register(b{C.CBuffer.DrawRegister})", result, StringComparison.Ordinal);
    }
}
