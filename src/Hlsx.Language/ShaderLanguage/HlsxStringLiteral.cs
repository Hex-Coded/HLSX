using System.Globalization;
using System.Text;

namespace Hlsx.Language.ShaderLanguage;

/// <summary>Decodes authored text literals without trimming their contents or interpreting comments.</summary>
internal static class HlsxStringLiteral
{
    internal static string Format(string value)
    {
        StringBuilder encoded = new(value.Length + 2);
        encoded.Append('"');
        foreach(char character in value)
        {
            switch(character)
            {
                case '"': encoded.Append("\\\""); break;
                case '\\': encoded.Append("\\\\"); break;
                case '\n': encoded.Append("\\n"); break;
                case '\r': encoded.Append("\\r"); break;
                case '\t': encoded.Append("\\t"); break;
                default:
                    if(char.IsControl(character) || char.IsSurrogate(character))
                        encoded.Append("\\u").Append(((ushort)character).ToString("X4", CultureInfo.InvariantCulture));
                    else
                        encoded.Append(character);
                    break;
            }
        }
        return encoded.Append('"').ToString();
    }

    internal static bool TryParse(string source, out string value)
    {
        value = string.Empty;
        if(source.Length < 2 || source[0] != '"' || source[^1] != '"')
            return false;

        StringBuilder decoded = new(source.Length - 2);
        for(int i = 1; i < source.Length - 1; i++)
        {
            char character = source[i];
            if(character == '"' || char.IsControl(character))
                return false;
            if(character != '\\')
            {
                decoded.Append(character);
                continue;
            }
            if(++i >= source.Length - 1)
                return false;

            switch(source[i])
            {
                case '"': decoded.Append('"'); break;
                case '\\': decoded.Append('\\'); break;
                case 'n': decoded.Append('\n'); break;
                case 'r': decoded.Append('\r'); break;
                case 't': decoded.Append('\t'); break;
                case 'u':
                    if(i + 4 >= source.Length - 1 || !ushort.TryParse(source.Substring(i + 1, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ushort codeUnit))
                        return false;
                    decoded.Append((char)codeUnit);
                    i += 4;
                    break;
                default: return false;
            }
        }

        value = decoded.ToString();
        return true;
    }
}
