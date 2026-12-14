using Hlsx.Language.Analysis;

namespace Hlsx.Language.ShaderLanguage;

internal static class HlsxVectorSwizzleFacts
{
    public const string PositionComponents = "xyzw";
    public const string ColorComponents = "rgba";

    public static bool TryGetVectorType(string typeName, out string scalar, out int width)
    {
        string type = HlsxSourceFunctionFacts.NormalizeTypeText(typeName);
        scalar = "";
        width = 0;
        if(type.StartsWith("vector<", StringComparison.Ordinal) && type.EndsWith(">", StringComparison.Ordinal))
        {
            int comma = type.IndexOf(',');
            if(comma <= 7 || comma != type.Length - 3 || type[comma + 1] is < '1' or > '4')
                return false;
            scalar = type[7..comma];
            width = type[comma + 1] - '0';
        }
        else if(type.Length > 1 && type[^1] is >= '1' and <= '4')
        {
            scalar = type[..^1];
            width = type[^1] - '0';
        }
        return width > 0 && IsScalarType(scalar);
    }

    static bool IsScalarType(string type) => type is
        "bool" or "int" or "uint" or "half" or "float" or "double" or
        "min10float" or "min16float" or "min12int" or "min16int" or "min16uint" or
        "int16_t" or "uint16_t" or "int32_t" or "uint32_t" or "int64_t" or "uint64_t" or "float16_t" or "float32_t" or "float64_t";

    public static string ResultType(string scalar, int length) => length == 1 ? scalar : scalar + length;

    public static bool TryGetResultType(string sourceType, string swizzle, out string resultType)
    {
        resultType = "";
        if(!TryGetVectorType(sourceType, out string scalar, out int width) || swizzle.Length is < 1 or > 4)
            return false;

        string alphabet = PositionComponents.IndexOf(swizzle[0]) >= 0 ? PositionComponents : ColorComponents;
        foreach(char component in swizzle)
        {
            int index = alphabet.IndexOf(component);
            if(index < 0 || index >= width)
                return false;
        }

        resultType = ResultType(scalar, swizzle.Length);
        return true;
    }
}
