using System.Globalization;
using System.Numerics;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;

namespace Hlsx.Language.ShaderLanguage;

public static class HlslValueParser
{
    public static string NormalizeType(string type)
    {
        string normalized = type.Trim().ToLowerInvariant();
        return normalized switch
        {
            C.Types.Half => C.Types.Float,
            C.Types.Half2 => C.Types.Float2,
            C.Types.Half3 => C.Types.Float3,
            C.Types.Half4 => C.Types.Float4,
            _ => normalized
        };
    }

    public static int EstimateSizeInBytes(string type) => NormalizeType(type) switch
    {
        C.Types.Float => 4,
        C.Types.Int => 4,
        C.Types.UInt => 4,
        C.Types.Bool => 4,
        C.Types.Float2 => 8,
        C.Types.Int2 => 8,
        C.Types.Float3 => 12,
        C.Types.Int3 => 12,
        C.Types.Float4 => 16,
        C.Types.Int4 => 16,
        C.Types.String => 0,
        _ => 4
    };

    public static string FormatStringLiteral(string value) => HlsxStringLiteral.Format(value);

    public static object ParseDefaultValue(string type, string text) => TryParseInitializer(type, text, out object? value) ? value : GetZeroValue(type);

    public static object GetZeroValue(string type) => NormalizeType(type) switch
    {
        C.Types.Float => 0f,
        C.Types.Int => 0,
        C.Types.UInt => 0,
        C.Types.Bool => false,
        C.Types.Float2 => Vector2.Zero,
        C.Types.Int2 => Vector2.Zero,
        C.Types.Float3 => Vector3.Zero,
        C.Types.Int3 => Vector3.Zero,
        C.Types.Float4 => Vector4.Zero,
        C.Types.Int4 => Vector4.Zero,
        C.Types.String => string.Empty,
        _ => 0f
    };

    public static bool TryCoerceToParameterType(string paramType, object parsed, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out object? value)
    {
        value = null;
        paramType = NormalizeType(paramType);

        switch(paramType)
        {
            case C.Types.String:
                if(parsed is string text) { value = text; return true; }
                return false;

            case C.Types.Float:
                if(parsed is float f0) { value = f0; return true; }
                if(parsed is int i0) { value = (float)i0; return true; }
                if(parsed is double d0) { value = (float)d0; return true; }
                return false;

            case C.Types.Int:
                if(parsed is int i1) { value = i1; return true; }
                if(parsed is float f1) { value = (int)f1; return true; }
                if(parsed is double d1) { value = (int)d1; return true; }
                return false;

            case C.Types.UInt:
                if(parsed is int iu) { value = Math.Max(0, iu); return true; }
                if(parsed is float fu) { value = Math.Max(0, (int)fu); return true; }
                if(parsed is double du) { value = Math.Max(0, (int)du); return true; }
                return false;

            case C.Types.Bool:
                if(parsed is bool b) { value = b; return true; }
                if(parsed is int ib) { value = ib != 0; return true; }
                if(parsed is float fb) { value = fb >= 0.5f; return true; }
                if(parsed is double db) { value = db >= 0.5; return true; }
                return false;

            case C.Types.Float2:
            case C.Types.Int2:
                if(parsed is Vector2 v2) { value = v2; return true; }
                if(parsed is float sf2) { value = new Vector2(sf2, sf2); return true; }
                if(parsed is int si2) { value = new Vector2(si2, si2); return true; }
                return false;

            case C.Types.Float3:
            case C.Types.Int3:
                if(parsed is Vector3 v3) { value = v3; return true; }
                if(parsed is float sf3) { value = new Vector3(sf3, sf3, sf3); return true; }
                if(parsed is int si3) { value = new Vector3(si3, si3, si3); return true; }
                return false;

            case C.Types.Float4:
            case C.Types.Int4:
                if(parsed is Vector4 v4) { value = v4; return true; }
                if(parsed is float sf4) { value = new Vector4(sf4, sf4, sf4, sf4); return true; }
                if(parsed is int si4) { value = new Vector4(si4, si4, si4, si4); return true; }
                return false;
        }

        return false;
    }

