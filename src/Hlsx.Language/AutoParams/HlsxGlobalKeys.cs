using System.Numerics;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;
namespace Hlsx.Language.AutoParams;
public enum HlsxGlobalValueKind : byte
{
    None = 0,
    Float,
    UInt,
    Float2,
    Float3,
    Float4
}
public readonly struct HlsxGlobalKey<T> : IEquatable<HlsxGlobalKey<T>> where T : struct
{
    public GlobalParamId Id { get; }
    public string StorageName => ShaderGlobalParamRegistry.StorageName(Id);
    internal HlsxGlobalKey(GlobalParamId id) => Id = id;
    public bool Equals(HlsxGlobalKey<T> other) => Id == other.Id;
    public override bool Equals(object? obj) => obj is HlsxGlobalKey<T> other && Equals(other);
    public override int GetHashCode() => (int)Id;
    public override string ToString() => StorageName;
    public static bool operator ==(HlsxGlobalKey<T> left, HlsxGlobalKey<T> right) => left.Equals(right);
    public static bool operator !=(HlsxGlobalKey<T> left, HlsxGlobalKey<T> right) => !left.Equals(right);
}
public readonly struct HlsxGlobalValue
{
    public HlsxGlobalValueKind Kind { get; }
    public float FloatValue { get; }
    public uint UIntValue { get; }
    public Vector2 Float2Value { get; }
    public Vector3 Float3Value { get; }
    public Vector4 Float4Value { get; }
    public object? BoxedValue => Kind switch
    {
        HlsxGlobalValueKind.Float => FloatValue,
        HlsxGlobalValueKind.UInt => UIntValue,
        HlsxGlobalValueKind.Float2 => Float2Value,
        HlsxGlobalValueKind.Float3 => Float3Value,
        HlsxGlobalValueKind.Float4 => Float4Value,
        _ => null
    };
    HlsxGlobalValue(HlsxGlobalValueKind kind, float floatValue, uint uintValue, Vector2 float2Value, Vector3 float3Value, Vector4 float4Value)
    {
        Kind = kind;
        FloatValue = floatValue;
        UIntValue = uintValue;
        Float2Value = float2Value;
        Float3Value = float3Value;
        Float4Value = float4Value;
    }
    internal static HlsxGlobalValue FromFloat(float value) => new(HlsxGlobalValueKind.Float, value, default, default, default, default);
    internal static HlsxGlobalValue FromUInt(uint value) => new(HlsxGlobalValueKind.UInt, default, value, default, default, default);
    internal static HlsxGlobalValue FromFloat2(Vector2 value) => new(HlsxGlobalValueKind.Float2, default, default, value, default, default);
    internal static HlsxGlobalValue FromFloat3(Vector3 value) => new(HlsxGlobalValueKind.Float3, default, default, default, value, default);
    internal static HlsxGlobalValue FromFloat4(Vector4 value) => new(HlsxGlobalValueKind.Float4, default, default, default, default, value);
}
public static class HlsxGlobalKeys
{
    public static readonly HlsxGlobalKey<float> Time = Float(GlobalParamId.Time);
    public static readonly HlsxGlobalKey<float> Dt = Float(GlobalParamId.Dt);
    public static readonly HlsxGlobalKey<uint> Frame = UInt(GlobalParamId.Frame);
    public static readonly HlsxGlobalKey<float> Fps = Float(GlobalParamId.Fps);
    public static readonly HlsxGlobalKey<uint> DateYear = UInt(GlobalParamId.DateYear);
    public static readonly HlsxGlobalKey<uint> DateMonth = UInt(GlobalParamId.DateMonth);
    public static readonly HlsxGlobalKey<uint> DateDay = UInt(GlobalParamId.DateDay);
    public static readonly HlsxGlobalKey<uint> DateDayOfWeek = UInt(GlobalParamId.DateDayOfWeek);
    public static readonly HlsxGlobalKey<uint> DateDayOfYear = UInt(GlobalParamId.DateDayOfYear);
    public static readonly HlsxGlobalKey<uint> DateHour = UInt(GlobalParamId.DateHour);
    public static readonly HlsxGlobalKey<uint> DateMinute = UInt(GlobalParamId.DateMinute);
    public static readonly HlsxGlobalKey<uint> DateSecond = UInt(GlobalParamId.DateSecond);
    public static readonly HlsxGlobalKey<uint> DateMillisecond = UInt(GlobalParamId.DateMillisecond);
    public static readonly HlsxGlobalKey<uint> DateDaysInMonth = UInt(GlobalParamId.DateDaysInMonth);
    public static readonly HlsxGlobalKey<uint> DateIsLeapYear = UInt(GlobalParamId.DateIsLeapYear);
    public static readonly HlsxGlobalKey<float> DateMinuteProgress = Float(GlobalParamId.DateMinuteProgress);
    public static readonly HlsxGlobalKey<float> DateHourProgress = Float(GlobalParamId.DateHourProgress);
    public static readonly HlsxGlobalKey<float> DateDayProgress = Float(GlobalParamId.DateDayProgress);
    public static readonly HlsxGlobalKey<float> DateWeekProgress = Float(GlobalParamId.DateWeekProgress);
    public static readonly HlsxGlobalKey<float> DateMonthProgress = Float(GlobalParamId.DateMonthProgress);
    public static readonly HlsxGlobalKey<float> DateYearProgress = Float(GlobalParamId.DateYearProgress);
    public static readonly HlsxGlobalKey<Vector2> HostPosition = Float2(GlobalParamId.HostPosition);
    public static readonly HlsxGlobalKey<Vector2> HostSize = Float2(GlobalParamId.HostSize);
    public static readonly HlsxGlobalKey<float> HostAspect = Float(GlobalParamId.HostAspect);
    public static readonly HlsxGlobalKey<Vector2> HostPixelSize = Float2(GlobalParamId.HostPixelSize);
    public static readonly HlsxGlobalKey<Vector2> MonitorPosition = Float2(GlobalParamId.MonitorPosition);
    public static readonly HlsxGlobalKey<Vector2> MonitorSize = Float2(GlobalParamId.MonitorSize);
    public static readonly HlsxGlobalKey<float> MonitorAspect = Float(GlobalParamId.MonitorAspect);
    public static readonly HlsxGlobalKey<Vector2> MonitorPixelSize = Float2(GlobalParamId.MonitorPixelSize);
    public static readonly HlsxGlobalKey<Vector2> MouseHostPosition = Float2(GlobalParamId.MouseHostPosition);
    public static readonly HlsxGlobalKey<Vector2> MouseHostUV = Float2(GlobalParamId.MouseHostUV);
    public static readonly HlsxGlobalKey<Vector2> MouseMonitorPosition = Float2(GlobalParamId.MouseMonitorPosition);
    public static readonly HlsxGlobalKey<Vector2> MouseMonitorUV = Float2(GlobalParamId.MouseMonitorUV);
    public static readonly HlsxGlobalKey<float> RandomG = Float(GlobalParamId.RandomG);
    public static readonly HlsxGlobalKey<uint> AudioAvailable = UInt(GlobalParamId.AudioAvailable);
    public static readonly HlsxGlobalKey<float> AudioVolume = Float(GlobalParamId.AudioVolume);
    public static readonly HlsxGlobalKey<float> AudioMaxVolume = Float(GlobalParamId.AudioMaxVolume);
    public static readonly HlsxGlobalKey<uint> AudioMuted = UInt(GlobalParamId.AudioMuted);
    public static readonly HlsxGlobalKey<float> AudioRms = Float(GlobalParamId.AudioRms);
    public static readonly HlsxGlobalKey<float> AudioPeak = Float(GlobalParamId.AudioPeak);
    public static readonly HlsxGlobalKey<float> AudioBass = Float(GlobalParamId.AudioBass);
    public static readonly HlsxGlobalKey<float> AudioMid = Float(GlobalParamId.AudioMid);
    public static readonly HlsxGlobalKey<float> AudioTreble = Float(GlobalParamId.AudioTreble);
    public static readonly HlsxGlobalKey<float> AudioSpectralCentroid = Float(GlobalParamId.AudioSpectralCentroid);
    public static readonly HlsxGlobalKey<float> AudioSpectralCentroidHz = Float(GlobalParamId.AudioSpectralCentroidHz);
    public static readonly HlsxGlobalKey<float> AudioFlux = Float(GlobalParamId.AudioFlux);
    public static readonly HlsxGlobalKey<uint> AudioSampleRate = UInt(GlobalParamId.AudioSampleRate);
    public static readonly HlsxGlobalKey<uint> AudioBinCount = UInt(GlobalParamId.AudioBinCount);
    public static readonly HlsxGlobalKey<float> AudioNyquist = Float(GlobalParamId.AudioNyquist);
    public static readonly HlsxGlobalKey<float> AudioOnset = Float(GlobalParamId.AudioOnset);
    public static readonly HlsxGlobalKey<float> AudioBeat = Float(GlobalParamId.AudioBeat);
    public static readonly HlsxGlobalKey<float> AudioBeatPhase = Float(GlobalParamId.AudioBeatPhase);
    public static readonly HlsxGlobalKey<float> AudioBpm = Float(GlobalParamId.AudioBpm);
    public static readonly HlsxGlobalKey<float> AudioBeatConfidence = Float(GlobalParamId.AudioBeatConfidence);
    public static readonly HlsxGlobalKey<float> AudioLeftRms = Float(GlobalParamId.AudioLeftRms);
    public static readonly HlsxGlobalKey<float> AudioRightRms = Float(GlobalParamId.AudioRightRms);
    public static readonly HlsxGlobalKey<float> AudioLeftPeak = Float(GlobalParamId.AudioLeftPeak);
    public static readonly HlsxGlobalKey<float> AudioRightPeak = Float(GlobalParamId.AudioRightPeak);
    public static readonly HlsxGlobalKey<float> AudioBalance = Float(GlobalParamId.AudioBalance);
    public static readonly HlsxGlobalKey<uint> AudioChannelCount = UInt(GlobalParamId.AudioChannelCount);
    public static readonly HlsxGlobalKey<float> AudioVisualGain = Float(GlobalParamId.AudioVisualGain);
    public static readonly HlsxGlobalKey<float> Cpu = Float(GlobalParamId.Cpu);
    public static readonly HlsxGlobalKey<uint> CpuSocketCount = UInt(GlobalParamId.CpuSocketCount);
    public static readonly HlsxGlobalKey<uint> CpuCoreCount = UInt(GlobalParamId.CpuCoreCount);
    public static readonly HlsxGlobalKey<uint> CpuVirtualCoreCount = UInt(GlobalParamId.CpuVirtualCoreCount);
    public static readonly HlsxGlobalKey<float> Gpu = Float(GlobalParamId.Gpu);
    public static readonly HlsxGlobalKey<float> Ram = Float(GlobalParamId.Ram);
    public static readonly HlsxGlobalKey<float> Vram = Float(GlobalParamId.Vram);
    public static readonly HlsxGlobalKey<float> CpuSelf = Float(GlobalParamId.CpuSelf);
    public static readonly HlsxGlobalKey<float> GpuSelf = Float(GlobalParamId.GpuSelf);
    public static readonly HlsxGlobalKey<float> RamSelf = Float(GlobalParamId.RamSelf);
    public static readonly HlsxGlobalKey<float> VramSelf = Float(GlobalParamId.VramSelf);
    public static readonly HlsxGlobalKey<float> VramShared = Float(GlobalParamId.VramShared);
    public static readonly HlsxGlobalKey<float> VramSelfShared = Float(GlobalParamId.VramSelfShared);
    public static readonly HlsxGlobalKey<float> GpuGraphics = Float(GlobalParamId.GpuGraphics);
    public static readonly HlsxGlobalKey<float> GpuCompute = Float(GlobalParamId.GpuCompute);
    public static readonly HlsxGlobalKey<float> GpuCopy = Float(GlobalParamId.GpuCopy);
    public static readonly HlsxGlobalKey<float> GpuVideoDecode = Float(GlobalParamId.GpuVideoDecode);
    public static readonly HlsxGlobalKey<float> GpuVideoEncode = Float(GlobalParamId.GpuVideoEncode);
    public static readonly HlsxGlobalKey<float> GpuVideoProcessing = Float(GlobalParamId.GpuVideoProcessing);
    public static readonly HlsxGlobalKey<float> RamCommit = Float(GlobalParamId.RamCommit);
    public static readonly HlsxGlobalKey<float> RamCommitPeak = Float(GlobalParamId.RamCommitPeak);
    public static readonly HlsxGlobalKey<uint> RamSlotCount = UInt(GlobalParamId.RamSlotCount);
    public static readonly HlsxGlobalKey<uint> RamPopulatedSlotCount = UInt(GlobalParamId.RamPopulatedSlotCount);
    public static readonly HlsxGlobalKey<float> GpuPower = Float(GlobalParamId.GpuPower);
    public static readonly HlsxGlobalKey<float> GpuPowerWatts = Float(GlobalParamId.GpuPowerWatts);
    public static readonly HlsxGlobalKey<float> GpuFan = Float(GlobalParamId.GpuFan);
    public static readonly HlsxGlobalKey<float> GpuFanRpm = Float(GlobalParamId.GpuFanRpm);
    public static readonly HlsxGlobalKey<float> RamTotalMegabytes = Float(GlobalParamId.RamTotalMegabytes);
    public static readonly HlsxGlobalKey<float> RamTotalGigabytes = Float(GlobalParamId.RamTotalGigabytes);
    public static readonly HlsxGlobalKey<float> RamUsedMegabytes = Float(GlobalParamId.RamUsedMegabytes);
    public static readonly HlsxGlobalKey<float> RamUsedGigabytes = Float(GlobalParamId.RamUsedGigabytes);
    public static readonly HlsxGlobalKey<float> RamAvailableMegabytes = Float(GlobalParamId.RamAvailableMegabytes);
    public static readonly HlsxGlobalKey<float> RamAvailableGigabytes = Float(GlobalParamId.RamAvailableGigabytes);
    public static readonly HlsxGlobalKey<float> RamSelfMegabytes = Float(GlobalParamId.RamSelfMegabytes);
    public static readonly HlsxGlobalKey<float> RamSelfGigabytes = Float(GlobalParamId.RamSelfGigabytes);
    public static readonly HlsxGlobalKey<float> RamCommitMegabytes = Float(GlobalParamId.RamCommitMegabytes);
    public static readonly HlsxGlobalKey<float> RamCommitGigabytes = Float(GlobalParamId.RamCommitGigabytes);
    public static readonly HlsxGlobalKey<float> RamCommitPeakMegabytes = Float(GlobalParamId.RamCommitPeakMegabytes);
    public static readonly HlsxGlobalKey<float> RamCommitPeakGigabytes = Float(GlobalParamId.RamCommitPeakGigabytes);
    public static readonly HlsxGlobalKey<float> RamCommitLimitMegabytes = Float(GlobalParamId.RamCommitLimitMegabytes);
    public static readonly HlsxGlobalKey<float> RamCommitLimitGigabytes = Float(GlobalParamId.RamCommitLimitGigabytes);
    public static readonly HlsxGlobalKey<float> VramBudgetMegabytes = Float(GlobalParamId.VramBudgetMegabytes);
    public static readonly HlsxGlobalKey<float> VramBudgetGigabytes = Float(GlobalParamId.VramBudgetGigabytes);
    public static readonly HlsxGlobalKey<float> VramUsedMegabytes = Float(GlobalParamId.VramUsedMegabytes);
    public static readonly HlsxGlobalKey<float> VramUsedGigabytes = Float(GlobalParamId.VramUsedGigabytes);
    public static readonly HlsxGlobalKey<float> VramSharedMegabytes = Float(GlobalParamId.VramSharedMegabytes);
    public static readonly HlsxGlobalKey<float> VramSharedGigabytes = Float(GlobalParamId.VramSharedGigabytes);
    public static readonly HlsxGlobalKey<float> VramSelfMegabytes = Float(GlobalParamId.VramSelfMegabytes);
    public static readonly HlsxGlobalKey<float> VramSelfGigabytes = Float(GlobalParamId.VramSelfGigabytes);
    public static readonly HlsxGlobalKey<float> VramSelfSharedMegabytes = Float(GlobalParamId.VramSelfSharedMegabytes);
    public static readonly HlsxGlobalKey<float> VramSelfSharedGigabytes = Float(GlobalParamId.VramSelfSharedGigabytes);
    public static readonly HlsxGlobalKey<float> NetUpBytesPerSecond = Float(GlobalParamId.NetUpBytesPerSecond);
    public static readonly HlsxGlobalKey<float> NetDownBytesPerSecond = Float(GlobalParamId.NetDownBytesPerSecond);
    public static readonly HlsxGlobalKey<float> NetUpMegabitsPerSecond = Float(GlobalParamId.NetUpMegabitsPerSecond);
    public static readonly HlsxGlobalKey<float> NetDownMegabitsPerSecond = Float(GlobalParamId.NetDownMegabitsPerSecond);
    public static readonly HlsxGlobalKey<float> Battery = Float(GlobalParamId.Battery);
    public static readonly HlsxGlobalKey<uint> Charging = UInt(GlobalParamId.Charging);
    public static readonly HlsxGlobalKey<float> NetUp = Float(GlobalParamId.NetUp);
    public static readonly HlsxGlobalKey<float> NetDown = Float(GlobalParamId.NetDown);
    public static readonly HlsxGlobalKey<uint> HasCpu = UInt(GlobalParamId.HasCpu);
    public static readonly HlsxGlobalKey<uint> HasGpu = UInt(GlobalParamId.HasGpu);
    public static readonly HlsxGlobalKey<uint> HasRam = UInt(GlobalParamId.HasRam);
    public static readonly HlsxGlobalKey<uint> HasVram = UInt(GlobalParamId.HasVram);
    public static readonly HlsxGlobalKey<uint> HasBattery = UInt(GlobalParamId.HasBattery);
    public static readonly HlsxGlobalKey<uint> HasNet = UInt(GlobalParamId.HasNet);
    public static readonly HlsxGlobalKey<uint> CpuHogCount = UInt(GlobalParamId.CpuHogCount);
    public static readonly HlsxGlobalKey<float> CpuHogTotalUsage = Float(GlobalParamId.CpuHogTotalUsage);
    public static readonly HlsxGlobalKey<float> CpuHogOtherUsage = Float(GlobalParamId.CpuHogOtherUsage);
    public static readonly HlsxGlobalKey<uint> RamHogCount = UInt(GlobalParamId.RamHogCount);
    public static readonly HlsxGlobalKey<float> RamHogTotalUsage = Float(GlobalParamId.RamHogTotalUsage);
    public static readonly HlsxGlobalKey<float> RamHogOtherUsage = Float(GlobalParamId.RamHogOtherUsage);
    public static readonly HlsxGlobalKey<uint> GpuHogCount = UInt(GlobalParamId.GpuHogCount);
    public static readonly HlsxGlobalKey<float> GpuHogTotalUsage = Float(GlobalParamId.GpuHogTotalUsage);
    public static readonly HlsxGlobalKey<float> GpuHogOtherUsage = Float(GlobalParamId.GpuHogOtherUsage);
    public static readonly HlsxGlobalKey<uint> VramHogCount = UInt(GlobalParamId.VramHogCount);
    public static readonly HlsxGlobalKey<float> VramHogTotalUsage = Float(GlobalParamId.VramHogTotalUsage);
    public static readonly HlsxGlobalKey<float> VramHogOtherUsage = Float(GlobalParamId.VramHogOtherUsage);
    public static readonly HlsxGlobalKey<uint> RamInstalledSlotMask = UInt(GlobalParamId.RamInstalledSlotMask);
    public static readonly HlsxGlobalKey<uint> GpuHeatAvailable = UInt(GlobalParamId.GpuHeatAvailable);
    public static readonly HlsxGlobalKey<float> GpuHeat = Float(GlobalParamId.GpuHeat);
    static HlsxGlobalKey<float> Float(GlobalParamId id) => Create<float>(id, C.Types.Float);
    static HlsxGlobalKey<uint> UInt(GlobalParamId id) => Create<uint>(id, C.Types.UInt);
    static HlsxGlobalKey<Vector2> Float2(GlobalParamId id) => Create<Vector2>(id, C.Types.Float2);
    static HlsxGlobalKey<T> Create<T>(GlobalParamId id, string expectedHlslType) where T : struct
    {
        if(!ShaderGlobalParamRegistry.TryGetSpec(id, out GlobalParamSpec spec))
            throw new InvalidOperationException($"Global key '{id}' is not registered.");
        if(!string.Equals(spec.HlslType, expectedHlslType, StringComparison.Ordinal))
            throw new InvalidOperationException($"Global key '{id}' is registered as '{spec.HlslType}', not '{expectedHlslType}'.");
        return new HlsxGlobalKey<T>(id);
    }
}
