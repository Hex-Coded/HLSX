using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;

namespace Hlsx.Language.Text;

/// <summary>The canonical signatures for host-backed HLSX text operations.</summary>
public static class HlsxTextFunctionRegistry
{
    public const string StringSummary = "CPU-owned text. Declare a string in b0 or initialize a local string with a quoted literal. Pass it to Text functions; it is not a GPU value.";

    public static IReadOnlyList<HlsxTextFunctionSpec> All { get; } = HlsxCollectionSnapshot.Freeze(new[]
    {
        Spec("Mask", "float", "Returns antialiased text coverage.", HlsxValueUnit.Normalized, "0 to 1", "Text.Mask(pos.xy - float2(12, 12), \"CPU\", 24.0)", "float2 position", "string text", "float size"),
        Spec("Mask", "float", "Returns antialiased text coverage using the requested font family.", HlsxValueUnit.Normalized, "0 to 1", "Text.Mask(pos.xy, \"CPU\", 24.0, \"Segoe UI\")", "float2 position", "string text", "float size", "string fontFamily"),
        Spec("Distance", "float", "Returns signed distance to text ink, negative inside and positive outside, within the raster distance spread.", HlsxValueUnit.Pixels, "Finite signed distance", "Text.Distance(pos.xy, \"CPU\", 24.0)", "float2 position", "string text", "float size"),
        Spec("Distance", "float", "Returns signed distance to text ink using the requested font family.", HlsxValueUnit.Pixels, "Finite signed distance", "Text.Distance(pos.xy, \"CPU\", 24.0, \"Segoe UI\")", "float2 position", "string text", "float size", "string fontFamily"),
        Spec("NumberMask", "float", "Draws a numeric value with zero decimal places by default.", HlsxValueUnit.Normalized, "0 to 1", "Text.NumberMask(pos.xy, 57.0, 24.0)", "float2 position", "float value", "float size"),
        Spec("NumberMask", "float", "Draws a numeric value using a bounded, locale-independent decimal format.", HlsxValueUnit.Normalized, "0 to 1", "Text.NumberMask(pos.xy, 57.0, 24.0, \"0'%'\")", "float2 position", "float value", "float size", "string format"),
        Spec("NumberMask", "float", "Draws a formatted numeric value using the requested font family.", HlsxValueUnit.Normalized, "0 to 1", "Text.NumberMask(pos.xy, 8.3, 24.0, \"0.0' GB'\", \"Segoe UI\")", "float2 position", "float value", "float size", "string format", "string fontFamily"),
        Spec("Measure", "float2", "Returns the logical text block dimensions in pixels.", HlsxValueUnit.Pixels, "Nonnegative dimensions", "Text.Measure(\"CPU\", 24.0)", "string text", "float size"),
        Spec("Measure", "float2", "Returns the logical text block dimensions using the requested font family.", HlsxValueUnit.Pixels, "Nonnegative dimensions", "Text.Measure(\"CPU\", 24.0, \"Segoe UI\")", "string text", "float size", "string fontFamily")
    });

    static HlsxTextFunctionSpec Spec(string name, string result, string summary, HlsxValueUnit unit, string range, string example, params string[] parameters)
    {
        List<HlsxDocumentationFact> facts =
        [
            new("Coordinates", "Local pixels from the top-left logical text origin; size is the font em in pixels.", HlsxDocumentationTone.Info),
            new("Strings", StringSummary, HlsxDocumentationTone.Info),
            new("Host", "Requires a host text texture provider; compiling is not sufficient to draw text.", HlsxDocumentationTone.Info),
            new("Font", name == "NumberMask"
                ? "An omitted font uses the host default; unresolved families use the host fallback."
                : "An omitted font uses the text parameter's [FontFamily(\"family\")] annotation when present, otherwise the host default. An explicit font argument overrides the annotation; unresolved families use the host fallback.", HlsxDocumentationTone.Info)
        ];
        if(name != "NumberMask")
            facts.Add(new("Layout", "A b0 string can set [LetterSpacing], [LineHeight], [TextAlign], [WrapWidth] and [TextDirection]. Mask, Distance and Measure share the same layout; font size is still GPU-driven.", HlsxDocumentationTone.Info));
        if(name == "NumberMask")
        {
            facts.Add(new("Format", "0, 00, 0.0, 0.00, or quoted prefix/suffix, e.g. 0'%'. Percent suffix does not multiply the value.", HlsxDocumentationTone.Info));
            facts.Add(new("Limits", "At most seven scaled digits and three fractional digits; invalid or oversized values display --.", HlsxDocumentationTone.Info));
        }
        return new HlsxTextFunctionSpec(name, result, new HlsxDocumentation(summary, unit, HlsxUpdateCadence.PerFrame, range, facts: facts, example: example), parameters);
    }

    public static bool TryResolve(string path, out HlsxTextFunctionSpec spec) => TryResolve(path, null, out spec);

    public static bool TryResolve(string path, int? arity, out HlsxTextFunctionSpec spec)
    {
        for(int i = 0; i < All.Count; i++)
        {
            HlsxTextFunctionSpec candidate = All[i];
            if(candidate.Path == path && (!arity.HasValue || candidate.Parameters.Count == arity.Value))
            {
                spec = candidate;
                return true;
            }
        }
        spec = null!;
        return false;
    }
}