    public static bool TryParseInitializer(string type, string expr, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out object? value)
    {
        value = null;
        type = NormalizeType(type);
        expr = expr.Trim();

        if(type == C.Types.String)
        {
            if(!HlsxStringLiteral.TryParse(expr, out string text))
                return false;
            value = text;
            return true;
        }

        if(type == C.Types.Float)
        {
            if(TryParseFloat(expr, out float f)) { value = f; return true; }
            return false;
        }

        if(type == C.Types.Int)
        {
            if(TryParseInt(expr, out int i)) { value = i; return true; }
            if(TryParseFloat(expr, out float f)) { value = (int)f; return true; }
            return false;
        }

        if(type == C.Types.UInt)
        {
            if(TryParseInt(expr, out int i)) { value = Math.Max(0, i); return true; }
            if(TryParseFloat(expr, out float f)) { value = Math.Max(0, (int)f); return true; }
            return false;
        }

        if(type == C.Types.Bool)
        {
            if(TryParseBool(expr, out bool b)) { value = b; return true; }
            if(TryParseInt(expr, out int i)) { value = i != 0; return true; }
            if(TryParseFloat(expr, out float f)) { value = f >= 0.5f; return true; }
            return false;
        }

        int dimension = type switch
        {
            C.Types.Float2 or C.Types.Int2 => 2,
            C.Types.Float3 or C.Types.Int3 => 3,
            C.Types.Float4 or C.Types.Int4 => 4,
            _ => 0
        };

        if(dimension == 0)
            return false;

        bool integer = type is C.Types.Int2 or C.Types.Int3 or C.Types.Int4;
        return TryParseVectorInitializer(expr, dimension, integer, out value);
    }

    static bool TryParseVectorInitializer(string expr, int dimension, bool integer, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out object? value)
    {
        value = null;
        Span<float> components = stackalloc float[dimension];
        if(!TryParseVector(expr, components))
        {
            if(!integer && TryParseFloat(expr, out float scalar))
                components.Fill(scalar);
            else if(TryParseInt(expr, out int number))
                components.Fill(number);
            else
                return false;
        }

        value = dimension switch
        {
            2 => (object)new Vector2(components[0], components[1]),
            3 => new Vector3(components[0], components[1], components[2]),
            4 => new Vector4(components[0], components[1], components[2], components[3]),
            _ => throw new ArgumentOutOfRangeException(nameof(dimension))
        };
        return true;
    }

    public static bool TryParseFloat(string text, out float value) => TryParseFloat(text.AsSpan(0, text.Length), out value);

    static bool TryParseFloat(ReadOnlySpan<char> text, out float value)
    {
        text = text.Trim();

        if(text.Length > 0 && text[^1] is 'f' or 'F')
            text = text[..^1];

        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    public static bool TryParseInt(string text, out int value) => TryParseInt(text.AsSpan(0, text.Length), out value);

    static bool TryParseInt(ReadOnlySpan<char> text, out int value) => int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

    public static bool TryParseBool(string text, out bool value) => bool.TryParse(text.Trim(), out value);

    static bool TryParseVector(string expr, Span<float> components)
    {
        int open = expr.IndexOf('(');
        int close = expr.LastIndexOf(')');

        if(open < 0 || close <= open)
            return false;

        ReadOnlySpan<char> remaining = expr.AsSpan(open + 1, close - open - 1);
        int count = 0;
        while(!remaining.IsEmpty)
        {
            int comma = remaining.IndexOf(',');
            ReadOnlySpan<char> component = (comma < 0 ? remaining : remaining[..comma]).Trim();
            if(!component.IsEmpty)
            {
                if(count >= components.Length)
                    return false;

                if(!TryParseFloat(component, out components[count]))
                {
                    if(!TryParseInt(component, out int number))
                        return false;
                    components[count] = number;
                }
                count++;
            }

            if(comma < 0)
                break;
            remaining = remaining[(comma + 1)..];
        }

        return count == components.Length;
    }
}