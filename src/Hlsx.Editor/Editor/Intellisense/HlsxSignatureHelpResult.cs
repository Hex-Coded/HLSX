namespace Hlsx.Language.Editor.Intellisense;

public sealed record HlsxSignatureHelpResult(string FunctionName, int ArgumentIndex, IReadOnlyList<string> Signatures, string Documentation);
