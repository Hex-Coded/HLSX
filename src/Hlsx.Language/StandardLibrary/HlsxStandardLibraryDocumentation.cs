using Hlsx.Language.Documentation;

namespace Hlsx.Language.StandardLibrary;

internal static class HlsxStandardLibraryDocumentation
{
    public static HlsxDocumentation Constant(string summary, string? range = null, string? equivalent = null, string? example = null)
    {
        List<HlsxDocumentationFact> facts = [];

        if(!string.IsNullOrWhiteSpace(equivalent))
            facts.Add(new HlsxDocumentationFact("Equivalent", equivalent!, HlsxDocumentationTone.Info));

        return new HlsxDocumentation(summary, HlsxValueUnit.Unitless, HlsxUpdateCadence.CompileTime, range, facts, example: example);
    }

    public static HlsxDocumentation Function(string summary, string? range = null, string? equivalent = null, string? warning = null, string? example = null, params HlsxDocumentationFact[] facts)
    {
        List<HlsxDocumentationFact> details = [];

        if(!string.IsNullOrWhiteSpace(equivalent))
            details.Add(new HlsxDocumentationFact("Raw HLSL", equivalent!, HlsxDocumentationTone.Info));

        if(facts != null && facts.Length > 0)
            details.AddRange(facts);

        HlsxDocumentationQuirk[] quirks = string.IsNullOrWhiteSpace(warning)
            ? []
            :
            [
                new HlsxDocumentationQuirk("watch out", [new HlsxDocumentationCase("Warning", warning!, HlsxDocumentationTone.Warning)])
            ];

        return new HlsxDocumentation(summary, range: range, facts: details, quirks: quirks, example: example);
    }

    public static HlsxDocumentationFact Info(string label, string value) => new(label, value, HlsxDocumentationTone.Info);

    public static HlsxDocumentationFact Positive(string label, string value) => new(label, value, HlsxDocumentationTone.Positive);

    public static HlsxDocumentationFact Muted(string label, string value) => new(label, value, HlsxDocumentationTone.Muted);
}
