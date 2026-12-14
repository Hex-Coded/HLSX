using Hlsx.Language.Collections;
using Hlsx.Language.ShaderLanguage;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;
namespace Hlsx.Language.AutoParams;
public enum GlobalParamId
{
    None = 0,
    Time, Dt, Frame, Fps,
    HostPosition, HostSize, HostAspect, HostPixelSize,
    MonitorPosition, MonitorSize, MonitorAspect, MonitorPixelSize,
    MouseHostPosition, MouseHostUV, MouseMonitorPosition, MouseMonitorUV,
    RandomG,
    AudioAvailable, AudioVolume, AudioMaxVolume, AudioMuted, AudioRms, AudioPeak, AudioBass, AudioMid, AudioTreble, AudioSpectralCentroid, AudioSpectralCentroidHz, AudioFlux, AudioSampleRate, AudioBinCount, AudioNyquist,
    Cpu, Gpu, Ram, Vram,
    CpuSocketCount, CpuCoreCount, CpuVirtualCoreCount,
    RamSlotCount, RamPopulatedSlotCount,
    GpuPower, GpuPowerWatts, GpuFan, GpuFanRpm,
    Battery, Charging, NetUp, NetDown, NetUpBytesPerSecond, NetDownBytesPerSecond, NetUpMegabitsPerSecond, NetDownMegabitsPerSecond,
    HasCpu, HasGpu, HasRam, HasVram, HasBattery, HasNet,
    CpuSelf, RamSelf, RamCommit, RamCommitPeak, RamTotalMegabytes, RamTotalGigabytes, RamUsedMegabytes, RamUsedGigabytes, RamAvailableMegabytes, RamAvailableGigabytes, RamSelfMegabytes, RamSelfGigabytes, RamCommitMegabytes, RamCommitGigabytes, RamCommitPeakMegabytes, RamCommitPeakGigabytes, RamCommitLimitMegabytes, RamCommitLimitGigabytes,
    CpuHogCount, CpuHogTotalUsage, CpuHogOtherUsage,
    RamHogCount, RamHogTotalUsage, RamHogOtherUsage,
    GpuSelf,
    GpuGraphics, GpuCompute, GpuCopy, GpuVideoDecode, GpuVideoEncode, GpuVideoProcessing,
    GpuHogCount, GpuHogTotalUsage, GpuHogOtherUsage,
    VramSelf, VramShared, VramSelfShared, VramBudgetMegabytes, VramBudgetGigabytes, VramUsedMegabytes, VramUsedGigabytes, VramSharedMegabytes, VramSharedGigabytes, VramSelfMegabytes, VramSelfGigabytes, VramSelfSharedMegabytes, VramSelfSharedGigabytes,
    VramHogCount, VramHogTotalUsage, VramHogOtherUsage,
    RamInstalledSlotMask,
    GpuHeatAvailable, GpuHeat,
    DateYear, DateMonth, DateDay, DateDayOfWeek, DateDayOfYear,
    DateHour, DateMinute, DateSecond, DateMillisecond, DateDaysInMonth, DateIsLeapYear,
    DateMinuteProgress, DateHourProgress, DateDayProgress, DateWeekProgress, DateMonthProgress, DateYearProgress,
    AudioOnset, AudioBeat, AudioBeatPhase, AudioBpm, AudioBeatConfidence,
    AudioLeftRms, AudioRightRms, AudioLeftPeak, AudioRightPeak, AudioBalance, AudioChannelCount,
    AudioVisualGain,
}
