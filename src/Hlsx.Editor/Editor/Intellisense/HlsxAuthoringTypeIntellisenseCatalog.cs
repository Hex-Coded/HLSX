using Hlsx.Language.Mesh;
using Hlsx.Language.StandardLibrary;

namespace Hlsx.Language.Editor.Intellisense;

public static class HlsxAuthoringTypeIntellisenseCatalog
{
    static readonly IReadOnlyDictionary<string, IReadOnlyList<HlsxAuthoringTypeMember>> Members =
        new Dictionary<string, IReadOnlyList<HlsxAuthoringTypeMember>>(StringComparer.Ordinal)
        {
            ["VertexData"] =
            [
                Field("Id", "uint", "Zero-based HLSX vertex invocation index. It restarts at zero for every instance."),
                Field("UV", "float2", "Surface coordinates from 0 through 1."),
                Field("Local", "float2", "Centered surface coordinates, normally -1 through 1."),
                Field("Pixel", "float2", "Widget-local vertex position in pixels."),
                Field("Depth", "float", "Signed depth offset centered at zero."),
                Field("Perspective", "float", "Positive homogeneous W scale. One is neutral; values below one enlarge and values above one reduce."),
                Field("Color", "float4", "Interpolated vertex color passed to PixelData.Color."),
                Field("Custom0", "float4", "First custom interpolated value passed to the pixel stage."),
                Field("Custom1", "float4", "Second custom interpolated value passed to the pixel stage."),
                Field("ClipPosition", "float4", "Homogeneous clip-space output when [Vertex(... Position=Clip)] is selected; canonical depth 0..1 and Y up."),
                Field("WorldPosition", "float3", "Optional world-space position passed to PixelData.WorldPosition when used."),
                Field("WorldNormal", "float3", "Optional world-space normal passed to PixelData.WorldNormal when used.")
            ],
            ["PixelData"] =
            [
                Field("Position", "float4", "Rasterized fragment position supplied by the active HLSX graphics backend."),
                Field("UV", "float2", "Interpolated surface coordinates from the vertex stage."),
                Field("Local", "float2", "Interpolated centered surface coordinates."),
                Field("Pixel", "float2", "Interpolated widget-local pixel position."),
                Field("Color", "float4", "Interpolated vertex color."),
                Field("Custom0", "float4", "First custom interpolated value."),
                Field("Custom1", "float4", "Second custom interpolated value."),
                Field("InstanceId", "uint", "Non-interpolated zero-based instance identifier."),
                Field("InstanceCount", "uint", "Non-interpolated total instance count."),
                Field("InstanceIndex01", "float", "Non-interpolated normalized instance index."),
                Field("WorldPosition", "float3", "Optional interpolated world-space position."),
                Field("WorldNormal", "float3", "Optional interpolated world-space normal.")
            ],
            ["MeshVertexData"] = HlsxMeshAuthoringFields.Vertex.Select(x => Field(x.Name, x.Type, x.Documentation)).ToArray(),
            ["MeshPixelData"] = HlsxMeshAuthoringFields.Pixel.Select(x => Field(x.Name, x.Type, x.Documentation)).ToArray(),
            ["InstanceData"] =
            [
                Field("Id", "uint", "Zero-based HLSX instance index."),
                Field("Count", "uint", "Total fixed instance count declared by Instances=N."),
                Field("Index01", "float", "Normalized instance index: Id / max(Count - 1, 1).")
            ],
            ["WorleyResult"] =
            [
                Field("Nearest", "float", "Normalized cell-space distance to the nearest jittered feature."),
                Field("SecondNearest", "float", "Normalized cell-space distance to the second-nearest jittered feature."),
                Field("Edge", "float", "Normalized cell-space distance to the nearest Voronoi boundary."),
                Field("Cell", "float2", "Integer coordinate of the cell containing the nearest feature."),
                Field("CellId", "uint", "Stable hash of Cell for persistent per-cell identity.")
            ]
        };

    public static bool TryGetMembers(string? typeName, out IReadOnlyList<HlsxAuthoringTypeMember> members)
    {
        string canonicalType = HlsxEditorTypeText.GetGenericTypeDefinition(typeName ?? "");
        if(Members.TryGetValue(canonicalType, out IReadOnlyList<HlsxAuthoringTypeMember>? found))
        {
            members = found;
            return true;
        }
        if(HlsxStandardLibraryRegistry.PublicTypes.TryGetValue(canonicalType, out HlsxStandardLibrarySymbol? symbol))
        {
            members = HlsxStandardLibraryTypeMembers.ReadFields(symbol.Hlsl, canonicalType);
            return true;
        }
        members = [];
        return false;
    }

    static HlsxAuthoringTypeMember Field(string name, string type, string documentation) => new(name, type, documentation);
}
