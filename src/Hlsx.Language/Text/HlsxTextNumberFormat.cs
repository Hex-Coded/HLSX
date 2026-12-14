using System.Globalization;
using System.Text;

namespace Hlsx.Language.Text;

/// <summary>
/// The bounded decimal format used by shader-authored numeric text. The parsed
/// fields are sufficient to generate the matching integer-digit GPU routine.
/// </summary>
public sealed class HlsxTextNumberFormat
{
    // Seven scaled decimal digits fit in float's exact integer range.
    public const int MaximumScaledMagnitude = 9_999_999;
    public const int MaximumFractionDigits = 3;
    public const int MaximumIntegerDigits = 7;
    public const int MaximumLiteralLength = 64;
    public const string InvalidValueText = "--";

    HlsxTextNumberFormat(int minimumIntegerDigits, int fractionDigits, string prefix, string suffix)
    {
        MinimumIntegerDigits = minimumIntegerDigits;
        FractionDigits = fractionDigits;
        Prefix = prefix;
        Suffix = suffix;
        Scale = 1;
        for(int i = 0; i < fractionDigits; i++)
            Scale *= 10;
    }

    public int MinimumIntegerDigits { get; }
    public int FractionDigits { get; }
    public int Scale { get; }
    public string Prefix { get; }
    public string Suffix { get; }

    // A format contains exactly one zero-placeholder field and optional quoted
    // literal prefixes/suffixes. For example: 00, 0.00, 0'%', 'RAM '0.0' GB'.
    public static bool TryParse(string format, out HlsxTextNumberFormat? result)
    {
        result = null;
        if(string.IsNullOrEmpty(format))
            return false;

        int position = 0;
        if(!TryReadLiteral(format, ref position, out string prefix))
            return false;
        int minimumIntegerDigits = 0;
        while(position < format.Length && format[position] == '0')
        {
            if(++minimumIntegerDigits > MaximumIntegerDigits)
                return false;
            position++;
        }
        if(minimumIntegerDigits == 0)
            return false;

        int fractionDigits = 0;
        if(position < format.Length && format[position] == '.')
        {
            position++;
            while(position < format.Length && format[position] == '0')
            {
                if(++fractionDigits > MaximumFractionDigits)
                    return false;
                position++;
            }
            if(fractionDigits == 0)
                return false;
        }
        if(!TryReadLiteral(format, ref position, out string suffix) || position != format.Length || prefix.Length + suffix.Length > MaximumLiteralLength || minimumIntegerDigits + fractionDigits > MaximumIntegerDigits)
            return false;

        result = new HlsxTextNumberFormat(minimumIntegerDigits, fractionDigits, prefix, suffix);
        return true;
    }

    static bool TryReadLiteral(string format, ref int position, out string literal)
    {
        literal = string.Empty;
        if(position >= format.Length || format[position] != '\'')
            return true;

        position++;
        StringBuilder text = new();
        while(position < format.Length)
        {
            char character = format[position++];
            if(character == '\'')
            {
                literal = text.ToString();
                return true;
            }
            if(char.IsControl(character) || text.Length >= MaximumLiteralLength)
                return false;
            text.Append(character);
        }
        return false;
    }

    /// <summary>
    /// Reference formatter for testing and resource preparation. GPU lowering
    /// must use the same finite bounds, rounding and sign rules.
    /// </summary>
    public string FormatReference(float value)
    {
        if(float.IsNaN(value) || float.IsInfinity(value))
            return InvalidValueText;

        float scaled = Math.Abs(value) * Scale;
        if(float.IsInfinity(scaled) || scaled > MaximumScaledMagnitude)
            return InvalidValueText;

        // Do not add 0.5 to the full number: at high magnitudes that can
        // round an already integral odd value up to the next even float.
        int magnitude = (int)Math.Floor(scaled);
        if(scaled - magnitude >= 0.5f)
            magnitude++;
        if(magnitude > MaximumScaledMagnitude)
            return InvalidValueText;

        string sign = value < 0f && magnitude != 0 ? "-" : "";
        string integer = (magnitude / Scale).ToString(CultureInfo.InvariantCulture).PadLeft(MinimumIntegerDigits, '0');
        string fraction = FractionDigits == 0
            ? ""
            : "." + (magnitude % Scale).ToString(CultureInfo.InvariantCulture).PadLeft(FractionDigits, '0');
        return Prefix + sign + integer + fraction + Suffix;
    }
}
