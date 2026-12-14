namespace Hlsx.Language.Materials;

internal static class HlsxMaterialValueClone
{
    public static object Clone(object value) => value is Array array ? array.Clone() : value;
}
