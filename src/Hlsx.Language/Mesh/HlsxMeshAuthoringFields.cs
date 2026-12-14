namespace Hlsx.Language.Mesh;

internal sealed record HlsxMeshAuthoringField(string Name, string Type, string Documentation);

/// <summary>Canonical logical member definitions for HLSX mesh lowering and editor tooling.</summary>
internal static class HlsxMeshAuthoringFields
{
    internal static readonly IReadOnlyList<HlsxMeshAuthoringField> Vertex =
    [
        new("LocalPosition", "float3", "Editable mesh-local position before host transforms."),
        new("LocalNormal", "float3", "Mesh-local normal; displacement does not automatically regenerate normals."),
        new("Tangent", "float4", "Mesh-local tangent direction and handedness."),
        new("UV0", "float2", "First texture coordinate set supplied by the mesh."),
        new("UV1", "float2", "Second texture coordinate set supplied by the mesh."),
        new("Color", "float4", "Supplied vertex color.")
    ];

    internal static readonly IReadOnlyList<HlsxMeshAuthoringField> Pixel =
    [
        new("Position", "float4", "Rasterized fragment position supplied by the graphics backend."),
        new("LocalPosition", "float3", "Interpolated deformed mesh-local position."),
        new("WorldPosition", "float3", "Interpolated position in the host's world coordinate space."),
        new("WorldNormal", "float3", "Interpolated world-space normal; normalize before lighting."),
        new("WorldTangent", "float4", "Interpolated world tangent and handedness."),
        new("UV0", "float2", "First interpolated texture coordinates."),
        new("UV1", "float2", "Second interpolated texture coordinates."),
        new("Color", "float4", "Interpolated vertex color.")
    ];
}
