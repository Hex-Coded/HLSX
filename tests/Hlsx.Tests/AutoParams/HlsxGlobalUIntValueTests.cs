using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.AutoParams;

public sealed class HlsxGlobalUIntValueTests
{
    [Fact]
    public void ValueSet_RoundTripsDynamicHogCount()
    {
        HlsxGlobalValueSet values = new();
        values.Set(HlsxGlobalKeys.CpuHogCount, 128u);
        Assert.True(values.TryGet(HlsxGlobalKeys.CpuHogCount, out uint actual));
        Assert.Equal(128u, actual);
        Assert.True(values.TryGetValue(GlobalParamId.CpuHogCount, out HlsxGlobalValue boxed));
        Assert.Equal(HlsxGlobalValueKind.UInt, boxed.Kind);
    }
    [Fact]
    public void ValueSet_RoundTripsDiscreteMetricFlagsAsUInt()
    {
        HlsxGlobalValueSet values = new();
        HlsxGlobalKey<uint>[] keys = [HlsxGlobalKeys.Charging, HlsxGlobalKeys.HasCpu, HlsxGlobalKeys.HasGpu, HlsxGlobalKeys.HasRam, HlsxGlobalKeys.HasVram, HlsxGlobalKeys.HasBattery, HlsxGlobalKeys.HasNet];

        for(int i = 0; i < keys.Length; i++)
        {
            values.Set(keys[i], 1u);
            Assert.True(values.TryGet(keys[i], out uint actual));
            Assert.Equal(1u, actual);
            Assert.True(values.TryGetValue(keys[i].Id, out HlsxGlobalValue boxed));
            Assert.Equal(HlsxGlobalValueKind.UInt, boxed.Kind);
        }
    }
}
