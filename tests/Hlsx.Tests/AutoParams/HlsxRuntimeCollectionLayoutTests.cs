using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.AutoParams;

public sealed class HlsxRuntimeCollectionLayoutTests
{
    [Fact]
    public void Layout_UsesOneContiguousT126StructuredBuffer()
    {
        Assert.Equal(126, HlsxRuntimeHogLayout.BufferTextureSlot);
        Assert.Equal("Hlsx_RuntimeCollections", HlsxRuntimeHogLayout.BufferName);
        Assert.Equal(16, HlsxRuntimeHogLayout.EntryByteWidth);
        Assert.Equal(1024, HlsxRuntimeHogLayout.MaxCpuCores);
        Assert.Equal(32, HlsxRuntimeHogLayout.MaxRamSlots);
        Assert.Equal(128, HlsxRuntimeHogLayout.MaxHogsPerFamily);

        Assert.Equal(0, HlsxRuntimeHogLayout.CpuCoreOffset);
        Assert.Equal(HlsxRuntimeHogLayout.CpuCoreOffset + HlsxRuntimeHogLayout.MaxCpuCores, HlsxRuntimeHogLayout.RamSlotOffset);
        Assert.Equal(HlsxRuntimeHogLayout.RamSlotOffset + HlsxRuntimeHogLayout.MaxRamSlots, HlsxRuntimeHogLayout.CpuHogOffset);
        Assert.Equal(HlsxRuntimeHogLayout.CpuHogOffset + HlsxRuntimeHogLayout.MaxHogsPerFamily, HlsxRuntimeHogLayout.RamHogOffset);
        Assert.Equal(HlsxRuntimeHogLayout.RamHogOffset + HlsxRuntimeHogLayout.MaxHogsPerFamily, HlsxRuntimeHogLayout.GpuHogOffset);
        Assert.Equal(HlsxRuntimeHogLayout.GpuHogOffset + HlsxRuntimeHogLayout.MaxHogsPerFamily, HlsxRuntimeHogLayout.VramHogOffset);
        Assert.Equal(HlsxRuntimeHogLayout.VramHogOffset + HlsxRuntimeHogLayout.MaxHogsPerFamily, HlsxRuntimeHogLayout.EntryCount);
        Assert.Equal(HlsxRuntimeHogLayout.EntryCount * HlsxRuntimeHogLayout.EntryByteWidth, HlsxRuntimeHogLayout.BufferByteWidth);
    }

    [Theory]
    [InlineData(HlsxRuntimeCollectionKind.CpuCores, HlsxRuntimeHogLayout.CpuCoreOffset)]
    [InlineData(HlsxRuntimeCollectionKind.RamSlots, HlsxRuntimeHogLayout.RamSlotOffset)]
    [InlineData(HlsxRuntimeCollectionKind.CpuHogs, HlsxRuntimeHogLayout.CpuHogOffset)]
    [InlineData(HlsxRuntimeCollectionKind.RamHogs, HlsxRuntimeHogLayout.RamHogOffset)]
    [InlineData(HlsxRuntimeCollectionKind.GpuHogs, HlsxRuntimeHogLayout.GpuHogOffset)]
    [InlineData(HlsxRuntimeCollectionKind.VramHogs, HlsxRuntimeHogLayout.VramHogOffset)]
    public void OffsetOf_ReturnsCanonicalOffset(HlsxRuntimeCollectionKind kind, int expected)
    {
        Assert.Equal(expected, HlsxRuntimeHogLayout.OffsetOf(kind));
    }
}
