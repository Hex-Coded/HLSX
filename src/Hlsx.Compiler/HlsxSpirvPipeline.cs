namespace Hlsx.Compiler;

/// <summary>Two SPIR-V entry-point artifacts from the same native linked program. The caller owns both byte arrays.</summary>
public sealed class HlsxSpirvPipeline
{
    public string VertexEntryPoint { get; }
    public string FragmentEntryPoint { get; }
    public byte[] VertexSpirv { get; }
    public byte[] FragmentSpirv { get; }

    internal HlsxSpirvPipeline(string vertexEntryPoint, string fragmentEntryPoint, byte[] vertexSpirv, byte[] fragmentSpirv)
    {
        VertexEntryPoint = vertexEntryPoint;
        FragmentEntryPoint = fragmentEntryPoint;
        VertexSpirv = vertexSpirv;
        FragmentSpirv = fragmentSpirv;
    }
}
