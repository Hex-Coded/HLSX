namespace Hlsx.Language.Files;

public static class HlsxFileTypes
{
    public const string HlsxExtension = ".hlsx";
    public const string HlslExtension = ".hlsl";
    public const string PreferredShaderTextExtension = HlsxExtension;

    public static bool IsHlsxFile(string? path) => HasExtension(path, HlsxExtension);

    public static bool IsHlslFile(string? path) => HasExtension(path, HlslExtension);

    public static bool IsShaderTextFile(string? path) => IsHlsxFile(path) || IsHlslFile(path);

    public static string? GetAlternateShaderTextPath(string? path)
    {
        if(string.IsNullOrWhiteSpace(path))
            return null;

        if(IsHlslFile(path))
            return Path.ChangeExtension(path, HlsxExtension);

        if(IsHlsxFile(path))
            return Path.ChangeExtension(path, HlslExtension);

        return null;
    }

    public static string NormalizeExtension(string? extension)
    {
        if(string.IsNullOrWhiteSpace(extension))
            return "";

        extension = extension.Trim();

        if(!extension.StartsWith("."))
            extension = "." + extension;

        return extension.ToLowerInvariant();
    }

    public static bool HasExtension(string? path, string extension)
    {
        if(string.IsNullOrWhiteSpace(path))
            return false;

        string actual = Path.GetExtension(path);
        string expected = NormalizeExtension(extension);

        return !string.IsNullOrWhiteSpace(actual) && !string.IsNullOrWhiteSpace(expected) && string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
    }
}