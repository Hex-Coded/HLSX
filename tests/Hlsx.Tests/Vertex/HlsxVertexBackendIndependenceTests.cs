using Hlsx.Language.Editor.Intellisense;
using Hlsx.Language.Vertex;
using Hlsx.Language.Vertex.Backends.Hlsl;
using Xunit;

namespace Hlsx.Language.Tests.Vertex;

public sealed class HlsxVertexBackendIndependenceTests
{
    [Theory]
    [InlineData(HlsxVertexTopology.Quad, 1, 1, 0, 1, 1, 6)]
    [InlineData(HlsxVertexTopology.Grid, 3, 2, 0, 3, 2, 36)]
    [InlineData(HlsxVertexTopology.Ribbon, 1, 1, 64, 64, 1, 384)]
    public void GeometryPlan_ResolvesCanonicalHlsxCellsWithoutBackendTypes(HlsxVertexTopology topology, int columns, int rows, int segments, int expectedCellColumns, int expectedCellRows, int expectedVerticesPerInstance)
    {
        HlsxVertexDeclaration declaration = new("Build", "vertex", topology, columns, rows, 0, null, 1, segments);

        HlsxVertexGeometryPlan geometry = HlsxVertexGeometryPlan.FromDeclaration(declaration);

        Assert.Equal(topology, geometry.Topology);
        Assert.Equal(expectedCellColumns, geometry.CellColumns);
        Assert.Equal(expectedCellRows, geometry.CellRows);
        Assert.Equal(expectedCellColumns * expectedCellRows, geometry.CellCount);
        Assert.Equal(6, HlsxVertexGeometryPlan.VerticesPerCell);
        Assert.Equal(expectedVerticesPerInstance, geometry.VerticesPerInstance);
        Assert.Equal((long)expectedVerticesPerInstance, geometry.TotalVertexInvocations);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 0, 1)]
    [InlineData(2, 1, 0)]
    [InlineData(3, 1, 0)]
    [InlineData(4, 0, 1)]
    [InlineData(5, 1, 1)]
    public void CellCornerOrder_IsCanonicalHlsxGeometry(int invocationInCell, int expectedX, int expectedY)
    {
        (int X, int Y) corner = HlsxVertexGeometryPlan.ResolveCellCorner(invocationInCell);

        Assert.Equal(expectedX, corner.X);
        Assert.Equal(expectedY, corner.Y);
    }

    [Theory]
    [InlineData(-0.75f, 0f, -1f)]
    [InlineData(-0.5f, 0f, -1f)]
    [InlineData(0f, 0.5f, 0f)]
    [InlineData(0.5f, 1f, 1f)]
    [InlineData(0.75f, 1f, 1f)]
    public void Depth_IsCanonicalSignedHlsxDepthAndMapsPerBackendClipRange(float depth, float expectedZeroToOne, float expectedNegativeOneToOne)
    {
        HlsxVertexClipConvention zeroToOne = new(HlsxVertexClipDepthRange.ZeroToOne, HlsxVertexClipYAxis.Up);
        HlsxVertexClipConvention negativeOneToOne = new(HlsxVertexClipDepthRange.NegativeOneToOne, HlsxVertexClipYAxis.Up);

        Assert.Equal(expectedZeroToOne, zeroToOne.MapDepth(depth));
        Assert.Equal(expectedNegativeOneToOne, negativeOneToOne.MapDepth(depth));
    }

    [Theory]
    [InlineData(0f, 1f, -1f)]
    [InlineData(0.5f, 0f, 0f)]
    [InlineData(1f, -1f, 1f)]
    public void RasterY_IsCanonicalTopDownAndMapsPerBackendClipDirection(float normalizedRasterY, float expectedYUp, float expectedYDown)
    {
        HlsxVertexClipConvention yUp = new(HlsxVertexClipDepthRange.ZeroToOne, HlsxVertexClipYAxis.Up);
        HlsxVertexClipConvention yDown = new(HlsxVertexClipDepthRange.ZeroToOne, HlsxVertexClipYAxis.Down);

        Assert.Equal(expectedYUp, yUp.MapNormalizedRasterY(normalizedRasterY));
        Assert.Equal(expectedYDown, yDown.MapNormalizedRasterY(normalizedRasterY));
    }

    [Fact]
    public void BackendNeutralPreparation_DoesNotInjectNativeVertexSystemSemantics()
    {
        const string source = "VertexData Build(VertexData vertex) // [Vertex]\n{\n    return vertex;\n}";
        HlsxVertexDeclaration declaration = Assert.IsType<HlsxVertexDeclaration>(HlsxVertexDeclarationParser.Parse(source));

        string prepared = HlsxVertexSourceTransform.PrepareForBackend(source, declaration);

        Assert.DoesNotContain("SV_VertexID", prepared, StringComparison.Ordinal);
        Assert.DoesNotContain("SV_InstanceID", prepared, StringComparison.Ordinal);
        Assert.DoesNotContain("SV_POSITION", prepared, StringComparison.Ordinal);
        Assert.DoesNotContain("TEXCOORD", prepared, StringComparison.Ordinal);
        Assert.Contains("_rasterTargetPosition", prepared, StringComparison.Ordinal);
        Assert.Contains("_rasterTargetSize", prepared, StringComparison.Ordinal);
    }

    [Fact]
    public void HlslLowering_MapsClipConventionWithoutChangingAuthoredHlsxGeometry()
    {
        HlsxVertexDeclaration declaration = new("Build", "vertex", HlsxVertexTopology.Quad, 1, 1, 0);
        HlsxVertexClipConvention convention = new(HlsxVertexClipDepthRange.NegativeOneToOne, HlsxVertexClipYAxis.Down);

        string generated = HlsxHlslVertexSourceTransform.InjectNativeSupport("", declaration, convention);

        Assert.Contains("uint vertexId : SV_VertexID", generated, StringComparison.Ordinal);
        Assert.Contains("rasterPixel.y / safeRasterTargetSize.y * 2.0 - 1.0", generated, StringComparison.Ordinal);
        Assert.Contains("float clipDepth = clamp(vertex.Depth * 2.0, -1.0, 1.0);", generated, StringComparison.Ordinal);
        Assert.Contains("output.Position = float4(ndc, clipDepth * perspective, perspective);", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void CurrentCompilerBridge_PreservesEstablishedZeroToOneYUpLowering()
    {
        HlsxVertexDeclaration declaration = new("Build", "vertex", HlsxVertexTopology.Quad, 1, 1, 0);

        string bridge = HlsxVertexSourceTransform.InjectNativeSupport("", declaration);
        string explicitHlsl = HlsxHlslVertexSourceTransform.InjectNativeSupport("", declaration, HlsxHlslVertexSourceTransform.ZeroToOneYUpClipConvention);

        Assert.Equal(explicitHlsl, bridge);
        Assert.Contains("1.0 - rasterPixel.y / safeRasterTargetSize.y * 2.0", bridge, StringComparison.Ordinal);
        Assert.Contains("float clipDepth = saturate(0.5 + vertex.Depth);", bridge, StringComparison.Ordinal);
        Assert.Contains("output.Position = float4(ndc, clipDepth * perspective, perspective);", bridge, StringComparison.Ordinal);
        Assert.DoesNotContain("ndc * perspective", bridge, StringComparison.Ordinal);
    }

    [Fact]
    public void AuthoringIntellisense_DescribesHlsxIdentityInsteadOfNativeSystemValues()
    {
        Assert.True(HlsxAuthoringTypeIntellisenseCatalog.TryGetMembers("VertexData", out IReadOnlyList<HlsxAuthoringTypeMember> vertexMembers));
        Assert.True(HlsxAuthoringTypeIntellisenseCatalog.TryGetMembers("PixelData", out IReadOnlyList<HlsxAuthoringTypeMember> pixelMembers));
        Assert.True(HlsxAuthoringTypeIntellisenseCatalog.TryGetMembers("InstanceData", out IReadOnlyList<HlsxAuthoringTypeMember> instanceMembers));

        Assert.Contains(vertexMembers, member => member.Name == "Id" && member.Documentation.Contains("HLSX vertex invocation", StringComparison.Ordinal));
        Assert.Contains(pixelMembers, member => member.Name == "Position" && member.Documentation.Contains("HLSX graphics backend", StringComparison.Ordinal));
        Assert.Contains(instanceMembers, member => member.Name == "Id" && member.Documentation.Contains("HLSX instance index", StringComparison.Ordinal));
        Assert.DoesNotContain(vertexMembers, member => member.Documentation.Contains("SV_VertexID", StringComparison.Ordinal));
        Assert.DoesNotContain(pixelMembers, member => member.Documentation.Contains("SV_POSITION", StringComparison.Ordinal));
        Assert.DoesNotContain(instanceMembers, member => member.Documentation.Contains("SV_InstanceID", StringComparison.Ordinal));
    }
}
