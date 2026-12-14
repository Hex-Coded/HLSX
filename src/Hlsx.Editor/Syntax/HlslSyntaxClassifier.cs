namespace Hlsx.Language.Syntax;

public sealed class HlslSyntaxClassifier : ShaderSyntaxClassifierBase
{
    public HlslSyntaxClassifier() : base(ShaderSyntaxLanguageIds.Hlsl, enableSlangSyntax: false, enableHlsxSyntax: false) { }
}
