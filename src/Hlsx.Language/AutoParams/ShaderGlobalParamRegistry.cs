using Hlsx.Language.Collections;
using Hlsx.Language.ShaderLanguage;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;

namespace Hlsx.Language.AutoParams;

public static class ShaderGlobalParamRegistry
{
    static GlobalParamSpec SP(GlobalParamId id, string name, string shaderPath, string hlslType, bool isLive, HlsxValueDomain valueDomain = HlsxValueDomain.Unspecified) => new(id, "_" + name, shaderPath, hlslType, isLive, HlsxRuntimeMetricMask.None, valueDomain);
    static GlobalParamSpec A(GlobalParamId id, string name, string audioPath, string hlslType, bool isLive, HlsxValueDomain valueDomain) => new(id, "_" + name, "Audio." + audioPath, hlslType, isLive, HlsxRuntimeMetricMask.Audio, valueDomain);
    static GlobalParamSpec R(GlobalParamId id, string name, string hlslType, bool isLive, HlsxRuntimeMetricMask runtimeMetricMask = HlsxRuntimeMetricMask.None, HlsxValueDomain valueDomain = HlsxValueDomain.Unspecified) => new(id, "_" + name, "", hlslType, isLive, runtimeMetricMask, valueDomain, true);
    static GlobalParamSpec D(GlobalParamId id, string name, string datePath, string hlslType, HlsxValueDomain valueDomain = HlsxValueDomain.Unspecified) => new(id, "_" + name, "Date." + datePath, hlslType, true, HlsxRuntimeMetricMask.None, valueDomain);
    static GlobalParamSpec M(GlobalParamId id, string name, string metricsPath, string hlslType, bool isLive, HlsxRuntimeMetricMask runtimeMetricMask = HlsxRuntimeMetricMask.None, HlsxValueDomain valueDomain = HlsxValueDomain.Normalized)
    {
        string shaderPath = HlsxMetricPathNames.ToDisplayPath(HlsxMetricPathNames.DisplayRoot + "." + metricsPath);
        return new GlobalParamSpec(id, "_" + name, shaderPath, hlslType, isLive, runtimeMetricMask, valueDomain);
    }
    static readonly GlobalParamSpec[] Specs = BuildSpecs();
    static readonly GlobalParamSpec[] ShaderSpecList = ParamSpecs.ShaderFacing(Specs, static spec => spec.ShaderPath);
    static readonly Dictionary<string, GlobalParamSpec> SpecByName = ParamSpecs.UniqueByName(Specs, static spec => spec.Name, "Global");
    static readonly Dictionary<string, GlobalParamSpec> SpecByShaderPath = ParamSpecs.UniqueByShaderPath(ShaderSpecList, static spec => spec.ShaderPath, "Global");
    static readonly Dictionary<GlobalParamId, GlobalParamSpec> SpecById = ParamSpecs.ById(Specs, static spec => spec.Id);
    static readonly string[] NameList = ParamSpecs.Names(Specs, static spec => spec.Name);
    static readonly string[] ShaderPathList = ParamSpecs.Names(ShaderSpecList, static spec => spec.ShaderPath);
    static readonly GlobalParamSpec[] MetricSpecList = ShaderSpecList.Where(x => x.IsStructMember && HlsxMetricPathNames.IsMetricRoot(x.StructName)).ToArray();
    static readonly GlobalParamSpec[] AudioSpecList = ShaderSpecList.Where(x => x.IsStructMember && string.Equals(x.StructName, "Audio", StringComparison.Ordinal)).ToArray();
    static readonly IReadOnlyList<GlobalParamSpec> ReadOnlyStorageSpecs = HlsxCollectionSnapshot.Freeze(Specs);
    static readonly IReadOnlyList<GlobalParamSpec> ReadOnlyShaderSpecs = HlsxCollectionSnapshot.Freeze(ShaderSpecList);
    static readonly IReadOnlyList<GlobalParamSpec> ReadOnlyMetricSpecs = HlsxCollectionSnapshot.Freeze(MetricSpecList);
    static readonly IReadOnlyList<GlobalParamSpec> ReadOnlyAudioSpecs = HlsxCollectionSnapshot.Freeze(AudioSpecList);
    public static string[] StorageNames => HlsxCollectionSnapshot.Clone(NameList);
    public static string[] ShaderPaths => HlsxCollectionSnapshot.Clone(ShaderPathList);
    public static IReadOnlyList<GlobalParamSpec> StorageSpecs => ReadOnlyStorageSpecs;
    public static IReadOnlyList<GlobalParamSpec> ShaderSpecs => ReadOnlyShaderSpecs;
    public static readonly CBufferLayout Layout = ParamSpecs.BuildLayout(Specs, static spec => spec.Name, static spec => spec.HlslType);
    public static string GlobalCBufferHlsl => Layout.ToHlsl(C.CBuffer.GlobalName, C.CBuffer.GlobalRegister, "_g_pad");
    public static IReadOnlyList<GlobalParamSpec> Metrics => ReadOnlyMetricSpecs;
    public static IReadOnlyList<GlobalParamSpec> Audio => ReadOnlyAudioSpecs;
    public static bool IsStorageName(string storageName) => TryGetStorageSpec(storageName, out _);
    internal static bool IsShaderPath(string shaderPath) => TryGetShaderSpec(shaderPath, out _);
    internal static GlobalParamId ResolveShaderPath(string shaderPath) => TryGetShaderSpec(shaderPath, out GlobalParamSpec spec) ? spec.Id : GlobalParamId.None;
    internal static HlsxRuntimeMetricMask RuntimeMetricMaskOf(string shaderPath) => TryGetShaderSpec(shaderPath, out GlobalParamSpec spec) ? spec.RuntimeMetricMask : HlsxRuntimeMetricMask.None;
    public static bool TryGetShaderSpec(string shaderPath, out GlobalParamSpec spec)
    {
        if(!string.IsNullOrWhiteSpace(shaderPath) && SpecByShaderPath.TryGetValue(shaderPath, out spec))
            return true;
        spec = default;
        return false;
    }

