using System.Security.Cryptography;
using System.Text;

namespace Hlsx.Language.Compilation;

public static class HlslHasher
{
    public static string Normalise(string hlsl)
    {
        if(string.IsNullOrEmpty(hlsl))
            return string.Empty;

        string text = hlsl.Replace("\r\n", "\n").Replace('\r', '\n');
        string[] lines = text.Split('\n');

        for(int i = 0; i < lines.Length; i++)
            lines[i] = lines[i].TrimEnd();

        return string.Join("\n", lines).Trim();
    }

    public static ulong Hash(string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text ?? string.Empty);
        byte[] hash;

        using(SHA256 sha = SHA256.Create())
            hash = sha.ComputeHash(bytes);

        ulong value = 14695981039346656037UL;

        for(int i = 0; i < hash.Length; i++)
        {
            value ^= hash[i];
            value *= 1099511628211UL;
        }

        return value;
    }
}