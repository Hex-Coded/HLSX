using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Analysis;

internal static class HlsxExpressionTypeFacts
{
    static readonly string[] ScalarTypes = ["float", "half", "double", "int", "uint", "bool"];

    public static string InferBinaryType(string op, string left, string right)
    {
        if(op is "==" or "!=" or "<" or "<=" or ">" or ">=" or "&&" or "||")
            return "bool";
        if(string.Equals(left, right, StringComparison.Ordinal))
            return left;
        if(TryPromoteNumeric(left, right, out string promoted))
            return promoted;
        return MergeTypes(left, right);
    }

    static bool TryPromoteNumeric(string left, string right, out string promoted)
    {
        promoted = "";
        if(!TryGetNumericShape(left, out string leftBase, out int leftWidth) || !TryGetNumericShape(right, out string rightBase, out int rightWidth))
            return false;
        if(leftWidth > 1 && rightWidth > 1 && leftWidth != rightWidth)
            return false;
        int width = Math.Max(leftWidth, rightWidth);
        string resultBase;
        if(string.Equals(leftBase, rightBase, StringComparison.Ordinal))
            resultBase = leftBase;
        else if(leftBase == "double" || rightBase == "double")
            resultBase = "double";
        else if(leftBase == "float" || rightBase == "float")
            resultBase = "float";
        else if(leftBase == "half" || rightBase == "half")
            resultBase = "half";
        else
            return false;
        promoted = width <= 1 ? resultBase : resultBase + width;
        return true;
    }

    static bool TryGetNumericShape(string type, out string scalarBase, out int width)
    {
        scalarBase = ScalarBaseType(type);
        width = 0;
        if(scalarBase.Length == 0 || scalarBase == "bool")
            return false;
        string normalized = NormalizeTypeName(type);
        width = normalized.Length == scalarBase.Length ? 1 : normalized.Length == scalarBase.Length + 1 && normalized[^1] is >= '2' and <= '4' ? normalized[^1] - '0' : 0;
        return width > 0;
    }

    public static string InferCallType(string callee, IReadOnlyList<HlsxExpressionNode> args)
    {
        string normalized = NormalizeTypeName(callee);
        if(IsKnownType(normalized))
            return normalized;
        string simple = callee;
        int dot = simple.LastIndexOf('.');
        if(dot >= 0 && dot < simple.Length - 1)
            simple = simple[(dot + 1)..];
        if(simple is "length" or "distance" or "dot")
            return "float";
        if(simple is "any" or "all")
            return "bool";
        if(args.Count == 0)
            return "";
        if(simple is "normalize" or "saturate" or "abs" or "floor" or "ceil" or "round" or "trunc" or "frac" or "sin" or "cos" or "tan" or "asin" or "acos" or "atan" or "sqrt" or "rsqrt" or "exp" or "exp2" or "log" or "log2" or "sign")
            return args[0].HlslType;
        if(simple is "min" or "max" or "pow" or "step" or "smoothstep" or "lerp" or "clamp")
            return args[0].HlslType;
        return "";
    }

    public static string InferMemberType(string baseType, string member)
    {
        if(string.IsNullOrWhiteSpace(baseType) || string.IsNullOrWhiteSpace(member))
            return "";
        if(!IsSwizzle(member))
            return "";
        string scalar = ScalarBaseType(baseType);
        if(scalar.Length == 0)
            return "";
        return member.Length == 1 ? scalar : scalar + member.Length;
    }

    static bool IsSwizzle(string member)
    {
        if(member.Length is < 1 or > 4)
            return false;
        for(int i = 0; i < member.Length; i++)
            if("xyzwrgba".IndexOf(member[i]) < 0)
                return false;
        return true;
    }

    public static string ElementType(string type) => ScalarBaseType(type);

    static string ScalarBaseType(string type)
    {
        string normalized = NormalizeTypeName(type);
        for(int i = 0; i < ScalarTypes.Length; i++)
        {
            if(string.Equals(normalized, ScalarTypes[i], StringComparison.Ordinal))
                return ScalarTypes[i];
            if(normalized.StartsWith(ScalarTypes[i], StringComparison.Ordinal) && normalized.Length == ScalarTypes[i].Length + 1 && normalized[^1] is >= '2' and <= '4')
                return ScalarTypes[i];
        }
        return "";
    }

    static bool IsKnownType(string type)
    {
        string normalized = NormalizeTypeName(type);
        if(ScalarBaseType(normalized).Length > 0)
            return true;
        if(normalized.Length < 4 || normalized[^3] is < '2' or > '4' || normalized[^2] != 'x' || normalized[^1] is < '2' or > '4')
            return false;
        foreach(string scalar in ScalarTypes)
            if(normalized.Length == scalar.Length + 3 && normalized.StartsWith(scalar, StringComparison.Ordinal))
                return true;
        return false;
    }

    static string NormalizeTypeName(string type) => (type ?? "").Trim().ToLowerInvariant();

    public static string MergeTypes(string left, string right)
    {
        if(string.IsNullOrWhiteSpace(left))
            return right ?? "";
        if(string.IsNullOrWhiteSpace(right))
            return left ?? "";
        return string.Equals(left, right, StringComparison.Ordinal) ? left : "";
    }

    public static string InferLiteralType(string text)
    {
        string value = text.Trim();
        if(value.EndsWith('u') || value.EndsWith('U'))
            return "uint";
        if(value.EndsWith('h') || value.EndsWith('H'))
            return "half";
        if(value.EndsWith('f') || value.EndsWith('F') || value.Contains('.') || value.Contains('e') || value.Contains('E'))
            return "float";
        return "int";
    }
}
