namespace Hlsx.Language.Editor.Intellisense;

internal sealed record HlsxSourceSymbol(string Name, string Type, HlsxCompletionKind Kind, string Signature)
{
    public HlsxCompletionItem ToCompletion()
    {
        string insert = Kind == HlsxCompletionKind.Function ? Name + "(" : Name;
        return new HlsxCompletionItem(Name, insert, Kind, "source", Signature.Length > 0 ? Signature : Type + " " + Name, "User-authored symbol.");
    }
}
