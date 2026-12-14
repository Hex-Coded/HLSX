namespace Hlsx.Language.Mesh;

/// <summary>A custom, shader-required vertex attribute; the rendering host owns the physical buffer layout.</summary>
public sealed record HlsxMeshAttribute(string Name, string Type);
