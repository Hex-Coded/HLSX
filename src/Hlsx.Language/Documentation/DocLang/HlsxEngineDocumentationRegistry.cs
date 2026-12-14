using System.Collections.Generic;
using Hlsx.Language.AutoParams;
using Hlsx.Language.StandardLibrary;
namespace Hlsx.Language.Documentation;
public static class HlsxEngineDocumentationRegistry
{
    static readonly IReadOnlyDictionary<GlobalParamId, HlsxDocumentation> GlobalDocumentation = BuildGlobalDocumentation();
    static readonly IReadOnlyDictionary<DrawParamId, HlsxDocumentation> DrawDocumentation = BuildDrawDocumentation();
    public static HlsxDocumentation Get(GlobalParamSpec spec)
    {
        if(GlobalDocumentation.TryGetValue(spec.Id, out HlsxDocumentation? documentation))
            return documentation;
        return HlsxMetricDocumentationSemantics.Resolve(spec, BuildMetricDocumentation(spec));
    }
    public static HlsxDocumentation Get(DrawParamSpec spec)
    {
        if(DrawDocumentation.TryGetValue(spec.Id, out HlsxDocumentation? documentation))
            return documentation;
        return new HlsxDocumentation("Engine-provided draw value.", cadence: spec.IsLive ? HlsxUpdateCadence.PerWidget : HlsxUpdateCadence.PerDraw);
    }
    public static HlsxDocumentation Get(HlsxStandardLibrarySymbol symbol)
    {
        if(symbol == null)
            return HlsxDocumentation.Empty;
        return symbol.Documentation;
    }
    static IReadOnlyDictionary<GlobalParamId, HlsxDocumentation> BuildGlobalDocumentation()
    {
        Dictionary<GlobalParamId, HlsxDocumentation> docs = [];
        docs[GlobalParamId.Time] = D("Elapsed time since the runtime started.", HlsxValueUnit.Seconds, HlsxUpdateCadence.PerFrame, "0 or greater", example: "float pulse = 0.5 + 0.5 * sin(Time);");
        docs[GlobalParamId.Dt] = D("Elapsed time since the previous rendered frame.", HlsxValueUnit.Seconds, HlsxUpdateCadence.PerFrame, "0 or greater");
        docs[GlobalParamId.Frame] = D("Current rendered-frame counter.", HlsxValueUnit.Frames, HlsxUpdateCadence.PerFrame, "0 or greater");
        docs[GlobalParamId.Fps] = D("Current rendered frames per second.", HlsxValueUnit.FramesPerSecond, HlsxUpdateCadence.PerFrame, "0 or greater");
        docs[GlobalParamId.DateYear] = D("Current local calendar year.", HlsxValueUnit.Index, HlsxUpdateCadence.PerFrame, "1 or greater");
        docs[GlobalParamId.DateMonth] = D("Current local calendar month.", HlsxValueUnit.Index, HlsxUpdateCadence.PerFrame, "1 to 12", facts: [new("Indexing", "January = 1; December = 12", HlsxDocumentationTone.Info)]);
        docs[GlobalParamId.DateDay] = D("Current local day of the month.", HlsxValueUnit.Index, HlsxUpdateCadence.PerFrame, "1 to 31");
        docs[GlobalParamId.DateDayOfWeek] = D("Current local day of the week.", HlsxValueUnit.Index, HlsxUpdateCadence.PerFrame, "0 to 6", facts: [new("Indexing", "Sunday = 0; Saturday = 6", HlsxDocumentationTone.Info)]);
        docs[GlobalParamId.DateDayOfYear] = D("Current local ordinal day of the year.", HlsxValueUnit.Index, HlsxUpdateCadence.PerFrame, "1 to 365, or 366 in a leap year");
        docs[GlobalParamId.DateHour] = D("Current local hour on a 24-hour clock.", HlsxValueUnit.Index, HlsxUpdateCadence.PerFrame, "0 to 23");
        docs[GlobalParamId.DateMinute] = D("Current local minute.", HlsxValueUnit.Index, HlsxUpdateCadence.PerFrame, "0 to 59");
        docs[GlobalParamId.DateSecond] = D("Current local whole second.", HlsxValueUnit.Index, HlsxUpdateCadence.PerFrame, "0 to 59");
        docs[GlobalParamId.DateMillisecond] = D("Current local millisecond within the second.", HlsxValueUnit.Index, HlsxUpdateCadence.PerFrame, "0 to 999");
        docs[GlobalParamId.DateDaysInMonth] = D("Number of days in the current local calendar month.", HlsxValueUnit.Count, HlsxUpdateCadence.PerFrame, "28 to 31");
        docs[GlobalParamId.DateIsLeapYear] = BooleanDocumentation("Whether the current local calendar year is a leap year.", HlsxUpdateCadence.PerFrame);
        docs[GlobalParamId.DateMinuteProgress] = D("Normalized progress through the current local minute, including milliseconds.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 inclusive to 1 exclusive");
        docs[GlobalParamId.DateHourProgress] = D("Normalized progress through the current local hour.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 inclusive to 1 exclusive");
        docs[GlobalParamId.DateDayProgress] = D("Normalized progress through the current local day.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 inclusive to 1 exclusive");
        docs[GlobalParamId.DateWeekProgress] = D("Normalized progress through the current local Sunday-to-Saturday week.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 inclusive to 1 exclusive", facts: [new("Week start", "Sunday at local midnight", HlsxDocumentationTone.Info)]);
        docs[GlobalParamId.DateMonthProgress] = D("Normalized progress through the current local calendar month.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 inclusive to 1 exclusive");
        docs[GlobalParamId.DateYearProgress] = D("Normalized progress through the current local calendar year.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 inclusive to 1 exclusive");
        docs[GlobalParamId.HostPosition] = D("Host client-area origin in desktop coordinates.", HlsxValueUnit.Pixels, HlsxUpdateCadence.PerFrame, facts: Components("x = left", "y = top"));
        docs[GlobalParamId.HostSize] = D("Host client-area size.", HlsxValueUnit.Pixels, HlsxUpdateCadence.PerFrame, "positive while the host is drawable", Components("x = width", "y = height"));
        docs[GlobalParamId.HostAspect] = D("Host width divided by host height.", HlsxValueUnit.Ratio, HlsxUpdateCadence.PerFrame, "0 or greater");
        docs[GlobalParamId.HostPixelSize] = D("Reciprocal host size.", HlsxValueUnit.InversePixels, HlsxUpdateCadence.PerFrame, facts: Components("x = 1 / width", "y = 1 / height"));
        docs[GlobalParamId.MonitorPosition] = D("Current monitor origin in desktop coordinates.", HlsxValueUnit.Pixels, HlsxUpdateCadence.PerFrame, facts: Components("x = left", "y = top"));
        docs[GlobalParamId.MonitorSize] = D("Current monitor size.", HlsxValueUnit.Pixels, HlsxUpdateCadence.PerFrame, "positive while a monitor is resolved", Components("x = width", "y = height"));
        docs[GlobalParamId.MonitorAspect] = D("Monitor width divided by monitor height.", HlsxValueUnit.Ratio, HlsxUpdateCadence.PerFrame, "0 or greater");
        docs[GlobalParamId.MonitorPixelSize] = D("Reciprocal monitor size.", HlsxValueUnit.InversePixels, HlsxUpdateCadence.PerFrame, facts: Components("x = 1 / width", "y = 1 / height"));
        docs[GlobalParamId.MouseHostPosition] = D("Mouse position relative to the host client area.", HlsxValueUnit.Pixels, HlsxUpdateCadence.PerFrame, facts: Components("x = horizontal", "y = vertical"));
        docs[GlobalParamId.MouseHostUV] = UnclampedUvDocumentation("Mouse position divided by Host.Size.", HlsxUpdateCadence.PerFrame);
        docs[GlobalParamId.MouseMonitorPosition] = D("Mouse position relative to the current monitor.", HlsxValueUnit.Pixels, HlsxUpdateCadence.PerFrame, facts: Components("x = horizontal", "y = vertical"));
        docs[GlobalParamId.MouseMonitorUV] = UnclampedUvDocumentation("Monitor-relative mouse position divided by Monitor.Size.", HlsxUpdateCadence.PerFrame);
        docs[GlobalParamId.AudioOnset] = AudioDocumentation(GlobalParamId.AudioOnset, HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 to 1", example: "float hit = Audio.Onset;");
        docs[GlobalParamId.AudioBeat] = AudioDocumentation(GlobalParamId.AudioBeat, HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 to 1", example: "float beatFlash = Audio.Beat;");
        docs[GlobalParamId.AudioBeatPhase] = AudioDocumentation(GlobalParamId.AudioBeatPhase, HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 inclusive to 1 exclusive");
        docs[GlobalParamId.AudioBpm] = AudioDocumentation(GlobalParamId.AudioBpm, HlsxValueUnit.BeatsPerMinute, HlsxUpdateCadence.PerFrame, "0 when unavailable; otherwise positive");
        docs[GlobalParamId.AudioBeatConfidence] = AudioDocumentation(GlobalParamId.AudioBeatConfidence, HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 to 1");
        docs[GlobalParamId.AudioLeftRms] = AudioDocumentation(GlobalParamId.AudioLeftRms, HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 to 1");
        docs[GlobalParamId.AudioRightRms] = AudioDocumentation(GlobalParamId.AudioRightRms, HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 to 1");
        docs[GlobalParamId.AudioLeftPeak] = AudioDocumentation(GlobalParamId.AudioLeftPeak, HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 to 1");
        docs[GlobalParamId.AudioRightPeak] = AudioDocumentation(GlobalParamId.AudioRightPeak, HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 to 1");
        docs[GlobalParamId.AudioBalance] = D("Relative stereo energy balance.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "-1 = left, 0 = centered, 1 = right");
        docs[GlobalParamId.AudioChannelCount] = AudioDocumentation(GlobalParamId.AudioChannelCount, HlsxValueUnit.Count, HlsxUpdateCadence.PerFrame, "0 when unavailable; otherwise 1 or greater");
        docs[GlobalParamId.GpuPower] = D("Normalized GPU power reading reported by the active provider.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "-1 when unavailable; otherwise 0 to 1");
        docs[GlobalParamId.GpuFan] = D("Normalized GPU fan-speed reading reported by the active provider.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "-1 when unavailable; otherwise 0 to 1");
        docs[GlobalParamId.RandomG] = D("Stable global random value for the current runtime session.", HlsxValueUnit.Normalized, HlsxUpdateCadence.Stable, "0 to 1");
        return docs;
    }
    static IReadOnlyDictionary<DrawParamId, HlsxDocumentation> BuildDrawDocumentation()
    {
        Dictionary<DrawParamId, HlsxDocumentation> docs = [];
        docs[DrawParamId.Resolution] = D("Current draw-region size.", HlsxValueUnit.Pixels, HlsxUpdateCadence.PerDraw, "positive while drawable", Components("x = width", "y = height"));
        docs[DrawParamId.SurfacePos] = D("Current draw-region origin in host coordinates.", HlsxValueUnit.Pixels, HlsxUpdateCadence.PerDraw, facts: Components("x = left", "y = top"));
        docs[DrawParamId.Aspect] = D("Current draw width divided by draw height.", HlsxValueUnit.Ratio, HlsxUpdateCadence.PerDraw, "0 or greater");
        docs[DrawParamId.PixelSize] = D("Reciprocal current draw size.", HlsxValueUnit.InversePixels, HlsxUpdateCadence.PerDraw, facts: Components("x = 1 / width", "y = 1 / height"));
        docs[DrawParamId.MousePosition] = D("Mouse position relative to the current draw region.", HlsxValueUnit.Pixels, HlsxUpdateCadence.PerWidget, facts: Components("x = horizontal", "y = vertical"));
        docs[DrawParamId.MouseUV] = UnclampedUvDocumentation("Mouse.Position divided by Size.", HlsxUpdateCadence.PerWidget);
        docs[DrawParamId.MouseDelta] = D("Mouse movement since the previous frame.", HlsxValueUnit.Pixels, HlsxUpdateCadence.PerWidget, facts: Components("x = horizontal", "y = vertical"));
        docs[DrawParamId.MouseDeltaUV] = D("Mouse.Delta divided by Size.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerWidget, facts: Components("x = horizontal", "y = vertical"));
        docs[DrawParamId.IsHovered] = BooleanDocumentation("Whether the widget is currently hovered.", HlsxUpdateCadence.PerWidget);
        docs[DrawParamId.IsPressed] = BooleanDocumentation("Whether the widget is currently pressed.", HlsxUpdateCadence.PerWidget);
        docs[DrawParamId.IsSelected] = BooleanDocumentation("Whether the widget is currently selected.", HlsxUpdateCadence.PerWidget);
        docs[DrawParamId.TimeHovered] = ActiveTimerDocumentation("Seconds continuously hovered.", "Not hovered", "Seconds continuously hovered");
        docs[DrawParamId.TimeUnhovered] = HistoryTimerDocumentation("Seconds continuously unhovered.", "No hover history", "Currently hovered", "Seconds continuously unhovered");
        docs[DrawParamId.TimePressed] = ActiveTimerDocumentation("Seconds continuously pressed.", "Not pressed", "Seconds continuously pressed");
        docs[DrawParamId.TimeUnpressed] = HistoryTimerDocumentation("Seconds continuously unpressed.", "No press history", "Currently pressed", "Seconds continuously unpressed");
        docs[DrawParamId.IsClicked] = new HlsxDocumentation(
            "Short pulse emitted after a click.",
            HlsxValueUnit.Boolean,
            HlsxUpdateCadence.InteractionPulse,
            "0 or 1",
            quirks:
            [
                new HlsxDocumentationQuirk("0 / 1 pulse", [ new("0.0", "No active click pulse", HlsxDocumentationTone.Neutral), new("1.0", "Click pulse active for about 0.18 seconds", HlsxDocumentationTone.Positive) ])
            ]);
        docs[DrawParamId.TimeSinceClick] = new HlsxDocumentation(
            "Seconds since the most recent click.",
            HlsxValueUnit.Seconds,
            HlsxUpdateCadence.PerWidget,
            "-1 or 0 and greater",
            quirks:
            [
                new HlsxDocumentationQuirk("-1 / +sec", [ new("-1.0", "Never clicked", HlsxDocumentationTone.Sentinel), new(">=0.0", "Seconds since the most recent click", HlsxDocumentationTone.Positive) ])
            ]);
        docs[DrawParamId.IsDragging] = BooleanDocumentation("Whether the active press has crossed the drag threshold.", HlsxUpdateCadence.PerWidget, [ new HlsxDocumentationFact("Threshold", "More than 0.5 pixels from DragStart", HlsxDocumentationTone.Info) ]);
        docs[DrawParamId.DragStart] = D("Press-start position relative to the current draw region.", HlsxValueUnit.Pixels, HlsxUpdateCadence.PerWidget, facts: Components("x = horizontal", "y = vertical"));
        docs[DrawParamId.DragDelta] = D("Current pointer displacement from DragStart.", HlsxValueUnit.Pixels, HlsxUpdateCadence.PerWidget, facts: Components("x = horizontal", "y = vertical"));
        docs[DrawParamId.ScrollDelta] = new HlsxDocumentation(
            "Recent scroll-wheel delta.",
            HlsxValueUnit.Unitless,
            HlsxUpdateCadence.InteractionPulse,
            "-4 to 4",
            quirks:
            [
                new HlsxDocumentationQuirk("clamped pulse", [ new("-4..4", "Accumulated and clamped scroll delta", HlsxDocumentationTone.Info), new("0.0", "Resets about 0.22 seconds after scrolling", HlsxDocumentationTone.Neutral) ])
            ]);
        docs[DrawParamId.IsFocused] = SmoothedBooleanDocumentation("Keyboard-focus state.");
        docs[DrawParamId.IsDisabled] = SmoothedBooleanDocumentation("Disabled-state amount.");
        docs[DrawParamId.ZIndex] = D("Current widget draw-order offset.", HlsxValueUnit.Index, HlsxUpdateCadence.PerDraw);
        docs[DrawParamId.ScrollOffset] = D("Owning scroll-container offset.", HlsxValueUnit.Pixels, HlsxUpdateCadence.PerDraw, facts: Components("x = horizontal", "y = vertical"));
        docs[DrawParamId.ViewportPos] = D("Owning scroll viewport origin in host coordinates.", HlsxValueUnit.Pixels, HlsxUpdateCadence.PerDraw, facts: Components("x = left", "y = top"));
        docs[DrawParamId.ViewportSize] = D("Owning scroll viewport size.", HlsxValueUnit.Pixels, HlsxUpdateCadence.PerDraw, facts: Components("x = width", "y = height"));
        docs[DrawParamId.IsClipped] = new HlsxDocumentation(
            "Whether the draw belongs to a scroll viewport.",
            HlsxValueUnit.Boolean,
            HlsxUpdateCadence.PerDraw,
            "0 or 1",
            quirks:
            [
                new HlsxDocumentationQuirk("viewport membership", [ new("0.0", "No owning scroll viewport", HlsxDocumentationTone.Neutral), new("1.0", "Rendered inside a scroll viewport", HlsxDocumentationTone.Info) ], "This does not mean every pixel is currently clipped.")
            ]);
        docs[DrawParamId.RandomW] = D("Stable random value assigned to the current widget.", HlsxValueUnit.Normalized, HlsxUpdateCadence.Stable, "0 to 1");
        return docs;
    }
    static HlsxDocumentation AudioDocumentation(GlobalParamId id, HlsxValueUnit unit, HlsxUpdateCadence cadence, string range, string? example = null)
    {
        string summary = HlsxMetricDocumentationSemantics.AudioSummary(id) ?? throw new InvalidOperationException($"No audio summary is registered for {id}.");
        return D(summary, unit, cadence, range, example: example);
    }
    static HlsxDocumentation BuildMetricDocumentation(GlobalParamSpec spec)
    {
        string path = spec.ShaderPath;
        string summary = MetricSummary(path);
        string availabilityPath = MetricAvailabilityPath(path);
        bool isAvailability = spec.ValueDomain == HlsxValueDomain.Availability;
        List<HlsxDocumentationFact> facts = [];
        if(!isAvailability && availabilityPath.Length > 0)
            facts.Add(new HlsxDocumentationFact("Availability", "Check " + availabilityPath + " before relying on this value.", HlsxDocumentationTone.Warning));
        return new HlsxDocumentation(summary, cadence: HlsxUpdateCadence.PerFrame, facts: facts);
    }
    static string MetricSummary(string path)
    {
        if(path.EndsWith("Available", StringComparison.Ordinal))
            return "Whether this metric is available from the active provider.";
        if(path.Contains(".Core", StringComparison.Ordinal))
            return "Normalized usage for the indicated logical CPU core.";
        if(path.Contains(".Heat", StringComparison.Ordinal))
            return "Normalized heat reading reported by the active metric provider.";
        if(path.Contains(".Hog", StringComparison.Ordinal))
            return "Normalized contribution of the indicated highest-usage process slot.";
        if(path.EndsWith(".Self", StringComparison.Ordinal))
            return "Normalized resource usage attributed to the current process.";
        if(path.EndsWith(".CommitPeak", StringComparison.Ordinal))
            return "Normalized peak committed-memory pressure.";
        if(path.EndsWith(".Commit", StringComparison.Ordinal))
            return "Normalized committed-memory pressure.";
        if(path.EndsWith(".Charging", StringComparison.Ordinal))
            return "Whether the system battery is charging.";
        if(path.EndsWith(".Level", StringComparison.Ordinal))
            return "Current normalized battery level.";
        if(path.EndsWith(".Up", StringComparison.Ordinal))
            return "Current normalized network upload activity.";
        if(path.EndsWith(".Down", StringComparison.Ordinal))
            return "Current normalized network download activity.";
        if(path.EndsWith(".Usage", StringComparison.Ordinal))
            return "Current normalized usage reported by the active metric provider.";
        return "Runtime system metric reported by the active metric provider.";
    }
    static string MetricAvailabilityPath(string path)
    {
        if(string.Equals(path, "Metrics.Gpu.HeatAvailable", StringComparison.Ordinal))
            return "";
        if(string.Equals(path, "Metrics.Gpu.Heat", StringComparison.Ordinal))
            return "Metrics.Gpu.HeatAvailable";
        if(path.StartsWith("Metrics.Cpu.", StringComparison.Ordinal))
            return "Metrics.Cpu.Available";
        if(path.StartsWith("Metrics.Gpu.", StringComparison.Ordinal))
            return "Metrics.Gpu.Available";
        if(path.StartsWith("Metrics.Ram.", StringComparison.Ordinal))
            return "Metrics.Ram.Available";
        if(path.StartsWith("Metrics.Vram.", StringComparison.Ordinal))
            return "Metrics.Vram.Available";
        if(path.StartsWith("Metrics.Battery.", StringComparison.Ordinal))
            return "Metrics.Battery.Available";
        if(path.StartsWith("Metrics.Net.", StringComparison.Ordinal))
            return "Metrics.Net.Available";
        return "";
    }
    static HlsxDocumentation UnclampedUvDocumentation(string summary, HlsxUpdateCadence cadence) => new(
        summary,
        HlsxValueUnit.Normalized,
        cadence,
        "unclamped",
        facts: Components("x = horizontal", "y = vertical"),
        quirks:
        [
            new HlsxDocumentationQuirk("may leave 0..1", [ new("0..1", "Pointer is inside the referenced region", HlsxDocumentationTone.Neutral), new("<0 or >1", "Pointer is outside the referenced region", HlsxDocumentationTone.Warning) ])
        ]);
    static HlsxDocumentation ActiveTimerDocumentation(string summary, string zeroMeaning, string positiveMeaning) => new(
        summary,
        HlsxValueUnit.Seconds,
        HlsxUpdateCadence.PerWidget,
        "0 or greater",
        quirks:
        [
            new HlsxDocumentationQuirk("0 / +sec", [ new("0.0", zeroMeaning, HlsxDocumentationTone.Neutral), new(">0.0", positiveMeaning, HlsxDocumentationTone.Positive) ])
        ]);
    static HlsxDocumentation HistoryTimerDocumentation(string summary, string sentinelMeaning, string zeroMeaning, string positiveMeaning) => new(
        summary,
        HlsxValueUnit.Seconds,
        HlsxUpdateCadence.PerWidget,
        "-1 or 0 and greater",
        quirks:
        [
            new HlsxDocumentationQuirk("-1 / 0 / +sec", [ new("-1.0", sentinelMeaning, HlsxDocumentationTone.Sentinel), new("0.0", zeroMeaning, HlsxDocumentationTone.Neutral), new(">0.0", positiveMeaning, HlsxDocumentationTone.Positive) ])
        ]);
    static HlsxDocumentation BooleanDocumentation(string summary, HlsxUpdateCadence cadence, IEnumerable<HlsxDocumentationFact>? facts = null) => D(summary, HlsxValueUnit.Boolean, cadence, "0 or 1", facts);
    static HlsxDocumentation SmoothedBooleanDocumentation(string summary) => new(
        summary,
        HlsxValueUnit.Normalized,
        HlsxUpdateCadence.PerWidget,
        "0 to 1",
        quirks:
        [
            new HlsxDocumentationQuirk("smoothed 0..1", [ new("0.0", "Inactive", HlsxDocumentationTone.Neutral), new("0..1", "Transitioning", HlsxDocumentationTone.Info), new("1.0", "Fully active", HlsxDocumentationTone.Positive) ])
        ]);
    static HlsxDocumentationFact[] Components(string x, string y) =>
    [
        new("x", x, HlsxDocumentationTone.Info),
        new("y", y, HlsxDocumentationTone.Info)
    ];
    static HlsxDocumentation D(string summary, HlsxValueUnit unit, HlsxUpdateCadence cadence, string? range = null, IEnumerable<HlsxDocumentationFact>? facts = null, IEnumerable<HlsxDocumentationQuirk>? quirks = null, string? example = null) => new(summary, unit, cadence, range, facts, quirks, example);
}