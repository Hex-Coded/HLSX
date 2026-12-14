using Hlsx.Language.AutoParams;
using Hlsx.Language.Compilation;
using Hlsx.Language.ShaderLanguage;
using Xunit;

namespace Hlsx.Language.Tests.Compilation;

public sealed class HlsxRuntimeCBufferInjectorTests
{
    [Fact]
    public void Inject_NoEngineReferences_InjectsNoRuntimeCBuffers()
    {
        const string source = "float4 main(float4 p : SV_POSITION) : SV_TARGET { return 1.0; }";

        string result = FinalizeInjectionOnly(source);

        Assert.DoesNotContain("register(b1)", result, StringComparison.Ordinal);
        Assert.DoesNotContain("register(b3)", result, StringComparison.Ordinal);
        Assert.DoesNotContain("packoffset(", result, StringComparison.Ordinal);
    }

    [Fact]
    public void Inject_PositionAndWidgetSelected_EmitsOnlyReferencedDrawFields()
    {
        const string source = "float4 main(float4 p : SV_POSITION) : SV_TARGET { return Position.x + Widget.IsSelected; }";

        string result = FinalizeInjectionOnly(source);

        Assert.DoesNotContain("register(b1)", result, StringComparison.Ordinal);
        Assert.Contains("cbuffer ShaderUIDrawGlobals : register(b3)", result, StringComparison.Ordinal);
        Assert.Contains("float2 _Position : packoffset(c0.z);", result, StringComparison.Ordinal);
        Assert.Contains("float _widgetIsSelected : packoffset(c4.z);", result, StringComparison.Ordinal);
        Assert.Equal(2, CountOccurrences(result, "packoffset("));
    }

    [Fact]
    public void Inject_TimeHostSizeAndCpu_EmitsOnlyReferencedGlobalFields()
    {
        const string source = "float4 main(float4 p : SV_POSITION) : SV_TARGET { return Time + Host.Size.x + Metrics.Cpu.Usage; }";

        string result = FinalizeInjectionOnly(source);
        CBufferLayout layout = ShaderGlobalParamRegistry.Layout;

        string timeOffset = layout.PackOffsetOf(ShaderGlobalParamRegistry.StorageName(GlobalParamId.Time));
        string hostSizeOffset = layout.PackOffsetOf(ShaderGlobalParamRegistry.StorageName(GlobalParamId.HostSize));
        string cpuOffset = layout.PackOffsetOf(ShaderGlobalParamRegistry.StorageName(GlobalParamId.Cpu));

        Assert.Contains("cbuffer _Globals : register(b1)", result, StringComparison.Ordinal);
        Assert.DoesNotContain("register(b3)", result, StringComparison.Ordinal);
        Assert.Contains($"float _time : packoffset({timeOffset});", result, StringComparison.Ordinal);
        Assert.Contains($"float2 _hostSize : packoffset({hostSizeOffset});", result, StringComparison.Ordinal);
        Assert.Contains($"float _cpu : packoffset({cpuOffset});", result, StringComparison.Ordinal);
        Assert.Equal(3, CountOccurrences(result, "packoffset("));
    }

    [Fact]
    public void Inject_CpuCoreFunction_EmitsOnlyRequiredScalarCountInB1()
    {
        const string source = "float4 main(float4 p : SV_POSITION) : SV_TARGET { return Metrics.Cpu.Cores.Usage(0u).xxxx; }";

        string result = FinalizeInjectionOnly(source);

        Assert.Contains($"StructuredBuffer<uint4> {HlsxRuntimeHogLayout.BufferName} : register(t{HlsxRuntimeHogLayout.BufferTextureSlot});", result, StringComparison.Ordinal);
        Assert.Contains("cbuffer _Globals : register(b1)", result, StringComparison.Ordinal);
        Assert.Contains("uint _cpuVirtualCoreCount", result, StringComparison.Ordinal);
        Assert.DoesNotContain("_cpuCoreUsage", result, StringComparison.Ordinal);
    }

