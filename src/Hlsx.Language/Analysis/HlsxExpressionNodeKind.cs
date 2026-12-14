namespace Hlsx.Language.Analysis;

public enum HlsxExpressionNodeKind
{
    Unknown,
    Literal,
    Reference,
    Unary,
    Binary,
    Conditional,
    Call,
    MemberAccess,
    Index,
    Group
}
