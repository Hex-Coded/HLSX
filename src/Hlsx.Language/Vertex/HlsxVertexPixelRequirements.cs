using Hlsx.Language.Analysis;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Vertex;

/// <summary>Optional generated-geometry interpolants, analyzed with the same rules as supplied meshes.</summary>
internal static class HlsxVertexPixelRequirements
{
    internal readonly record struct Result(bool WorldPosition, bool WorldNormal);
    static readonly string[] OptionalFields = ["WorldPosition", "WorldNormal"];
    static readonly string[] PixelFields = ["Position", "UV", "Local", "Pixel", "Color", "Custom0", "Custom1", "InstanceId", "InstanceCount", "InstanceIndex01", "WorldPosition", "WorldNormal"];

    internal static Result Analyze(string? source)
    {
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        HlsxTypedParameterMemberAnalyzer analyzer = new(snapshot);
        HashSet<string> used = new(StringComparer.Ordinal);
        if(analyzer.TryGetParameterName("main", "PixelData", out string name))
            analyzer.Visit("main", "PixelData", name, used, PixelFields);
        if(snapshot.Segments.Any(segment => segment.Kind == HlsxSourceSegmentKind.Preprocessor))
            used.UnionWith(OptionalFields);
        return new Result(used.Contains("WorldPosition"), used.Contains("WorldNormal"));
    }
}
