namespace Hlsx.Language.Binding;

internal static class HlsxBindingNameRules
{
    public static string ToDx11Name(string hlsxName) => hlsxName ?? "";

    public static string ToDx11TextureRegister(int slot) => slot >= 0 ? "t" + slot : "";
}