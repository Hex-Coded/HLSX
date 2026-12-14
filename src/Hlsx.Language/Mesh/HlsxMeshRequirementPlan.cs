namespace Hlsx.Language.Mesh;

/// <summary>Static mesh inputs and raster interpolants needed by a particular HLSX mesh shader.</summary>
public sealed class HlsxMeshRequirementPlan
{
    internal HlsxMeshRequirementPlan(IReadOnlyList<HlsxMeshRequiredInput> vertexInputs, IReadOnlyList<string> pixelFields)
    {
        VertexInputs = Array.AsReadOnly(vertexInputs.ToArray());
        PixelFields = Array.AsReadOnly(pixelFields.ToArray());
    }

    /// <summary>Semantic mesh inputs required from the host. The host owns streams, formats and offsets.</summary>
    public IReadOnlyList<HlsxMeshRequiredInput> VertexInputs { get; }

    /// <summary>MeshPixelData members used by the pixel entry point or its reachable helpers.</summary>
    public IReadOnlyList<string> PixelFields { get; }
}