    [Fact]
    public void Inject_RamSlotFunction_EmitsOnlyRequiredSlotCountInB1()
    {
        const string source = "float4 main(float4 p : SV_POSITION) : SV_TARGET { return Metrics.Ram.Slots.CapacityMegabytes(0u).xxxx; }";

        string result = FinalizeInjectionOnly(source);

        Assert.Contains($"StructuredBuffer<uint4> {HlsxRuntimeHogLayout.BufferName} : register(t{HlsxRuntimeHogLayout.BufferTextureSlot});", result, StringComparison.Ordinal);
        Assert.Contains("uint _ramSlotCount", result, StringComparison.Ordinal);
        Assert.DoesNotContain("_ramSlotCapacity", result, StringComparison.Ordinal);
    }

    [Fact]
    public void Inject_CardContext_RemainsOutsideHlsxRuntimeBuffers()
    {
        const string source = "float4 main(float4 p : SV_POSITION) : SV_TARGET { return Card.IsSelected + Card.Depth + float(Card.Process.Id); }";

        HlsxBackendSource backend = HlsxBackendSourceTransform.ForFlatStorageBackend(source);
        string result = HlsxRuntimeCBufferInjector.InjectMissingRuntimeCBuffers(backend.Source, backend.Usage);

        Assert.DoesNotContain("register(b1)", result, StringComparison.Ordinal);
        Assert.DoesNotContain("register(b3)", result, StringComparison.Ordinal);
        Assert.Contains("Card.IsSelected", result, StringComparison.Ordinal);
        Assert.Contains("Card.Depth", result, StringComparison.Ordinal);
        Assert.Contains("Card.Process.Id", result, StringComparison.Ordinal);
        Assert.Empty(backend.Usage.ReferencedDrawIds);
        Assert.Empty(backend.Usage.ReferencedGlobalIds);
    }

    [Fact]
    public void Inject_ExistingExplicitDrawBuffer_IsNotDuplicated()
    {
        const string source = """
cbuffer ExplicitDraw : register(b3)
{
    float2 _Position : packoffset(c0.z);
};

float4 main(float4 p : SV_POSITION) : SV_TARGET
{
    return Position.x;
}
""";

        string result = FinalizeInjectionOnly(source);

        Assert.Equal(1, CountOccurrences(result, "register(b3)"));
        Assert.DoesNotContain("cbuffer ShaderUIDrawGlobals", result, StringComparison.Ordinal);
    }

    [Fact]
    public void Inject_ExistingExplicitGlobalBufferInSpaceZero_IsNotDuplicated()
    {
        const string source = """
cbuffer ExplicitGlobals : register(b1, space0)
{
    float _time : packoffset(c0.x);
};

float4 main(float4 p : SV_POSITION) : SV_TARGET
{
    return Time;
}
""";

        string result = FinalizeInjectionOnly(source);

        Assert.Equal(1, CountOccurrences(result, "register(b1, space0)"));
        Assert.DoesNotContain("cbuffer _Globals", result, StringComparison.Ordinal);
    }

    [Fact]
    public void Inject_ExistingExplicitDrawBufferWithSpaceFirstSyntax_IsNotDuplicated()
    {
        const string source = """
cbuffer ExplicitDraw : register(space0, b3)
{
    float2 _Position : packoffset(c0.z);
};

float4 main(float4 p : SV_POSITION) : SV_TARGET
{
    return Position.x;
}
""";

        string result = FinalizeInjectionOnly(source);

        Assert.Equal(1, CountOccurrences(result, "register(space0, b3)"));
        Assert.DoesNotContain("cbuffer ShaderUIDrawGlobals", result, StringComparison.Ordinal);
    }