    static GlobalParamSpec[] BuildSpecs()
    {
        List<GlobalParamSpec> specs =
        [
            SP(GlobalParamId.Time, C.GlobalParam.Time, "Time", C.Types.Float, true),
            SP(GlobalParamId.Dt, C.GlobalParam.Dt, "Time.Dt", C.Types.Float, true),
            SP(GlobalParamId.Frame, C.GlobalParam.Frame, "Time.Frame", C.Types.UInt, true, HlsxValueDomain.Count),
            SP(GlobalParamId.Fps, C.GlobalParam.Fps, "Time.Fps", C.Types.Float, true),
            SP(GlobalParamId.HostPosition, C.GlobalParam.HostPosition, "Host.Position", C.Types.Float2, false),
            SP(GlobalParamId.HostSize, C.GlobalParam.HostSize, "Host.Size", C.Types.Float2, false),
            SP(GlobalParamId.HostAspect, C.GlobalParam.HostAspect, "Host.Aspect", C.Types.Float, false),
            SP(GlobalParamId.HostPixelSize, C.GlobalParam.HostPixelSize, "Host.PixelSize", C.Types.Float2, false),
            SP(GlobalParamId.MonitorPosition, C.GlobalParam.MonitorPosition, "Monitor.Position", C.Types.Float2, false),
            SP(GlobalParamId.MonitorSize, C.GlobalParam.MonitorSize, "Monitor.Size", C.Types.Float2, false),
            SP(GlobalParamId.MonitorAspect, C.GlobalParam.MonitorAspect, "Monitor.Aspect", C.Types.Float, false),
            SP(GlobalParamId.MonitorPixelSize, C.GlobalParam.MonitorPixelSize, "Monitor.PixelSize", C.Types.Float2, false),
            SP(GlobalParamId.MouseHostPosition, C.GlobalParam.MouseHostPosition, "Mouse.HostPosition", C.Types.Float2, true),
            SP(GlobalParamId.MouseHostUV, C.GlobalParam.MouseHostUV, "Mouse.HostUV", C.Types.Float2, true),
            SP(GlobalParamId.MouseMonitorPosition, C.GlobalParam.MouseMonitorPosition, "Mouse.MonitorPosition", C.Types.Float2, true),
            SP(GlobalParamId.MouseMonitorUV, C.GlobalParam.MouseMonitorUV, "Mouse.MonitorUV", C.Types.Float2, true),
            SP(GlobalParamId.RandomG, C.GlobalParam.RandomG, "Rand.Global", C.Types.Float, false),
            A(GlobalParamId.AudioAvailable, "audioAvailable", "Available", C.Types.UInt, true, HlsxValueDomain.Availability),
            A(GlobalParamId.AudioVolume, "audioVolume", "Volume", C.Types.Float, true, HlsxValueDomain.Normalized),
            A(GlobalParamId.AudioMaxVolume, "audioMaxVolume", "MaxVolume", C.Types.Float, true, HlsxValueDomain.Normalized),
            A(GlobalParamId.AudioMuted, "audioMuted", "Muted", C.Types.UInt, true, HlsxValueDomain.Boolean),
            A(GlobalParamId.AudioRms, "audioRms", "Rms", C.Types.Float, true, HlsxValueDomain.Normalized),
            A(GlobalParamId.AudioPeak, "audioPeak", "Peak", C.Types.Float, true, HlsxValueDomain.Normalized),
            A(GlobalParamId.AudioBass, "audioBass", "Bass", C.Types.Float, true, HlsxValueDomain.Normalized),
            A(GlobalParamId.AudioMid, "audioMid", "Mid", C.Types.Float, true, HlsxValueDomain.Normalized),
            A(GlobalParamId.AudioTreble, "audioTreble", "Treble", C.Types.Float, true, HlsxValueDomain.Normalized),
            A(GlobalParamId.AudioSpectralCentroid, "audioSpectralCentroid", "SpectralCentroid", C.Types.Float, true, HlsxValueDomain.Normalized),
            A(GlobalParamId.AudioSpectralCentroidHz, "audioSpectralCentroidHz", "SpectralCentroidHz", C.Types.Float, true, HlsxValueDomain.Frequency),
            A(GlobalParamId.AudioFlux, "audioFlux", "Flux", C.Types.Float, true, HlsxValueDomain.Normalized),
            A(GlobalParamId.AudioSampleRate, "audioSampleRate", "SampleRate", C.Types.UInt, true, HlsxValueDomain.Frequency),
            A(GlobalParamId.AudioBinCount, "audioBinCount", "BinCount", C.Types.UInt, true, HlsxValueDomain.Count),
            A(GlobalParamId.AudioNyquist, "audioNyquist", "Nyquist", C.Types.Float, true, HlsxValueDomain.Frequency),
            M(GlobalParamId.Cpu, C.GlobalParam.Cpu, "cpu.usage", C.Types.Float, true, HlsxRuntimeMetricMask.Cpu),
            M(GlobalParamId.CpuSocketCount, "cpuSocketCount", "cpu.sockets.count", C.Types.UInt, false, HlsxRuntimeMetricMask.CpuCores, HlsxValueDomain.Count),
            M(GlobalParamId.CpuCoreCount, "cpuCoreCount", "cpu.cores.physicalCount", C.Types.UInt, false, HlsxRuntimeMetricMask.CpuCores, HlsxValueDomain.Count),
            M(GlobalParamId.CpuVirtualCoreCount, "cpuVirtualCoreCount", "cpu.cores.count", C.Types.UInt, false, HlsxRuntimeMetricMask.CpuCores, HlsxValueDomain.Count),
            M(GlobalParamId.Gpu, C.GlobalParam.Gpu, "gpu.usage", C.Types.Float, true, HlsxRuntimeMetricMask.Gpu),
            M(GlobalParamId.Ram, C.GlobalParam.Ram, "ram.usage", C.Types.Float, true, HlsxRuntimeMetricMask.Ram),
            M(GlobalParamId.Vram, C.GlobalParam.Vram, "vram.usage", C.Types.Float, true, HlsxRuntimeMetricMask.Vram),
            M(GlobalParamId.CpuSelf, C.GlobalParam.CpuSelf, "cpu.self", C.Types.Float, true, HlsxRuntimeMetricMask.ProcessSelf),
            M(GlobalParamId.RamSelf, C.GlobalParam.RamSelf, "ram.self", C.Types.Float, true, HlsxRuntimeMetricMask.ProcessSelf),
            M(GlobalParamId.RamCommit, C.GlobalParam.RamCommit, "ram.commitUsage", C.Types.Float, true, HlsxRuntimeMetricMask.Ram),
            M(GlobalParamId.RamCommitPeak, C.GlobalParam.RamCommitPeak, "ram.commitPeakUsage", C.Types.Float, true, HlsxRuntimeMetricMask.Ram),
            M(GlobalParamId.RamTotalMegabytes, "ramTotalMegabytes", "ram.totalMegabytes", C.Types.Float, false, HlsxRuntimeMetricMask.Ram, HlsxValueDomain.Megabytes),
            M(GlobalParamId.RamTotalGigabytes, "ramTotalGigabytes", "ram.totalGigabytes", C.Types.Float, false, HlsxRuntimeMetricMask.Ram, HlsxValueDomain.Gigabytes),
            M(GlobalParamId.RamUsedMegabytes, "ramUsedMegabytes", "ram.usedMegabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Ram, HlsxValueDomain.Megabytes),
            M(GlobalParamId.RamUsedGigabytes, "ramUsedGigabytes", "ram.usedGigabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Ram, HlsxValueDomain.Gigabytes),
            M(GlobalParamId.RamAvailableMegabytes, "ramAvailableMegabytes", "ram.availableMegabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Ram, HlsxValueDomain.Megabytes),
            M(GlobalParamId.RamAvailableGigabytes, "ramAvailableGigabytes", "ram.availableGigabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Ram, HlsxValueDomain.Gigabytes),
            M(GlobalParamId.RamSelfMegabytes, "ramSelfMegabytes", "ram.selfMegabytes", C.Types.Float, true, HlsxRuntimeMetricMask.ProcessSelf, HlsxValueDomain.Megabytes),
            M(GlobalParamId.RamSelfGigabytes, "ramSelfGigabytes", "ram.selfGigabytes", C.Types.Float, true, HlsxRuntimeMetricMask.ProcessSelf, HlsxValueDomain.Gigabytes),
            M(GlobalParamId.RamCommitMegabytes, "ramCommitMegabytes", "ram.commitMegabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Ram, HlsxValueDomain.Megabytes),
            M(GlobalParamId.RamCommitGigabytes, "ramCommitGigabytes", "ram.commitGigabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Ram, HlsxValueDomain.Gigabytes),
            M(GlobalParamId.RamCommitPeakMegabytes, "ramCommitPeakMegabytes", "ram.commitPeakMegabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Ram, HlsxValueDomain.Megabytes),
            M(GlobalParamId.RamCommitPeakGigabytes, "ramCommitPeakGigabytes", "ram.commitPeakGigabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Ram, HlsxValueDomain.Gigabytes),
            M(GlobalParamId.RamCommitLimitMegabytes, "ramCommitLimitMegabytes", "ram.commitLimitMegabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Ram, HlsxValueDomain.Megabytes),
            M(GlobalParamId.RamCommitLimitGigabytes, "ramCommitLimitGigabytes", "ram.commitLimitGigabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Ram, HlsxValueDomain.Gigabytes),
            M(GlobalParamId.RamSlotCount, "ramSlotCount", "ram.slots.count", C.Types.UInt, false, HlsxRuntimeMetricMask.Ram, HlsxValueDomain.Count),
            M(GlobalParamId.RamPopulatedSlotCount, "ramPopulatedSlotCount", "ram.slots.populatedCount", C.Types.UInt, false, HlsxRuntimeMetricMask.Ram, HlsxValueDomain.Count),
            M(GlobalParamId.GpuPower, "gpuPower", "gpu.power", C.Types.Float, true, HlsxRuntimeMetricMask.Gpu),
            M(GlobalParamId.GpuPowerWatts, "gpuPowerWatts", "gpu.powerWatts", C.Types.Float, true, HlsxRuntimeMetricMask.Gpu, HlsxValueDomain.Watts),
            M(GlobalParamId.GpuFan, "gpuFan", "gpu.fan", C.Types.Float, true, HlsxRuntimeMetricMask.Gpu),
            M(GlobalParamId.GpuFanRpm, "gpuFanRpm", "gpu.fanRpm", C.Types.Float, true, HlsxRuntimeMetricMask.Gpu, HlsxValueDomain.RevolutionsPerMinute),
        ];
        AddHogSummary(specs, GlobalParamId.CpuHogCount, GlobalParamId.CpuHogTotalUsage, GlobalParamId.CpuHogOtherUsage, "cpuHog", "cpu.hogs", HlsxRuntimeMetricMask.ProcessCpuHogs);
        AddHogSummary(specs, GlobalParamId.RamHogCount, GlobalParamId.RamHogTotalUsage, GlobalParamId.RamHogOtherUsage, "ramHog", "ram.hogs", HlsxRuntimeMetricMask.ProcessRamHogs);
        specs.Add(M(GlobalParamId.Battery, C.GlobalParam.Battery, "battery.level", C.Types.Float, true, HlsxRuntimeMetricMask.Battery));
        specs.Add(M(GlobalParamId.Charging, C.GlobalParam.Charging, "battery.charging", C.Types.UInt, true, HlsxRuntimeMetricMask.Battery, HlsxValueDomain.Boolean));
        specs.Add(M(GlobalParamId.NetUp, C.GlobalParam.NetUp, "net.up", C.Types.Float, true, HlsxRuntimeMetricMask.Network));
        specs.Add(M(GlobalParamId.NetDown, C.GlobalParam.NetDown, "net.down", C.Types.Float, true, HlsxRuntimeMetricMask.Network));
        specs.Add(M(GlobalParamId.NetUpBytesPerSecond, "netUpBytesPerSecond", "net.upBytesPerSecond", C.Types.Float, true, HlsxRuntimeMetricMask.Network, HlsxValueDomain.BytesPerSecond));
        specs.Add(M(GlobalParamId.NetDownBytesPerSecond, "netDownBytesPerSecond", "net.downBytesPerSecond", C.Types.Float, true, HlsxRuntimeMetricMask.Network, HlsxValueDomain.BytesPerSecond));
        specs.Add(M(GlobalParamId.NetUpMegabitsPerSecond, "netUpMegabitsPerSecond", "net.upMegabitsPerSecond", C.Types.Float, true, HlsxRuntimeMetricMask.Network, HlsxValueDomain.MegabitsPerSecond));
        specs.Add(M(GlobalParamId.NetDownMegabitsPerSecond, "netDownMegabitsPerSecond", "net.downMegabitsPerSecond", C.Types.Float, true, HlsxRuntimeMetricMask.Network, HlsxValueDomain.MegabitsPerSecond));
        specs.Add(M(GlobalParamId.HasCpu, C.GlobalParam.HasCpu, "cpu.available", C.Types.UInt, true, HlsxRuntimeMetricMask.Cpu, HlsxValueDomain.Availability));
        specs.Add(M(GlobalParamId.HasGpu, C.GlobalParam.HasGpu, "gpu.available", C.Types.UInt, true, HlsxRuntimeMetricMask.Gpu, HlsxValueDomain.Availability));
        specs.Add(M(GlobalParamId.HasRam, C.GlobalParam.HasRam, "ram.available", C.Types.UInt, true, HlsxRuntimeMetricMask.Ram, HlsxValueDomain.Availability));
        specs.Add(M(GlobalParamId.HasVram, C.GlobalParam.HasVram, "vram.available", C.Types.UInt, true, HlsxRuntimeMetricMask.Vram, HlsxValueDomain.Availability));
        specs.Add(M(GlobalParamId.HasBattery, C.GlobalParam.HasBattery, "battery.available", C.Types.UInt, true, HlsxRuntimeMetricMask.Battery, HlsxValueDomain.Availability));
        specs.Add(M(GlobalParamId.HasNet, C.GlobalParam.HasNet, "net.available", C.Types.UInt, true, HlsxRuntimeMetricMask.Network, HlsxValueDomain.Availability));
        specs.Add(M(GlobalParamId.GpuSelf, C.GlobalParam.GpuSelf, "gpu.self", C.Types.Float, true, HlsxRuntimeMetricMask.Gpu));
        specs.Add(M(GlobalParamId.GpuGraphics, C.GlobalParam.GpuGraphics, "gpu.graphics", C.Types.Float, true, HlsxRuntimeMetricMask.Gpu));
        specs.Add(M(GlobalParamId.GpuCompute, C.GlobalParam.GpuCompute, "gpu.compute", C.Types.Float, true, HlsxRuntimeMetricMask.Gpu));
        specs.Add(M(GlobalParamId.GpuCopy, C.GlobalParam.GpuCopy, "gpu.copy", C.Types.Float, true, HlsxRuntimeMetricMask.Gpu));
        specs.Add(M(GlobalParamId.GpuVideoDecode, C.GlobalParam.GpuVideoDecode, "gpu.videoDecode", C.Types.Float, true, HlsxRuntimeMetricMask.Gpu));
        specs.Add(M(GlobalParamId.GpuVideoEncode, C.GlobalParam.GpuVideoEncode, "gpu.videoEncode", C.Types.Float, true, HlsxRuntimeMetricMask.Gpu));
        specs.Add(M(GlobalParamId.GpuVideoProcessing, C.GlobalParam.GpuVideoProcessing, "gpu.videoProcessing", C.Types.Float, true, HlsxRuntimeMetricMask.Gpu));
        AddHogSummary(specs, GlobalParamId.GpuHogCount, GlobalParamId.GpuHogTotalUsage, GlobalParamId.GpuHogOtherUsage, "gpuHog", "gpu.hogs", HlsxRuntimeMetricMask.ProcessGpuHogs);
        specs.Add(M(GlobalParamId.VramSelf, C.GlobalParam.VramSelf, "vram.self", C.Types.Float, true, HlsxRuntimeMetricMask.Vram));
        specs.Add(M(GlobalParamId.VramShared, C.GlobalParam.VramShared, "vram.shared", C.Types.Float, true, HlsxRuntimeMetricMask.Vram));
        specs.Add(M(GlobalParamId.VramSelfShared, C.GlobalParam.VramSelfShared, "vram.selfShared", C.Types.Float, true, HlsxRuntimeMetricMask.Vram));
        specs.Add(M(GlobalParamId.VramBudgetMegabytes, "vramBudgetMegabytes", "vram.budgetMegabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Vram, HlsxValueDomain.Megabytes));
        specs.Add(M(GlobalParamId.VramBudgetGigabytes, "vramBudgetGigabytes", "vram.budgetGigabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Vram, HlsxValueDomain.Gigabytes));
        specs.Add(M(GlobalParamId.VramUsedMegabytes, "vramUsedMegabytes", "vram.usedMegabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Vram, HlsxValueDomain.Megabytes));
        specs.Add(M(GlobalParamId.VramUsedGigabytes, "vramUsedGigabytes", "vram.usedGigabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Vram, HlsxValueDomain.Gigabytes));
        specs.Add(M(GlobalParamId.VramSharedMegabytes, "vramSharedMegabytes", "vram.sharedMegabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Vram, HlsxValueDomain.Megabytes));
        specs.Add(M(GlobalParamId.VramSharedGigabytes, "vramSharedGigabytes", "vram.sharedGigabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Vram, HlsxValueDomain.Gigabytes));
        specs.Add(M(GlobalParamId.VramSelfMegabytes, "vramSelfMegabytes", "vram.selfMegabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Vram, HlsxValueDomain.Megabytes));
        specs.Add(M(GlobalParamId.VramSelfGigabytes, "vramSelfGigabytes", "vram.selfGigabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Vram, HlsxValueDomain.Gigabytes));
        specs.Add(M(GlobalParamId.VramSelfSharedMegabytes, "vramSelfSharedMegabytes", "vram.selfSharedMegabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Vram, HlsxValueDomain.Megabytes));
        specs.Add(M(GlobalParamId.VramSelfSharedGigabytes, "vramSelfSharedGigabytes", "vram.selfSharedGigabytes", C.Types.Float, true, HlsxRuntimeMetricMask.Vram, HlsxValueDomain.Gigabytes));
        AddHogSummary(specs, GlobalParamId.VramHogCount, GlobalParamId.VramHogTotalUsage, GlobalParamId.VramHogOtherUsage, "vramHog", "vram.hogs", HlsxRuntimeMetricMask.ProcessVramHogs);
        specs.Add(M(GlobalParamId.RamInstalledSlotMask, "ramInstalledSlotMask", "ram.slots.installedSlotMask", C.Types.UInt, false, HlsxRuntimeMetricMask.Ram, HlsxValueDomain.BitMask));
        specs.Add(M(GlobalParamId.GpuHeatAvailable, "gpuHeatAvailable", "gpu.heatAvailable", C.Types.UInt, true, HlsxRuntimeMetricMask.Gpu, HlsxValueDomain.Availability));
        specs.Add(M(GlobalParamId.GpuHeat, "gpuHeat", "gpu.heat", C.Types.Float, true, HlsxRuntimeMetricMask.Gpu));
        specs.Add(D(GlobalParamId.DateYear, C.GlobalParam.DateYear, "Year", C.Types.UInt));
        specs.Add(D(GlobalParamId.DateMonth, C.GlobalParam.DateMonth, "Month", C.Types.UInt));
        specs.Add(D(GlobalParamId.DateDay, C.GlobalParam.DateDay, "Day", C.Types.UInt));
        specs.Add(D(GlobalParamId.DateDayOfWeek, C.GlobalParam.DateDayOfWeek, "DayOfWeek", C.Types.UInt));
        specs.Add(D(GlobalParamId.DateDayOfYear, C.GlobalParam.DateDayOfYear, "DayOfYear", C.Types.UInt));
        specs.Add(D(GlobalParamId.DateHour, C.GlobalParam.DateHour, "Hour", C.Types.UInt));
        specs.Add(D(GlobalParamId.DateMinute, C.GlobalParam.DateMinute, "Minute", C.Types.UInt));
        specs.Add(D(GlobalParamId.DateSecond, C.GlobalParam.DateSecond, "Second", C.Types.UInt));
        specs.Add(D(GlobalParamId.DateMillisecond, C.GlobalParam.DateMillisecond, "Millisecond", C.Types.UInt));
        specs.Add(D(GlobalParamId.DateDaysInMonth, C.GlobalParam.DateDaysInMonth, "DaysInMonth", C.Types.UInt, HlsxValueDomain.Count));
        specs.Add(D(GlobalParamId.DateIsLeapYear, C.GlobalParam.DateIsLeapYear, "IsLeapYear", C.Types.UInt, HlsxValueDomain.Boolean));
        specs.Add(D(GlobalParamId.DateMinuteProgress, C.GlobalParam.DateMinuteProgress, "MinuteProgress", C.Types.Float, HlsxValueDomain.Normalized));
        specs.Add(D(GlobalParamId.DateHourProgress, C.GlobalParam.DateHourProgress, "HourProgress", C.Types.Float, HlsxValueDomain.Normalized));
        specs.Add(D(GlobalParamId.DateDayProgress, C.GlobalParam.DateDayProgress, "DayProgress", C.Types.Float, HlsxValueDomain.Normalized));
        specs.Add(D(GlobalParamId.DateWeekProgress, C.GlobalParam.DateWeekProgress, "WeekProgress", C.Types.Float, HlsxValueDomain.Normalized));
        specs.Add(D(GlobalParamId.DateMonthProgress, C.GlobalParam.DateMonthProgress, "MonthProgress", C.Types.Float, HlsxValueDomain.Normalized));
        specs.Add(D(GlobalParamId.DateYearProgress, C.GlobalParam.DateYearProgress, "YearProgress", C.Types.Float, HlsxValueDomain.Normalized));
        specs.Add(A(GlobalParamId.AudioOnset, "audioOnset", "Onset", C.Types.Float, true, HlsxValueDomain.Normalized));
        specs.Add(A(GlobalParamId.AudioBeat, "audioBeat", "Beat", C.Types.Float, true, HlsxValueDomain.Normalized));
        specs.Add(A(GlobalParamId.AudioBeatPhase, "audioBeatPhase", "BeatPhase", C.Types.Float, true, HlsxValueDomain.Normalized));
        specs.Add(A(GlobalParamId.AudioBpm, "audioBpm", "Bpm", C.Types.Float, true, HlsxValueDomain.Tempo));
        specs.Add(A(GlobalParamId.AudioBeatConfidence, "audioBeatConfidence", "BeatConfidence", C.Types.Float, true, HlsxValueDomain.Normalized));
        specs.Add(A(GlobalParamId.AudioLeftRms, "audioLeftRms", "LeftRms", C.Types.Float, true, HlsxValueDomain.Normalized));
        specs.Add(A(GlobalParamId.AudioRightRms, "audioRightRms", "RightRms", C.Types.Float, true, HlsxValueDomain.Normalized));
        specs.Add(A(GlobalParamId.AudioLeftPeak, "audioLeftPeak", "LeftPeak", C.Types.Float, true, HlsxValueDomain.Normalized));
        specs.Add(A(GlobalParamId.AudioRightPeak, "audioRightPeak", "RightPeak", C.Types.Float, true, HlsxValueDomain.Normalized));
        specs.Add(A(GlobalParamId.AudioBalance, "audioBalance", "Balance", C.Types.Float, true, HlsxValueDomain.Unspecified));
        specs.Add(A(GlobalParamId.AudioChannelCount, "audioChannelCount", "ChannelCount", C.Types.UInt, true, HlsxValueDomain.Count));
        specs.Add(R(GlobalParamId.AudioVisualGain, "audioVisualGain", C.Types.Float, true, HlsxRuntimeMetricMask.Audio));
        return specs.ToArray();
    }

    static void AddHogSummary(List<GlobalParamSpec> specs, GlobalParamId countId, GlobalParamId totalId, GlobalParamId otherId, string storagePrefix, string pathPrefix, HlsxRuntimeMetricMask mask)
    {
        specs.Add(M(countId, storagePrefix + "Count", pathPrefix + ".count", C.Types.UInt, true, mask, HlsxValueDomain.Count));
        specs.Add(M(totalId, storagePrefix + "TotalUsage", pathPrefix + ".totalUsage", C.Types.Float, true, mask));
        specs.Add(M(otherId, storagePrefix + "OtherUsage", pathPrefix + ".otherUsage", C.Types.Float, true, mask));
    }

    public static bool TryGetStorageSpec(string name, out GlobalParamSpec spec)
    {
        if(!string.IsNullOrWhiteSpace(name) && SpecByName.TryGetValue(name, out spec))
            return true;
        spec = default;
        return false;
    }
    internal static string StorageName(GlobalParamId id) => TryGetSpec(id, out GlobalParamSpec spec) ? spec.Name : "";
    public static bool TryGetSpec(GlobalParamId id, out GlobalParamSpec spec)
    {
        if(SpecById.TryGetValue(id, out spec))
            return true;
        spec = default;
        return false;
    }
}
