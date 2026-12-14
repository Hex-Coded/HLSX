namespace Hlsx.Language.ShaderLanguage;

internal static class HlsxIdentifierSyntax
{
    public static bool IsStart(char value) => value == '_' || char.IsLetter(value);
    public static bool IsPart(char value) => value == '_' || char.IsLetterOrDigit(value);
}
