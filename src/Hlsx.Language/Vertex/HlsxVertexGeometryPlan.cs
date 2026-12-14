namespace Hlsx.Language.Vertex;

/// <summary>
/// Resolved backend-neutral geometry and invocation contract for an authored HLSX vertex declaration.
/// Quad, Grid and Ribbon cells each produce six vertices; explicit Triangles produce three vertices per primitive.
/// </summary>
public readonly record struct HlsxVertexGeometryPlan
{
    public const int VerticesPerCell = 6;

    HlsxVertexGeometryPlan(HlsxVertexTopology topology, int cellColumns, int cellRows, int instanceCount, int verticesPerPrimitive = VerticesPerCell)
    {
        Topology = topology;
        CellColumns = cellColumns;
        CellRows = cellRows;
        CellCount = checked(cellColumns * cellRows);
        InstanceCount = instanceCount;
        VerticesPerInstance = checked(CellCount * verticesPerPrimitive);
        TotalVertexInvocations = checked((long)VerticesPerInstance * instanceCount);
    }

    public HlsxVertexTopology Topology { get; }
    public int CellColumns { get; }
    public int CellRows { get; }
    public int CellCount { get; }
    public int InstanceCount { get; }
    public int VerticesPerInstance { get; }
    public long TotalVertexInvocations { get; }

    public static (int X, int Y) ResolveCellCorner(int invocationInCell)
    {
        return invocationInCell switch
        {
            0 => (0, 0),
            1 => (0, 1),
            2 => (1, 0),
            3 => (1, 0),
            4 => (0, 1),
            5 => (1, 1),
            _ => throw new ArgumentOutOfRangeException(nameof(invocationInCell))
        };
    }

    public static HlsxVertexGeometryPlan FromDeclaration(HlsxVertexDeclaration declaration)
    {
        if(declaration == null)
            throw new ArgumentNullException(nameof(declaration));
        return Resolve(declaration.Topology, declaration.Columns, declaration.Rows, declaration.Segments, declaration.InstanceCount, declaration.Triangles);
    }

    internal static HlsxVertexGeometryPlan Resolve(HlsxVertexTopology topology, int columns, int rows, int segments, int instanceCount, int triangles = 0)
    {
        return topology switch
        {
            HlsxVertexTopology.Quad => new HlsxVertexGeometryPlan(topology, 1, 1, instanceCount),
            HlsxVertexTopology.Grid => new HlsxVertexGeometryPlan(topology, columns, rows, instanceCount),
            HlsxVertexTopology.Ribbon => new HlsxVertexGeometryPlan(topology, segments, 1, instanceCount),
            HlsxVertexTopology.Triangles => new HlsxVertexGeometryPlan(topology, triangles, 1, instanceCount, 3),
            _ => throw new ArgumentOutOfRangeException(nameof(topology))
        };
    }
}
