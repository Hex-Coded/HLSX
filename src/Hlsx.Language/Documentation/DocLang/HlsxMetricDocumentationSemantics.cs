using Hlsx.Language.AutoParams;
namespace Hlsx.Language.Documentation;
public static class HlsxMetricDocumentationSemantics
{
    public static HlsxDocumentation Resolve(GlobalParamSpec spec, HlsxDocumentation? documentation)
    {
        documentation ??= HlsxDocumentation.Empty;
        documentation = ApplyMetricSummary(spec, ApplyAudioSummary(spec, documentation));
        return spec.ValueDomain switch
        {
            HlsxValueDomain.Normalized => WithMetadata(documentation, HlsxValueUnit.Normalized, string.IsNullOrWhiteSpace(documentation.Range) ? "normally 0 to 1" : documentation.Range),
            HlsxValueDomain.Boolean => WithMetadata(documentation, HlsxValueUnit.Boolean, "0 or 1"),
            HlsxValueDomain.Availability => AvailabilityDocumentation(spec, documentation),
            HlsxValueDomain.Identifier => IdentifierDocumentation(documentation),
            HlsxValueDomain.Count => CountDocumentation(spec, documentation),
            HlsxValueDomain.BitMask => BitMaskDocumentation(documentation),
            HlsxValueDomain.Frequency => FrequencyDocumentation(spec, documentation),
            HlsxValueDomain.Tempo => TempoDocumentation(documentation),
            HlsxValueDomain.Megabytes => MeasurementDocumentation(documentation, HlsxValueUnit.Megabytes, "0 MB or greater"),
            HlsxValueDomain.Gigabytes => MeasurementDocumentation(documentation, HlsxValueUnit.Gigabytes, "0 GB or greater"),
            HlsxValueDomain.BytesPerSecond => MeasurementDocumentation(documentation, HlsxValueUnit.BytesPerSecond, "-1 when unavailable; otherwise 0 or greater"),
            HlsxValueDomain.MegabitsPerSecond => MeasurementDocumentation(documentation, HlsxValueUnit.MegabitsPerSecond, "-1 when unavailable; otherwise 0 or greater"),
            HlsxValueDomain.Watts => MeasurementDocumentation(documentation, HlsxValueUnit.Watts, "-1 when unavailable; otherwise 0 or greater"),
            HlsxValueDomain.RevolutionsPerMinute => MeasurementDocumentation(documentation, HlsxValueUnit.RevolutionsPerMinute, "-1 when unavailable; otherwise 0 or greater"),
            _ => documentation
        };
    }
    static HlsxDocumentation ApplyMetricSummary(GlobalParamSpec spec, HlsxDocumentation documentation)
    {
        string summary = spec.Id switch
        {
            GlobalParamId.CpuHogTotalUsage => "Combined normalized CPU usage across all processes admitted by the runtime inclusion policy before threshold and count filtering.",
            GlobalParamId.CpuHogOtherUsage => "Combined normalized CPU usage from eligible processes not represented by the uploaded hog entries.",
            GlobalParamId.RamHogTotalUsage => "Combined normalized RAM usage across all processes admitted by the runtime inclusion policy before threshold and count filtering.",
            GlobalParamId.RamHogOtherUsage => "Combined normalized RAM usage from eligible processes not represented by the uploaded hog entries.",
            GlobalParamId.GpuHogTotalUsage => "Combined normalized GPU usage across all processes admitted by the runtime inclusion policy before threshold and count filtering.",
            GlobalParamId.GpuHogOtherUsage => "Combined normalized GPU usage from eligible processes not represented by the uploaded hog entries.",
            GlobalParamId.VramHogTotalUsage => "Combined normalized VRAM usage across all processes admitted by the runtime inclusion policy before threshold and count filtering.",
            GlobalParamId.VramHogOtherUsage => "Combined normalized VRAM usage from eligible processes not represented by the uploaded hog entries.",
            GlobalParamId.RamTotalMegabytes or GlobalParamId.RamTotalGigabytes => "Total physical RAM capacity.",
            GlobalParamId.RamUsedMegabytes or GlobalParamId.RamUsedGigabytes => "Physical RAM currently in use.",
            GlobalParamId.RamAvailableMegabytes or GlobalParamId.RamAvailableGigabytes => "Physical RAM currently available.",
            GlobalParamId.RamSelfMegabytes or GlobalParamId.RamSelfGigabytes => "Physical RAM attributed to the current process.",
            GlobalParamId.RamCommitMegabytes or GlobalParamId.RamCommitGigabytes => "Current committed-memory usage.",
            GlobalParamId.RamCommitPeakMegabytes or GlobalParamId.RamCommitPeakGigabytes => "Peak committed-memory usage.",
            GlobalParamId.RamCommitLimitMegabytes or GlobalParamId.RamCommitLimitGigabytes => "Current system commit limit.",
            GlobalParamId.VramBudgetMegabytes or GlobalParamId.VramBudgetGigabytes => "Current local-video-memory budget reported by the active adapter.",
            GlobalParamId.VramUsedMegabytes or GlobalParamId.VramUsedGigabytes => "Local video memory currently in use.",
            GlobalParamId.VramSharedMegabytes or GlobalParamId.VramSharedGigabytes => "Shared system memory currently used for graphics.",
            GlobalParamId.VramSelfMegabytes or GlobalParamId.VramSelfGigabytes => "Local video memory attributed to the current process.",
            GlobalParamId.VramSelfSharedMegabytes or GlobalParamId.VramSelfSharedGigabytes => "Shared graphics memory attributed to the current process.",
            GlobalParamId.GpuPowerWatts => "Current GPU power draw reported by the active provider.",
            GlobalParamId.GpuFanRpm => "Current GPU fan speed reported by the active provider.",
            GlobalParamId.NetUpBytesPerSecond => "Current network upload throughput in bytes per second.",
            GlobalParamId.NetDownBytesPerSecond => "Current network download throughput in bytes per second.",
            GlobalParamId.NetUpMegabitsPerSecond => "Current network upload throughput in megabits per second.",
            GlobalParamId.NetDownMegabitsPerSecond => "Current network download throughput in megabits per second.",
            _ => documentation.Summary
        };
        return string.Equals(summary, documentation.Summary, StringComparison.Ordinal) ? documentation : new HlsxDocumentation(summary, documentation.Unit, documentation.Cadence, documentation.Range, documentation.Facts, documentation.Quirks, documentation.Example);
    }
    static HlsxDocumentation ApplyAudioSummary(GlobalParamSpec spec, HlsxDocumentation documentation)
    {
        string summary = AudioSummary(spec.Id) ?? documentation.Summary;
        return string.Equals(summary, documentation.Summary, StringComparison.Ordinal) ? documentation : new HlsxDocumentation(summary, documentation.Unit, documentation.Cadence, documentation.Range, documentation.Facts, documentation.Quirks, documentation.Example);
    }
    internal static string? AudioSummary(GlobalParamId id)
    {
        return id switch
        {
            GlobalParamId.AudioVolume => "Current smoothed system-output loudness after master-volume and mute are applied.",
            GlobalParamId.AudioMaxVolume => "Current Windows master output-volume setting, normalized from 0 to 1.",
            GlobalParamId.AudioMuted => "Current Windows master output mute state.",
            GlobalParamId.AudioBass => "Current normalized spectrum energy from 20 through 250 Hz.",
            GlobalParamId.AudioMid => "Current normalized spectrum energy from 250 through 4000 Hz.",
            GlobalParamId.AudioTreble => "Current normalized spectrum energy from 4000 Hz through Audio.Nyquist.",
            GlobalParamId.AudioOnset => "Strength of the most recent detected spectral onset.",
            GlobalParamId.AudioBeat => "Short normalized pulse emitted for a detected musical beat.",
            GlobalParamId.AudioBeatPhase => "Estimated progress from the most recent beat toward the next beat.",
            GlobalParamId.AudioBpm => "Estimated musical tempo of the live audio source.",
            GlobalParamId.AudioBeatConfidence => "Confidence in the current beat and tempo estimate.",
            GlobalParamId.AudioLeftRms => "Root-mean-square energy of the analyzed left channel.",
            GlobalParamId.AudioRightRms => "Root-mean-square energy of the analyzed right channel.",
            GlobalParamId.AudioLeftPeak => "Strongest recent absolute sample in the analyzed left channel.",
            GlobalParamId.AudioRightPeak => "Strongest recent absolute sample in the analyzed right channel.",
            GlobalParamId.AudioBalance => "Relative stereo energy balance where -1 is left, 0 is centered, and 1 is right.",
            GlobalParamId.AudioChannelCount => "Number of source channels represented by the live audio analysis.",
            _ => null
        };
    }
    static HlsxDocumentation AvailabilityDocumentation(GlobalParamSpec spec, HlsxDocumentation documentation)
    {
        List<HlsxDocumentationFact> facts = [];
        for(int i = 0; i < documentation.Facts.Count; i++)
        {
            HlsxDocumentationFact fact = documentation.Facts[i];
            if(!string.Equals(fact.Label, "Availability", StringComparison.Ordinal))
                facts.Add(fact);
        }
        string summary = spec.Id switch
        {
            GlobalParamId.AudioAvailable => "Whether live system-output audio analysis is active and producing fresh spectrum data.",
            GlobalParamId.GpuHeatAvailable => "Whether normalized GPU heat telemetry is available from the active provider.",
            _ => "Whether this metric family is available from the active provider."
        };
        return new HlsxDocumentation(summary, HlsxValueUnit.Boolean, documentation.Cadence == HlsxUpdateCadence.Unspecified ? HlsxUpdateCadence.PerFrame : documentation.Cadence, "0 or 1", facts, documentation.Quirks, documentation.Example);
    }
    static HlsxDocumentation IdentifierDocumentation(HlsxDocumentation documentation)
    {
        return new HlsxDocumentation("Windows process identifier for this ranked hog entry.", HlsxValueUnit.ProcessId, documentation.Cadence == HlsxUpdateCadence.Unspecified ? HlsxUpdateCadence.PerFrame : documentation.Cadence, "0 when empty; otherwise a process ID", documentation.Facts, documentation.Quirks, documentation.Example);
    }
    static HlsxDocumentation CountDocumentation(GlobalParamSpec spec, HlsxDocumentation documentation)
    {
        string summary = spec.Id switch
        {
            GlobalParamId.CpuSocketCount => "Number of populated physical CPU sockets.",
            GlobalParamId.CpuCoreCount => "Number of physical CPU cores.",
            GlobalParamId.CpuVirtualCoreCount => "Number of logical processors available through Metrics.Cpu.Cores.Usage(index), up to 1024.",
            GlobalParamId.RamSlotCount => "Number of firmware-reported memory slots exposed to the shader, up to 32.",
            GlobalParamId.RamPopulatedSlotCount => "Number of installed physical memory devices detected, up to 32.",
            GlobalParamId.AudioBinCount => "Number of usable bins in the live spectrum texture.",
            GlobalParamId.AudioChannelCount => "Number of source channels represented by the live audio analysis.",
            GlobalParamId.CpuHogCount => "Number of CPU process-hog entries currently uploaded, up to 128.",
            GlobalParamId.RamHogCount => "Number of RAM process-hog entries currently uploaded, up to 128.",
            GlobalParamId.GpuHogCount => "Number of GPU process-hog entries currently uploaded, up to 128.",
            GlobalParamId.VramHogCount => "Number of VRAM process-hog entries currently uploaded, up to 128.",
            _ => documentation.Summary
        };
        return new HlsxDocumentation(summary, HlsxValueUnit.Count, documentation.Cadence == HlsxUpdateCadence.Unspecified ? HlsxUpdateCadence.PerFrame : documentation.Cadence, "0 or greater", documentation.Facts, documentation.Quirks, documentation.Example);
    }
    static HlsxDocumentation BitMaskDocumentation(HlsxDocumentation documentation)
    {
        List<HlsxDocumentationQuirk> quirks = new(documentation.Quirks.Count + 1);
        for(int i = 0; i < documentation.Quirks.Count; i++)
            quirks.Add(documentation.Quirks[i]);
        quirks.Add(new HlsxDocumentationQuirk(
            "binary flags",
            new[]
            {
                new HlsxDocumentationCase("bit N = 1", "Memory slot N is reported as populated.", HlsxDocumentationTone.Positive),
                new HlsxDocumentationCase("bit N = 0", "Memory slot N is empty or its position is unknown.", HlsxDocumentationTone.Neutral)
            },
            "The Environment panel and values printout append a binary representation. Bit 0 is the rightmost digit."));
        return new HlsxDocumentation("Bit mask whose bit N represents memory slot N.", HlsxValueUnit.None, HlsxUpdateCadence.Stable, "32-bit unsigned mask", documentation.Facts, quirks, string.IsNullOrWhiteSpace(documentation.Example) ? "uint installed = (Metrics.Ram.Slots.InstalledSlotMask >> slotIndex) & 1u;" : documentation.Example);
    }
    static HlsxDocumentation FrequencyDocumentation(GlobalParamSpec spec, HlsxDocumentation documentation)
    {
        string summary = spec.Id switch
        {
            GlobalParamId.AudioSampleRate => "Current audio-analysis sample rate in hertz.",
            GlobalParamId.AudioNyquist => "Highest representable analyzed frequency, equal to half of Audio.SampleRate.",
            _ => documentation.Summary
        };
        return new HlsxDocumentation(summary, HlsxValueUnit.Hertz, documentation.Cadence == HlsxUpdateCadence.Unspecified ? HlsxUpdateCadence.PerFrame : documentation.Cadence, "0 Hz or greater", documentation.Facts, documentation.Quirks, documentation.Example);
    }
    static HlsxDocumentation TempoDocumentation(HlsxDocumentation documentation)
    {
        string summary = string.IsNullOrWhiteSpace(documentation.Summary) ? "Estimated musical tempo of the live audio source." : documentation.Summary;
        return new HlsxDocumentation(summary, HlsxValueUnit.BeatsPerMinute, documentation.Cadence == HlsxUpdateCadence.Unspecified ? HlsxUpdateCadence.PerFrame : documentation.Cadence, "0 BPM when unavailable; otherwise positive", documentation.Facts, documentation.Quirks, documentation.Example);
    }
    static HlsxDocumentation MeasurementDocumentation(HlsxDocumentation documentation, HlsxValueUnit unit, string range)
    {
        HlsxUpdateCadence cadence = documentation.Cadence == HlsxUpdateCadence.Unspecified ? HlsxUpdateCadence.PerFrame : documentation.Cadence;
        return new HlsxDocumentation(documentation.Summary, unit, cadence, range, documentation.Facts, documentation.Quirks, documentation.Example);
    }
    static HlsxDocumentation WithMetadata(HlsxDocumentation documentation, HlsxValueUnit unit, string range)
    {
        if(documentation.Unit == unit && string.Equals(documentation.Range, range, StringComparison.Ordinal))
            return documentation;
        return new HlsxDocumentation(documentation.Summary, unit, documentation.Cadence, range, documentation.Facts, documentation.Quirks, documentation.Example);
    }
}
