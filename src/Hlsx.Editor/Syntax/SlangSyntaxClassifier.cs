namespace Hlsx.Language.Syntax;

public sealed class SlangSyntaxClassifier : ShaderSyntaxClassifierBase
{
    public SlangSyntaxClassifier() : base(ShaderSyntaxLanguageIds.Slang, enableSlangSyntax: true, enableHlsxSyntax: false) { }
}
