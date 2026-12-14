namespace Hlsx.Language.AutoParams;
[Flags]
public enum HlsxRuntimeMetricMask : long
{
    None = 0L,
    Cpu = 1L << 0,
    Gpu = 1L << 1,
    Ram = 1L << 2,
    Vram = 1L << 3,
    Battery = 1L << 6,
    Network = 1L << 7,
    CpuCores = 1L << 8,
    ProcessSelf = 1L << 9,
    ProcessRamHogs = 1L << 10,
    ProcessCpuHogs = 1L << 11,
    Audio = 1L << 12,
    ProcessGpuHogs = 1L << 13,
    ProcessVramHogs = 1L << 14,
    ProcessHogBuffer = 1L << 15,
    ProcessHogs = ProcessCpuHogs | ProcessRamHogs | ProcessGpuHogs | ProcessVramHogs,
    All = Cpu | Gpu | Ram | Vram | Battery | Network | CpuCores | ProcessSelf | ProcessHogs | Audio
}