    [Fact]
    public void Inject_SameRegisterInNonDefaultSpace_DoesNotSuppressDefaultRuntimeBuffer()
    {
        const string source = """
cbuffer OtherSpace : register(b1, space2)
{
    float unrelated;
};

float4 main(float4 p : SV_POSITION) : SV_TARGET
{
    return Time;
}
""";

        string result = FinalizeInjectionOnly(source);

        Assert.Contains("cbuffer OtherSpace : register(b1, space2)", result, StringComparison.Ordinal);
        Assert.Contains("cbuffer _Globals : register(b1)", result, StringComparison.Ordinal);
    }

    [Fact]
    public void Inject_CBufferLookingTextInsideSlangRawString_DoesNotSuppressRuntimeBuffer()
    {
        const string source = """
String diagnostic = R"hlsx(
cbuffer FakeGlobals : register(b1)
{
    float _time;
};
)hlsx";

float4 main(float4 p : SV_POSITION) : SV_TARGET
{
    return Time;
}
""";

        string result = FinalizeInjectionOnly(source);

        Assert.Contains("cbuffer FakeGlobals : register(b1)", result, StringComparison.Ordinal);
        Assert.Contains("cbuffer _Globals : register(b1)", result, StringComparison.Ordinal);
    }

    [Fact]
    public void SparseDeclarations_PreserveCanonicalExistingPackOffsets()
    {
        CBufferLayout draws = ShaderDrawParamRegistry.Layout;
        CBufferLayout globals = ShaderGlobalParamRegistry.Layout;

        Assert.Equal("c0.z", draws.PackOffsetOf(ShaderDrawParamRegistry.StorageName(DrawParamId.SurfacePos)));
        Assert.Equal("c4.z", draws.PackOffsetOf(ShaderDrawParamRegistry.StorageName(DrawParamId.IsSelected)));
        Assert.Equal("c0.x", globals.PackOffsetOf(ShaderGlobalParamRegistry.StorageName(GlobalParamId.Time)));
        Assert.Equal("c1.z", globals.PackOffsetOf(ShaderGlobalParamRegistry.StorageName(GlobalParamId.HostSize)));

        int cpuOffset = globals.OffsetOf(ShaderGlobalParamRegistry.StorageName(GlobalParamId.Cpu));
        int restoredHardwareOffset = globals.OffsetOf(ShaderGlobalParamRegistry.StorageName(GlobalParamId.RamInstalledSlotMask));

        Assert.True(cpuOffset >= 0);
        Assert.True(cpuOffset < restoredHardwareOffset);
    }

    [Fact]
    public void RestoredHardwareFields_AreAppendedWithoutMovingExistingAbi()
    {
        int lastLegacyOffset = ShaderGlobalParamRegistry.Layout.OffsetOf(ShaderGlobalParamRegistry.StorageName(GlobalParamId.VramHogOtherUsage));
        int installedMaskOffset = ShaderGlobalParamRegistry.Layout.OffsetOf(ShaderGlobalParamRegistry.StorageName(GlobalParamId.RamInstalledSlotMask));
        int heatAvailableOffset = ShaderGlobalParamRegistry.Layout.OffsetOf(ShaderGlobalParamRegistry.StorageName(GlobalParamId.GpuHeatAvailable));
        int heatOffset = ShaderGlobalParamRegistry.Layout.OffsetOf(ShaderGlobalParamRegistry.StorageName(GlobalParamId.GpuHeat));

        Assert.True(installedMaskOffset > lastLegacyOffset);
        Assert.True(heatAvailableOffset > installedMaskOffset);
        Assert.True(heatOffset > heatAvailableOffset);
    }

    static string FinalizeInjectionOnly(string source)
    {
        HlsxBackendSource backend = HlsxBackendSourceTransform.ForFlatStorageBackend(source);
        return HlsxRuntimeCBufferInjector.InjectMissingRuntimeCBuffers(backend.Source, backend.Usage);
    }

    static int CountOccurrences(string source, string value)
    {
        int count = 0;
        int index = 0;

        while((index = source.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }
}
