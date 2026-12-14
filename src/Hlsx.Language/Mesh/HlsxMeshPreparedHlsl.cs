namespace Hlsx.Language.Mesh;

/// <summary>HLSL source plus the mesh input contract for the selected shader.</summary>
public sealed record HlsxMeshPreparedHlsl(string Source, string VertexEntryPoint, string PixelEntryPoint, HlsxMeshRequirementPlan Requirements, IReadOnlyList<HlsxMeshInputBinding> VertexBindings);
