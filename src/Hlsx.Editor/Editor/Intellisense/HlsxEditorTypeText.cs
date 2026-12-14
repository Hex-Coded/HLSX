namespace Hlsx.Language.Editor.Intellisense;

internal static class HlsxEditorTypeText
{
    public static string GetGenericTypeDefinition(string typeName)
    {
        string text = typeName.Trim();
        int generic = text.IndexOf('<');
        return generic < 0 ? text : text[..generic].Trim();
    }
}
