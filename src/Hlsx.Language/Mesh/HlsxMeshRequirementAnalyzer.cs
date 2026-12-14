using System.Text.RegularExpressions;
using Hlsx.Language.Analysis;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Mesh;

/// <summary>
/// Tracks direct member reads and forwarded parameters through ordinary helper functions.
/// Ambiguous use widens requirements rather than omitting data that a shader might read.
/// </summary>
public static class HlsxMeshRequirementAnalyzer
{
    static readonly HlsxMeshAttribute[] StandardFields = HlsxMeshAuthoringFields.Vertex.Select(x => new HlsxMeshAttribute(x.Name, x.Type)).ToArray();
    static readonly string[] PixelFields = HlsxMeshAuthoringFields.Pixel.Select(x => x.Name).ToArray();

    public static HlsxMeshRequirementPlan Analyze(string? source, HlsxMeshDeclaration declaration)
    {
        if(declaration == null)
            throw new ArgumentNullException(nameof(declaration));
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        HlsxTypedParameterMemberAnalyzer analyzer = new(snapshot);
        HashSet<string> pixelMembers = new(StringComparer.Ordinal);
        HashSet<string> vertexMembers = new(StringComparer.Ordinal) { "LocalPosition" };
        HashSet<string> customMembers = new(StringComparer.Ordinal);

        analyzer.Visit(declaration.PixelEntryPoint, "MeshPixelData", declaration.PixelParameterName, pixelMembers, PixelFields);
        if(declaration.VertexEntryPoint != null && declaration.VertexParameterName != null)
        {
            analyzer.Visit(declaration.VertexEntryPoint, "MeshVertexData", declaration.VertexParameterName, vertexMembers, StandardFields.Select(x => x.Name).ToArray());
            if(declaration.AttributesType != null && declaration.AttributesParameterName != null)
                analyzer.Visit(declaration.VertexEntryPoint, declaration.AttributesType, declaration.AttributesParameterName, customMembers, declaration.DeclaredAttributes.Select(x => x.Name).ToArray());
        }

        // Macros/includes may reference members that are invisible to the ordinary code mask.
        // Do not claim minimal requirements when that source cannot be analyzed here.
        if(snapshot.Segments.Any(segment => segment.Kind == HlsxSourceSegmentKind.Preprocessor))
        {
            vertexMembers.UnionWith(StandardFields.Select(x => x.Name));
            pixelMembers.UnionWith(PixelFields);
            customMembers.UnionWith(declaration.DeclaredAttributes.Select(x => x.Name));
        }

        if(pixelMembers.Contains("LocalPosition"))
            vertexMembers.Add("LocalPosition");
        if(pixelMembers.Contains("WorldPosition"))
            vertexMembers.Add("LocalPosition");
        if(pixelMembers.Contains("WorldNormal"))
            vertexMembers.Add("LocalNormal");
        if(pixelMembers.Contains("WorldTangent"))
            vertexMembers.Add("Tangent");
        foreach(string field in new[] { "UV0", "UV1", "Color" })
            if(pixelMembers.Contains(field))
                vertexMembers.Add(field);

        List<HlsxMeshRequiredInput> inputs = StandardFields.Where(x => vertexMembers.Contains(x.Name)).Select(x => new HlsxMeshRequiredInput(x.Name, x.Type, false)).ToList();
        inputs.AddRange(declaration.DeclaredAttributes.Where(x => customMembers.Contains(x.Name)).Select(x => new HlsxMeshRequiredInput(x.Name, x.Type, true)));
        return new HlsxMeshRequirementPlan(inputs, PixelFields.Where(x => x != "Position" && pixelMembers.Contains(x)).ToArray());
    }

}
