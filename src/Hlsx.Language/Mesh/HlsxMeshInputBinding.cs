namespace Hlsx.Language.Mesh;

/// <summary>One vertex-stage input semantic in the prepared HLSL. The host maps it to a physical vertex stream.</summary>
public sealed record HlsxMeshInputBinding(HlsxMeshRequiredInput Input, string Semantic);
