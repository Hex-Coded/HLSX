namespace Hlsx.Language.AutoParams;

public enum HlsxRuntimeCollectionKind : byte
{
    CpuCores = 0,
    RamSlots = 1,
    CpuHogs = 2,
    RamHogs = 3,
    GpuHogs = 4,
    VramHogs = 5
}

public enum HlsxProcessHogFamily : byte
{
    Cpu = 0,
    Ram = 1,
    Gpu = 2,
    Vram = 3
}

public static class HlsxRuntimeHogLayout
{
    public const int MaxCpuCores = 1024;
    public const int MaxRamSlots = 32;
    public const int MaxHogsPerFamily = 128;
    public const int EntryByteWidth = 16;
    public const int BufferTextureSlot = 126;
    public const string BufferName = "Hlsx_RuntimeCollections";

    public const int CpuCoreOffset = 0;
    public const int RamSlotOffset = CpuCoreOffset + MaxCpuCores;
    public const int CpuHogOffset = RamSlotOffset + MaxRamSlots;
    public const int RamHogOffset = CpuHogOffset + MaxHogsPerFamily;
    public const int GpuHogOffset = RamHogOffset + MaxHogsPerFamily;
    public const int VramHogOffset = GpuHogOffset + MaxHogsPerFamily;
    public const int EntryCount = VramHogOffset + MaxHogsPerFamily;
    public const int BufferByteWidth = EntryCount * EntryByteWidth;

    public static int OffsetOf(HlsxRuntimeCollectionKind kind) => kind switch
    {
        HlsxRuntimeCollectionKind.CpuCores => CpuCoreOffset,
        HlsxRuntimeCollectionKind.RamSlots => RamSlotOffset,
        HlsxRuntimeCollectionKind.CpuHogs => CpuHogOffset,
        HlsxRuntimeCollectionKind.RamHogs => RamHogOffset,
        HlsxRuntimeCollectionKind.GpuHogs => GpuHogOffset,
        HlsxRuntimeCollectionKind.VramHogs => VramHogOffset,
        _ => 0
    };

    public static int OffsetOf(HlsxProcessHogFamily family) => family switch
    {
        HlsxProcessHogFamily.Cpu => CpuHogOffset,
        HlsxProcessHogFamily.Ram => RamHogOffset,
        HlsxProcessHogFamily.Gpu => GpuHogOffset,
        HlsxProcessHogFamily.Vram => VramHogOffset,
        _ => CpuHogOffset
    };

    public static HlsxRuntimeMetricMask MaskOf(HlsxProcessHogFamily family) => family switch
    {
        HlsxProcessHogFamily.Cpu => HlsxRuntimeMetricMask.ProcessCpuHogs,
        HlsxProcessHogFamily.Ram => HlsxRuntimeMetricMask.ProcessRamHogs,
        HlsxProcessHogFamily.Gpu => HlsxRuntimeMetricMask.ProcessGpuHogs,
        HlsxProcessHogFamily.Vram => HlsxRuntimeMetricMask.ProcessVramHogs,
        _ => HlsxRuntimeMetricMask.None
    };

    public static bool IsRequired(HlsxRuntimeMetricMask mask) => (mask & (HlsxRuntimeMetricMask.CpuCores | HlsxRuntimeMetricMask.Ram | HlsxRuntimeMetricMask.ProcessHogBuffer)) != 0;
}
