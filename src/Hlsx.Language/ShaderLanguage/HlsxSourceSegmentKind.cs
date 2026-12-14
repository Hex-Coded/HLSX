namespace Hlsx.Language.ShaderLanguage;

internal enum HlsxSourceSegmentKind
{
    Code = 0,
    LineComment,
    BlockComment,
    StringLiteral,
    CharacterLiteral,
    Preprocessor
}
