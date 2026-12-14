namespace Hlsx.Language.Editor.Intellisense;

public sealed record HlsxCompletionItem(
    string Text,
    string InsertText,
    HlsxCompletionKind Kind,
    string Language,
    string Signature = "",
    string Documentation = "");
