namespace Hlsx.Language.Mesh;

/// <summary>Authoring metadata for a supplied-mesh shader, independent of any rendering host or backend.</summary>
public sealed class HlsxMeshDeclaration
{
    internal HlsxMeshDeclaration(string pixelEntryPoint, string pixelParameterName, string? vertexEntryPoint, string? vertexParameterName, string? attributesType, string? attributesParameterName, IReadOnlyList<HlsxMeshAttribute> attributes)
    {
        PixelEntryPoint = pixelEntryPoint;
        PixelParameterName = pixelParameterName;
        VertexEntryPoint = vertexEntryPoint;
        VertexParameterName = vertexParameterName;
        AttributesType = attributesType;
        AttributesParameterName = attributesParameterName;
        DeclaredAttributes = Array.AsReadOnly(attributes.ToArray());
    }

    public string PixelEntryPoint { get; }
    public string PixelParameterName { get; }
    public string? VertexEntryPoint { get; }
    public string? VertexParameterName { get; }
    public string? AttributesType { get; }
    public string? AttributesParameterName { get; }
    /// <summary>Fields declared by the custom attribute struct. This is not yet a minimized GPU input signature.</summary>
    public IReadOnlyList<HlsxMeshAttribute> DeclaredAttributes { get; }
    public bool HasVertexDeformation => VertexEntryPoint != null;
}
