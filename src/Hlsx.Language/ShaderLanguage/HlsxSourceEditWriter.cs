using System.Text;

namespace Hlsx.Language.ShaderLanguage;

internal static class HlsxSourceEditWriter
{
    public static bool TryApply(string source, IReadOnlyList<HlsxSourceReplacement> edits, out string rewritten)
    {
        rewritten = source;
        if(edits.Count == 0)
            return true;

        HlsxSourceReplacement[] ordered = edits.OrderByDescending(edit => edit.Start).ToArray();
        int previous = source.Length;
        foreach(HlsxSourceReplacement edit in ordered)
        {
            if(edit.Start < 0 || edit.End < edit.Start || edit.End > previous)
                return false;
            previous = edit.Start;
        }

        StringBuilder result = new(source.Length);
        int cursor = 0;
        for(int i = ordered.Length - 1; i >= 0; i--)
        {
            HlsxSourceReplacement edit = ordered[i];
            result.Append(source, cursor, edit.Start - cursor).Append(edit.Value);
            cursor = edit.End;
        }
        result.Append(source, cursor, source.Length - cursor);
        rewritten = result.ToString();
        return true;
    }
}
