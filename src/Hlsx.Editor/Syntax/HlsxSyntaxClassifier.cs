namespace Hlsx.Language.Syntax;

public sealed class HlsxSyntaxClassifier : ShaderSyntaxClassifierBase
{
    public HlsxSyntaxClassifier() : base(ShaderSyntaxLanguageIds.Hlsx, enableSlangSyntax: true, enableHlsxSyntax: true) { }
}
