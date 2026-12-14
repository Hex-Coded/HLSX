namespace Hlsx.Language.Editor;

public sealed record HlsxEditorSyntaxPalette(
    string Foreground,
    string Comment,
    string String,
    string Number,
    string Keyword,
    string Type,
    string Builtin,
    string Preprocessor,
    string Semantic,
    string Register,
    string Swizzle,
    string AttributeTag,
    string AttributeArgument,
    string AttributeNumber,
    string AttributeBracket)
{
    public static HlsxEditorSyntaxPalette Dark { get; } = new(
        Foreground: "#D2DCEB",
        Comment: "#008040",
        String: "#FF9E64",
        Number: "#00A922",
        Keyword: "#9966FF",
        Type: "#1064DF",
        Builtin: "#FF8C42",
        Preprocessor: "#BB86FC",
        Semantic: "#993232",
        Register: "#993232",
        Swizzle: "#4EC9B0",
        AttributeTag: "#9966FF",
        AttributeArgument: "#CE9178",
        AttributeNumber: "#B5CEA8",
        AttributeBracket: "#C8C8D2");
}
