namespace Hlsx.SpirvCross;

public interface ISpirvToWebGlTranslator
{
    SpirvToWebGlTranslation TranslateFragment(byte[] fragmentSpirv);
    SpirvToWebGlTranslation TranslateVertexFragment(byte[] vertexSpirv, byte[] fragmentSpirv);
}
