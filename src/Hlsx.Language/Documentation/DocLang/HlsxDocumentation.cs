using System.Text;
using Hlsx.Language.Collections;
namespace Hlsx.Language.Documentation;
public enum HlsxDocumentationTone
{
    Default,
    Muted,
    Info,
    Neutral,
    Positive,
    Warning,
    Sentinel,
    Error
}
public enum HlsxValueUnit
{
    None,
    Seconds,
    Frames,
    FramesPerSecond,
    Pixels,
    InversePixels,
    Normalized,
    Ratio,
    Boolean,
    Count,
    Index,
    ProcessId,
    Identifier,
    Megabytes,
    Gigabytes,
    BytesPerSecond,
    MegabitsPerSecond,
    Hertz,
    BeatsPerMinute,
    Watts,
    RevolutionsPerMinute,
    Unitless
}
public enum HlsxUpdateCadence
{
    Unspecified,
    Stable,
    PerFrame,
    PerDraw,
    PerWidget,
    InteractionPulse,
    CompileTime
}
public sealed record HlsxDocumentationFact(string Label, string Value, HlsxDocumentationTone Tone = HlsxDocumentationTone.Default);
public sealed record HlsxDocumentationCase(string Value, string Meaning, HlsxDocumentationTone Tone = HlsxDocumentationTone.Default);
public sealed class HlsxDocumentationQuirk
{
    public string Preview { get; }
    public string Summary { get; }
    public IReadOnlyList<HlsxDocumentationCase> Cases { get; }
    public HlsxDocumentationQuirk(string preview, IEnumerable<HlsxDocumentationCase> cases, string? summary = null)
    {
        Preview = preview ?? "";
        Summary = summary ?? "";
        Cases = HlsxCollectionSnapshot.Freeze(cases);
    }
}
public sealed class HlsxDocumentation
{
    public static HlsxDocumentation Empty { get; } = new("");
    public string Summary { get; }
    public HlsxValueUnit Unit { get; }
    public HlsxUpdateCadence Cadence { get; }
    public string Range { get; }
    public IReadOnlyList<HlsxDocumentationFact> Facts { get; }
    public IReadOnlyList<HlsxDocumentationQuirk> Quirks { get; }
    public string Example { get; }
    public bool HasSummary => !string.IsNullOrWhiteSpace(Summary);
    public bool HasMetadata => Unit != HlsxValueUnit.None || Cadence != HlsxUpdateCadence.Unspecified || !string.IsNullOrWhiteSpace(Range);
    public bool HasFacts => Facts.Count > 0;
    public bool HasQuirks => Quirks.Count > 0;
    public bool HasExample => !string.IsNullOrWhiteSpace(Example);
    public bool HasRichDetails => HasSummary || HasMetadata || HasFacts || HasQuirks || HasExample;
    public string QuirkPreview => HasQuirks ? Quirks[0].Preview : "";
    public HlsxDocumentation(string summary, HlsxValueUnit unit = HlsxValueUnit.None, HlsxUpdateCadence cadence = HlsxUpdateCadence.Unspecified, string? range = null, IEnumerable<HlsxDocumentationFact>? facts = null, IEnumerable<HlsxDocumentationQuirk>? quirks = null, string? example = null)
    {
        Summary = summary ?? "";
        Unit = unit;
        Cadence = cadence;
        Range = range ?? "";
        Facts = HlsxCollectionSnapshot.Freeze(facts);
        Quirks = HlsxCollectionSnapshot.Freeze(quirks);
        Example = example ?? "";
    }
}
public static class HlsxDocumentationText
{
    public static string UnitName(HlsxValueUnit unit) => unit switch
    {
        HlsxValueUnit.Seconds => "seconds",
        HlsxValueUnit.Frames => "frames",
        HlsxValueUnit.FramesPerSecond => "frames/sec",
        HlsxValueUnit.Pixels => "pixels",
        HlsxValueUnit.InversePixels => "1 / pixels",
        HlsxValueUnit.Normalized => "normalized",
        HlsxValueUnit.Ratio => "ratio",
        HlsxValueUnit.Boolean => "0 or 1",
        HlsxValueUnit.Count => "count",
        HlsxValueUnit.Index => "index",
        HlsxValueUnit.ProcessId => "process ID",
        HlsxValueUnit.Identifier => "identifier",
        HlsxValueUnit.Megabytes => "MB",
        HlsxValueUnit.Gigabytes => "GB",
        HlsxValueUnit.BytesPerSecond => "bytes/sec",
        HlsxValueUnit.MegabitsPerSecond => "Mb/s",
        HlsxValueUnit.Hertz => "Hz",
        HlsxValueUnit.BeatsPerMinute => "BPM",
        HlsxValueUnit.Watts => "watts",
        HlsxValueUnit.RevolutionsPerMinute => "RPM",
        HlsxValueUnit.Unitless => "unitless",
        _ => ""
    };
    public static string CadenceName(HlsxUpdateCadence cadence) => cadence switch
    {
        HlsxUpdateCadence.Stable => "stable",
        HlsxUpdateCadence.PerFrame => "per-frame",
        HlsxUpdateCadence.PerDraw => "per-draw",
        HlsxUpdateCadence.PerWidget => "per-widget",
        HlsxUpdateCadence.InteractionPulse => "interaction pulse",
        HlsxUpdateCadence.CompileTime => "compile-time",
        _ => ""
    };
    public static string CompactTypeSuffix(HlsxDocumentation documentation)
    {
        if(documentation == null)
            return "";
        string unit = UnitName(documentation.Unit);
        string cadence = CadenceName(documentation.Cadence);
        if(unit.Length == 0)
            return cadence;
        if(cadence.Length == 0)
            return unit;
        return unit + " · " + cadence;
    }
    public static string ToPlainText(string path, string type, HlsxDocumentation documentation, bool includeExample = false)
    {
        documentation ??= HlsxDocumentation.Empty;
        StringBuilder sb = new();
        _ = sb.Append(type).Append(' ').AppendLine(path);
        if(documentation.HasSummary)
            _ = sb.AppendLine(documentation.Summary);
        string unit = UnitName(documentation.Unit);
        string cadence = CadenceName(documentation.Cadence);
        if(unit.Length > 0)
            _ = sb.Append("Unit: ").AppendLine(unit);
        if(cadence.Length > 0)
            _ = sb.Append("Cadence: ").AppendLine(cadence);
        if(documentation.Range.Length > 0)
            _ = sb.Append("Range: ").AppendLine(documentation.Range);
        for(int i = 0; i < documentation.Facts.Count; i++)
        {
            HlsxDocumentationFact fact = documentation.Facts[i];
            _ = sb.Append(fact.Label).Append(": ").AppendLine(fact.Value);
        }
        for(int i = 0; i < documentation.Quirks.Count; i++)
        {
            HlsxDocumentationQuirk quirk = documentation.Quirks[i];
            if(quirk.Summary.Length > 0)
                _ = sb.Append("Quirk: ").AppendLine(quirk.Summary);
            for(int j = 0; j < quirk.Cases.Count; j++)
            {
                HlsxDocumentationCase item = quirk.Cases[j];
                _ = sb.Append("  ").Append(item.Value).Append(" = ").AppendLine(item.Meaning);
            }
        }
        if(includeExample && documentation.HasExample)
            _ = sb.Append("Example: ").AppendLine(documentation.Example);
        return sb.ToString().TrimEnd();
    }
}
