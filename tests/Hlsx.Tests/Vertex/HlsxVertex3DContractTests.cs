using System.Diagnostics;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Vertex;
using Hlsx.Language.Vertex.Backends.Hlsl;
using Xunit;

namespace Hlsx.Language.Tests.Vertex;

public sealed class HlsxVertex3DContractTests
{
    [Fact]
    public void IndependentTriangles_UseThreeInvocationsEach_AndPreserveInstancing()
    {
        const string source = "VertexData Build(VertexData vertex, InstanceData instance) // [Vertex(Topology=Triangles, Triangles=12, Instances=4, Position=Clip)]\n{\n    return vertex;\n}";
        HlsxVertexDeclaration declaration = Assert.IsType<HlsxVertexDeclaration>(HlsxVertexDeclarationParser.Parse(source));
        HlsxVertexGeometryPlan geometry = HlsxVertexGeometryPlan.FromDeclaration(declaration);

        Assert.Equal(HlsxVertexTopology.Triangles, declaration.Topology);
        Assert.Equal(HlsxVertexPositionSpace.Clip, declaration.PositionSpace);
        Assert.Equal(12, declaration.Triangles);
        Assert.Equal(36, geometry.VerticesPerInstance);
        Assert.Equal(144, geometry.TotalVertexInvocations);
        Assert.Equal(4, geometry.InstanceCount);

        string native = HlsxHlslVertexSourceTransform.InjectNativeSupport(source, declaration, HlsxHlslVertexSourceTransform.ZeroToOneYUpClipConvention);
        Assert.Contains("uint vertexInTriangle = vertexId % 3u;", native, StringComparison.Ordinal);
        Assert.Contains("vertex = Build(vertex, instance);", native, StringComparison.Ordinal);
        Assert.Contains("output.Position = float4(vertex.ClipPosition.x, vertex.ClipPosition.y, vertex.ClipPosition.z, vertex.ClipPosition.w);", native, StringComparison.Ordinal);
        Assert.DoesNotContain("uint cellIndex = vertexId / 6u;", native, StringComparison.Ordinal);
        Assert.DoesNotContain("float2 hostPixel = _Position + vertex.Pixel;", native, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Topology=Triangles")]
    [InlineData("Topology=Triangles, Triangles=0")]
    [InlineData("Topology=Triangles, Triangles=12, Rows=2, Columns=2")]
    [InlineData("Topology=Quad, Triangles=12")]
    [InlineData("Topology=Triangles, Triangles=12, Position=World")]
    public void InvalidTriangleDeclarations_AreRejectedWithDiagnostics(string options)
    {
        string source = $"VertexData Build(VertexData vertex) // [Vertex({options})]\n{{\n    return vertex;\n}}";
        List<HlsxDiagnostic> diagnostics = [];
        Assert.Null(HlsxVertexDeclarationParser.Parse(source, diagnostics));
        Assert.NotEmpty(diagnostics);
    }

    [Fact]
    public void WorkloadLimit_RejectsTooManyTriangleInstances()
    {
        const string source = "VertexData Build(VertexData vertex, InstanceData instance) // [Vertex(Topology=Triangles, Triangles=1000000, Instances=6)]\n{\n    return vertex;\n}";
        List<HlsxDiagnostic> diagnostics = [];
        Assert.Null(HlsxVertexDeclarationParser.Parse(source, diagnostics));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.VertexInvocationLimitExceeded);
    }

    [Fact]
    public void ClipPosition_ConvertsCanonicalCoordinatesOnlyWhenBackendNeedsIt()
    {
        const string source = "VertexData Build(VertexData vertex) // [Vertex(Topology=Grid, Columns=2, Rows=2, Position=Clip)]\n{\n    return vertex;\n}";
        HlsxVertexDeclaration declaration = Assert.IsType<HlsxVertexDeclaration>(HlsxVertexDeclarationParser.Parse(source));
        string native = HlsxHlslVertexSourceTransform.InjectNativeSupport(source, declaration, new HlsxVertexClipConvention(HlsxVertexClipDepthRange.NegativeOneToOne, HlsxVertexClipYAxis.Down));
        Assert.Contains("output.Position = float4(vertex.ClipPosition.x, -vertex.ClipPosition.y, 2.0 * vertex.ClipPosition.z - vertex.ClipPosition.w, vertex.ClipPosition.w);", native, StringComparison.Ordinal);
        Assert.DoesNotContain("rasterPixel.x", native, StringComparison.Ordinal);
    }

    [Fact]
    public void OptionalWorldInterpolants_AreEmittedOnlyWhenPixelShaderUsesThem()
    {
        const string simple = "VertexData Build(VertexData vertex) // [Vertex(Topology=Triangles, Triangles=1, Position=Clip)]\n{\n return vertex;\n}\nfloat4 main(PixelData pixel) : SV_TARGET { return pixel.Color; }";
        const string normal = "VertexData Build(VertexData vertex) // [Vertex(Topology=Triangles, Triangles=1, Position=Clip)]\n{\n return vertex;\n}\nfloat3 Shade(PixelData value) { return value.WorldNormal; }\nfloat4 main(PixelData pixel) : SV_TARGET { return float4(Shade(pixel), 1.0); }";
        const string position = "VertexData Build(VertexData vertex) // [Vertex(Topology=Triangles, Triangles=1, Position=Clip)]\n{\n return vertex;\n}\nfloat4 main(PixelData pixel) : SV_TARGET { return float4(pixel.WorldPosition, 1.0); }";
        HlsxVertexDeclaration declaration = Assert.IsType<HlsxVertexDeclaration>(HlsxVertexDeclarationParser.Parse(simple));
        string simpleNative = HlsxHlslVertexSourceTransform.InjectNativeSupport(simple, declaration, HlsxHlslVertexSourceTransform.ZeroToOneYUpClipConvention);
        string normalNative = HlsxHlslVertexSourceTransform.InjectNativeSupport(normal, declaration, HlsxHlslVertexSourceTransform.ZeroToOneYUpClipConvention);
        string positionNative = HlsxHlslVertexSourceTransform.InjectNativeSupport(position, declaration, HlsxHlslVertexSourceTransform.ZeroToOneYUpClipConvention);
        Assert.DoesNotContain("WorldPosition : TEXCOORD8", simpleNative, StringComparison.Ordinal);
        Assert.DoesNotContain("WorldNormal : TEXCOORD9", simpleNative, StringComparison.Ordinal);
        Assert.DoesNotContain("WorldPosition : TEXCOORD8", normalNative, StringComparison.Ordinal);
        Assert.Contains("WorldNormal : TEXCOORD9", normalNative, StringComparison.Ordinal);
        Assert.Contains("output.WorldNormal = vertex.WorldNormal;", normalNative, StringComparison.Ordinal);
        Assert.Contains("WorldPosition : TEXCOORD8", positionNative, StringComparison.Ordinal);
        Assert.DoesNotContain("WorldNormal : TEXCOORD9", positionNative, StringComparison.Ordinal);
    }

    [Fact]
    public void ExistingPixelGridPath_RemainsUnchanged()
    {
        const string source = "VertexData Build(VertexData vertex) // [Vertex(Topology=Grid, Columns=3, Rows=2)]\n{\n return vertex;\n}";
        HlsxVertexDeclaration declaration = Assert.IsType<HlsxVertexDeclaration>(HlsxVertexDeclarationParser.Parse(source));
        Assert.Equal(HlsxVertexPositionSpace.Pixel, declaration.PositionSpace);
        Assert.Equal(36, declaration.VerticesPerInstance);
        string native = HlsxHlslVertexSourceTransform.InjectNativeSupport(source, declaration, HlsxHlslVertexSourceTransform.ZeroToOneYUpClipConvention);
        Assert.Contains("uint vertexInCell = vertexId % 6u;", native, StringComparison.Ordinal);
        Assert.Contains("float2 hostPixel = _Position + vertex.Pixel;", native, StringComparison.Ordinal);
        Assert.Contains("output.Position = float4(ndc, clipDepth * perspective, perspective);", native, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "Benchmark")]
    public void GeometryLowering_OptionalFiveSampleControlComparison()
    {
        if(Environment.GetEnvironmentVariable("HLSX_GEOMETRY_BENCHMARK") != "1")
            return;

        const string quadSource = "VertexData Build(VertexData vertex) // [Vertex(Topology=Quad)]\n{\n return vertex;\n}\nfloat4 main(PixelData pixel) : SV_TARGET { return pixel.Color; }";
        const string triangleSource = "VertexData Build(VertexData vertex) // [Vertex(Topology=Triangles, Triangles=2, Position=Clip)]\n{\n vertex.ClipPosition = float4(vertex.Local, 0.5, 1.0); return vertex;\n}\nfloat4 main(PixelData pixel) : SV_TARGET { return pixel.Color; }";
        HlsxVertexDeclaration quad = Assert.IsType<HlsxVertexDeclaration>(HlsxVertexDeclarationParser.Parse(quadSource));
        HlsxVertexDeclaration triangles = Assert.IsType<HlsxVertexDeclaration>(HlsxVertexDeclarationParser.Parse(triangleSource));
        static double Measure(string source, HlsxVertexDeclaration declaration)
        {
            long begin = Stopwatch.GetTimestamp();
            for(int i = 0; i < 1000; i++)
                _ = HlsxHlslVertexSourceTransform.InjectNativeSupport(source, declaration, HlsxHlslVertexSourceTransform.ZeroToOneYUpClipConvention);
            return Stopwatch.GetElapsedTime(begin).TotalMilliseconds;
        }
        _ = Measure(quadSource, quad);
        _ = Measure(triangleSource, triangles);
        double[] quadSamples = new double[5];
        double[] triangleSamples = new double[5];
        for(int i = 0; i < 5; i++)
        {
            quadSamples[i] = Measure(quadSource, quad);
            triangleSamples[i] = Measure(triangleSource, triangles);
        }
        Array.Sort(quadSamples);
        Array.Sort(triangleSamples);
        Console.WriteLine($"Generated geometry HLSL lowering (1000 preparations, five samples): Quad median={quadSamples[2]:F3} ms, Triangles Clip median={triangleSamples[2]:F3} ms; non-gating.");
    }

}
