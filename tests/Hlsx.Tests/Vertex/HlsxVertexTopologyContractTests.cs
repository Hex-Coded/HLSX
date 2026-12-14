using Hlsx.Language.Diagnostics;
using Hlsx.Language.Vertex;
using Xunit;

namespace Hlsx.Language.Tests.Vertex;

public sealed class HlsxVertexTopologyContractTests
{
    [Fact]
    public void Quad_UsesSixVerticesPerInstance()
    {
        HlsxVertexDeclaration declaration = new("Build", "vertex", HlsxVertexTopology.Quad, 1, 1, 0);

        Assert.Equal(6, declaration.VerticesPerInstance);
        Assert.Equal(1, declaration.InstanceCount);
        Assert.Equal(6, declaration.TotalVertexInvocations);
    }

    [Fact]
    public void Grid_UsesColumnsTimesRowsTimesSixVerticesPerInstance()
    {
        HlsxVertexDeclaration declaration = new("Build", "vertex", HlsxVertexTopology.Grid, 3, 2, 0);

        Assert.Equal(36, declaration.VerticesPerInstance);
        Assert.Equal(36, declaration.TotalVertexInvocations);
    }

    [Fact]
    public void Ribbon_UsesSegmentsTimesSixVerticesPerInstance()
    {
        HlsxVertexDeclaration declaration = new("Build", "vertex", HlsxVertexTopology.Ribbon, 1, 1, 0, null, 1, 64);

        Assert.Equal(384, declaration.VerticesPerInstance);
        Assert.Equal(384, declaration.TotalVertexInvocations);
    }

    [Fact]
    public void Instances_MultiplyTotalInvocationsWithoutChangingPerInstanceVertexCount()
    {
        HlsxVertexDeclaration declaration = new("Build", "vertex", HlsxVertexTopology.Grid, 3, 2, 0, "instance", 4, 0);

        Assert.Equal(36, declaration.VerticesPerInstance);
        Assert.Equal(4, declaration.InstanceCount);
        Assert.Equal(144, declaration.TotalVertexInvocations);
        Assert.True(declaration.UsesInstancing);
    }

    [Fact]
    public void MaximumWorkload_IsRejectedBeforeRuntime()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new HlsxVertexDeclaration("Build", "vertex", HlsxVertexTopology.Grid, 256, 256, 0, "instance", 43, 0));
    }

    [Fact]
    public void Parse_MultipleInstancesRequireInstanceDataParameter()
    {
        const string source = """
VertexData Build(VertexData vertex) // [Vertex(Instances=2)]
{
    return vertex;
}
""";
        List<HlsxDiagnostic> diagnostics = [];

        Assert.Null(HlsxVertexDeclarationParser.Parse(source, diagnostics));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidVertexInstanceCount);
    }

    [Fact]
    public void Parse_InstanceDataParameterRequiresExplicitInstanceCount()
    {
        const string source = """
VertexData Build(VertexData vertex, InstanceData instance) // [Vertex]
{
    return vertex;
}
""";
        List<HlsxDiagnostic> diagnostics = [];

        Assert.Null(HlsxVertexDeclarationParser.Parse(source, diagnostics));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidVertexInstanceCount);
    }

    [Fact]
    public void Parse_OneInstanceWithInstanceData_RemainsValidCustomVertexPath()
    {
        const string source = """
VertexData Build(VertexData vertex, InstanceData instance) // [Vertex(Instances=1)]
{
    return vertex;
}
""";

        HlsxVertexDeclaration declaration = Assert.IsType<HlsxVertexDeclaration>(HlsxVertexDeclarationParser.Parse(source));

        Assert.Equal(1, declaration.InstanceCount);
        Assert.True(declaration.HasInstanceParameter);
        Assert.False(declaration.UsesInstancing);
    }

    [Fact]
    public void GeneratedGridWrapper_MapsVertexIdToBoundedCellCoordinates()
    {
        HlsxVertexDeclaration declaration = new("Build", "vertex", HlsxVertexTopology.Grid, 3, 2, 0);

        string generated = Hlsx.Language.Vertex.Backends.Hlsl.HlsxHlslVertexSourceTransform.InjectNativeSupport("", declaration, Hlsx.Language.Vertex.Backends.Hlsl.HlsxHlslVertexSourceTransform.ZeroToOneYUpClipConvention);

        Assert.Contains("uint vertexInCell = vertexId % 6u;", generated, StringComparison.Ordinal);
        Assert.Contains("uint cellIndex = vertexId / 6u;", generated, StringComparison.Ordinal);
        Assert.Contains("uint cellX = cellIndex % 3u;", generated, StringComparison.Ordinal);
        Assert.Contains("uint cellY = cellIndex / 3u;", generated, StringComparison.Ordinal);
        Assert.Contains("float2 gridSize = float2(3u, 2u);", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void GeneratedInstanceWrapper_KeepsVertexAndInstanceIdentityIndependent()
    {
        HlsxVertexDeclaration declaration = new("Build", "vertex", HlsxVertexTopology.Quad, 1, 1, 0, "instance", 4, 0);

        string generated = Hlsx.Language.Vertex.Backends.Hlsl.HlsxHlslVertexSourceTransform.InjectNativeSupport("", declaration, Hlsx.Language.Vertex.Backends.Hlsl.HlsxHlslVertexSourceTransform.ZeroToOneYUpClipConvention);

        Assert.Contains("vertex.Id = vertexId;", generated, StringComparison.Ordinal);
        Assert.Contains("instance.Id = instanceId;", generated, StringComparison.Ordinal);
        Assert.Contains("instance.Count = 4u;", generated, StringComparison.Ordinal);
        Assert.Contains("instance.Index01 = 4u > 1u ? (float)instanceId / 3.0 : 0.0;", generated, StringComparison.Ordinal);
        Assert.Contains("vertex = Build(vertex, instance);", generated, StringComparison.Ordinal);
        Assert.Contains("output.InstanceId = instance.Id;", generated, StringComparison.Ordinal);
        Assert.Contains("output.InstanceCount = instance.Count;", generated, StringComparison.Ordinal);
        Assert.Contains("output.InstanceIndex01 = instance.Index01;", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void GeneratedRibbonWrapper_MapsSegmentsToOneDimensionalGrid()
    {
        HlsxVertexDeclaration declaration = new("Build", "vertex", HlsxVertexTopology.Ribbon, 1, 1, 0, null, 1, 64);

        string generated = Hlsx.Language.Vertex.Backends.Hlsl.HlsxHlslVertexSourceTransform.InjectNativeSupport("", declaration, Hlsx.Language.Vertex.Backends.Hlsl.HlsxHlslVertexSourceTransform.ZeroToOneYUpClipConvention);

        Assert.Contains("uint cellX = cellIndex % 64u;", generated, StringComparison.Ordinal);
        Assert.Contains("uint cellY = cellIndex / 64u;", generated, StringComparison.Ordinal);
        Assert.Contains("float2 gridSize = float2(64u, 1u);", generated, StringComparison.Ordinal);
    }
}
