namespace Hlsx.Language.Editor.Intellisense;

public sealed record HlsxCompletionResult(int ReplacementStart, IReadOnlyList<HlsxCompletionItem> Items);
