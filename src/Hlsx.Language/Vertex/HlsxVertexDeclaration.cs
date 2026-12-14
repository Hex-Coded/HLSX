namespace Hlsx.Language.Vertex;
public sealed class HlsxVertexDeclaration
{
    public const int DefaultGridColumns = 16;
    public const int DefaultGridRows = 16;
    public const int MaximumGridDimension = 256;
    public const int DefaultRibbonSegments = 64;
    public const int MaximumRibbonSegments = 4096;
    public const int VerticesPerCell = HlsxVertexGeometryPlan.VerticesPerCell;
    public const int MaximumInstanceCount = 1_048_576;
    public const long MaximumTotalVertexInvocations = 16_777_216;
    public const int MaximumTriangleCount = (int)(MaximumTotalVertexInvocations / 3);
    public const float MaximumBoundsScale = 16f;
    public const float MaximumBoundsPadding = 8192f;
    public HlsxVertexDeclaration(string entryPoint, string parameterName, HlsxVertexTopology topology, int columns, int rows, int sourceOrder)
        : this(entryPoint, parameterName, topology, columns, rows, sourceOrder, instanceParameterName: null, instanceCount: 1, segments: topology == HlsxVertexTopology.Ribbon ? DefaultRibbonSegments : 0, boundsScale: 1f, boundsPadding: 0f)
    {
    }
    public HlsxVertexDeclaration(string entryPoint, string parameterName, HlsxVertexTopology topology, int columns, int rows, int sourceOrder, string? instanceParameterName, int instanceCount)
        : this(entryPoint, parameterName, topology, columns, rows, sourceOrder, instanceParameterName, instanceCount, segments: topology == HlsxVertexTopology.Ribbon ? DefaultRibbonSegments : 0, boundsScale: 1f, boundsPadding: 0f)
    {
    }
    public HlsxVertexDeclaration(string entryPoint, string parameterName, HlsxVertexTopology topology, int columns, int rows, int sourceOrder, string? instanceParameterName, int instanceCount, int segments)
        : this(entryPoint, parameterName, topology, columns, rows, sourceOrder, instanceParameterName, instanceCount, segments, boundsScale: 1f, boundsPadding: 0f)
    {
    }
    public HlsxVertexDeclaration(string entryPoint, string parameterName, HlsxVertexTopology topology, int columns, int rows, int sourceOrder, string? instanceParameterName, int instanceCount, int segments, float boundsScale, float boundsPadding)
        : this(entryPoint, parameterName, topology, columns, rows, sourceOrder, instanceParameterName, instanceCount, segments, boundsScale, boundsPadding, 0, HlsxVertexPositionSpace.Pixel)
    {
    }
    public HlsxVertexDeclaration(string entryPoint, string parameterName, HlsxVertexTopology topology, int columns, int rows, int sourceOrder, string? instanceParameterName, int instanceCount, int segments, float boundsScale, float boundsPadding, int triangles, HlsxVertexPositionSpace positionSpace)
    {
        if(string.IsNullOrWhiteSpace(entryPoint))
            throw new ArgumentException("A vertex entry point is required.", nameof(entryPoint));
        if(string.IsNullOrWhiteSpace(parameterName))
            throw new ArgumentException("A vertex parameter name is required.", nameof(parameterName));
        if(positionSpace is not HlsxVertexPositionSpace.Pixel and not HlsxVertexPositionSpace.Clip)
            throw new ArgumentOutOfRangeException(nameof(positionSpace));
        if(instanceCount < 1 || instanceCount > MaximumInstanceCount)
            throw new ArgumentOutOfRangeException(nameof(instanceCount));
        if(!float.IsFinite(boundsScale) || boundsScale < 1f || boundsScale > MaximumBoundsScale)
            throw new ArgumentOutOfRangeException(nameof(boundsScale));
        if(!float.IsFinite(boundsPadding) || boundsPadding < 0f || boundsPadding > MaximumBoundsPadding)
            throw new ArgumentOutOfRangeException(nameof(boundsPadding));
        if(topology != HlsxVertexTopology.Triangles && triangles != 0)
            throw new ArgumentOutOfRangeException(nameof(triangles));
        switch(topology)
        {
            case HlsxVertexTopology.Quad:
                if(columns != 1)
                    throw new ArgumentOutOfRangeException(nameof(columns));
                if(rows != 1)
                    throw new ArgumentOutOfRangeException(nameof(rows));
                if(segments != 0)
                    throw new ArgumentOutOfRangeException(nameof(segments));
                break;
            case HlsxVertexTopology.Grid:
                if(columns < 1 || columns > MaximumGridDimension)
                    throw new ArgumentOutOfRangeException(nameof(columns));
                if(rows < 1 || rows > MaximumGridDimension)
                    throw new ArgumentOutOfRangeException(nameof(rows));
                if(segments != 0)
                    throw new ArgumentOutOfRangeException(nameof(segments));
                break;
            case HlsxVertexTopology.Ribbon:
                if(columns != 1)
                    throw new ArgumentOutOfRangeException(nameof(columns));
                if(rows != 1)
                    throw new ArgumentOutOfRangeException(nameof(rows));
                if(segments < 1 || segments > MaximumRibbonSegments)
                    throw new ArgumentOutOfRangeException(nameof(segments));
                break;
            case HlsxVertexTopology.Triangles:
                if(columns != 1 || rows != 1 || segments != 0 || triangles < 1 || triangles > MaximumTriangleCount)
                    throw new ArgumentOutOfRangeException(nameof(triangles));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(topology));
        }
        HlsxVertexGeometryPlan geometry = HlsxVertexGeometryPlan.Resolve(topology, columns, rows, segments, instanceCount, triangles);
        if(geometry.TotalVertexInvocations > MaximumTotalVertexInvocations)
            throw new ArgumentOutOfRangeException(nameof(instanceCount), $"The requested vertex workload ({geometry.TotalVertexInvocations:N0}) exceeds the V5 limit ({MaximumTotalVertexInvocations:N0}).");
        EntryPoint = entryPoint;
        ParameterName = parameterName;
        Topology = topology;
        Columns = columns;
        Rows = rows;
        Segments = segments;
        Triangles = triangles;
        PositionSpace = positionSpace;
        SourceOrder = sourceOrder;
        InstanceParameterName = string.IsNullOrWhiteSpace(instanceParameterName) ? null : instanceParameterName;
        InstanceCount = instanceCount;
        VerticesPerInstance = geometry.VerticesPerInstance;
        TotalVertexInvocations = geometry.TotalVertexInvocations;
        BoundsScale = boundsScale;
        BoundsPadding = boundsPadding;
    }
    public string EntryPoint { get; }
    public string ParameterName { get; }
    public HlsxVertexTopology Topology { get; }
    public int Columns { get; }
    public int Rows { get; }
    public int Segments { get; }
    public int Triangles { get; }
    public HlsxVertexPositionSpace PositionSpace { get; }
    public int SourceOrder { get; }
    public string? InstanceParameterName { get; }
    public int InstanceCount { get; }
    public int VerticesPerInstance { get; }
    public long TotalVertexInvocations { get; }
    public float BoundsScale { get; }
    public float BoundsPadding { get; }
    public bool HasVisualOverflow => BoundsScale > 1f || BoundsPadding > 0f;
    public bool UsesGrid => Topology == HlsxVertexTopology.Grid;
    public bool UsesRibbon => Topology == HlsxVertexTopology.Ribbon;
    public bool UsesTriangles => Topology == HlsxVertexTopology.Triangles;
    public bool UsesClipPosition => PositionSpace == HlsxVertexPositionSpace.Clip;
    public bool HasInstanceParameter => InstanceParameterName != null;
    public bool UsesInstancing => InstanceCount > 1;
    public int VertexCount => VerticesPerInstance;
    public override string ToString()
    {
        string geometryText = Topology switch
        {
            HlsxVertexTopology.Quad => "Quad",
            HlsxVertexTopology.Grid => $"Grid {Columns}x{Rows}",
            HlsxVertexTopology.Ribbon => $"Ribbon {Segments} segments",
            HlsxVertexTopology.Triangles => $"Triangles {Triangles} triangles",
            _ => Topology.ToString()
        };
        string instanceText = UsesInstancing ? $", {InstanceCount:N0} instances" : "";
        return $"{EntryPoint} ({geometryText}, {VerticesPerInstance:N0} vertices{instanceText})";
    }
}
