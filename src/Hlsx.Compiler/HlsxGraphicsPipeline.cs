using Hlsx.Language.Vertex;

namespace Hlsx.Compiler;

/// <summary>Two entry-point artifacts from one linked compiler program. Code arrays contain target binaries or UTF-8 source; WebGL also carries its binding metadata.</summary>
public sealed class HlsxGraphicsPipeline
{
    public string VertexEntryPoint { get; }
    public string FragmentEntryPoint { get; }
    public byte[] VertexCode { get; }
    public byte[] FragmentCode { get; }
    public HlsxWebGlPipeline? WebGl { get; }
    public HlsxVertexDeclaration? GeneratedVertex { get; }
    public HlsxMeshPipelineLayout? Mesh { get; }

    internal HlsxGraphicsPipeline(string vertexEntryPoint, string fragmentEntryPoint, byte[] vertexCode, byte[] fragmentCode, HlsxWebGlPipeline? webGl, HlsxVertexDeclaration? generatedVertex, HlsxMeshPipelineLayout? mesh = null)
    {
        VertexEntryPoint = vertexEntryPoint;
        FragmentEntryPoint = fragmentEntryPoint;
        VertexCode = vertexCode;
        FragmentCode = fragmentCode;
        WebGl = webGl;
        GeneratedVertex = generatedVertex;
        Mesh = mesh;
    }
}
