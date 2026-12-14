using System.Text;
using Hlsx.Language.Analysis;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Editor;

/// <summary>One verified literal parameter default; changed channels are
/// rewritten in place without normalizing the remaining source or annotations.</summary>
public sealed class HlsxInlineValueEditTarget
{
    readonly string source;
    readonly HlsxSourceSpan[] spans;
    readonly double[] values;

    public int Anchor { get; }
    public string Name { get; }
    public bool Integral { get; }
    public IReadOnlyList<double> Values { get; }
    public HlsxParamMetadata Metadata { get; }

    internal HlsxInlineValueEditTarget(string source, int anchor, string name, bool integral, HlsxSourceSpan[] spans, double[] values, HlsxParamMetadata metadata)
    {
        this.source = source;
        Anchor = anchor;
        Name = name;
        Integral = integral;
        this.spans = spans;
        this.values = values;
        Values = Array.AsReadOnly(values);
        Metadata = metadata;
    }

    public bool TryCreateEdit(string currentSource, IReadOnlyList<double> next, out HlsxSourceEdit? edit)
    {
        edit = null;
        if(currentSource != source || next.Count != values.Length)
            return false;
        int start = spans[0].Start, end = spans[^1].End;
        string expected = source[start..end];
        var replacement = new StringBuilder(expected);
        for(int i = values.Length - 1; i >= 0; i--)
        {
            double value = next[i];
            if(!double.IsFinite(value))
                return false;
            if(Integral)
            {
                if(value < int.MinValue || value > int.MaxValue || value != Math.Truncate(value))
                    return false;
            }
            else
            {
                float single = (float)value;
                if(!float.IsFinite(single))
                    return false;
                value = single;
            }
            if(Metadata.EnumOptions is { Count: > 0 } choices && (value != Math.Truncate(value) || value < 0 || value >= choices.Count))
                return false;
            if(Metadata.EnumOptions is not { Count: > 0 } && Metadata.IsBool && value is not (0d or 1d))
                return false;
            if(value == values[i])
                continue;
            HlsxSourceSpan span = spans[i];
            string token = HlsxInlineValueSourceEditor.FormatValue(value, Integral);
            char suffix = source[span.End - 1];
            if(!Integral && suffix is 'f' or 'F')
                token += suffix;
            replacement.Remove(span.Start - start, span.Length);
            replacement.Insert(span.Start - start, token);
        }
        string changed = replacement.ToString();
        if(changed == expected)
            return false;
        edit = new HlsxSourceEdit(new HlsxSourceSpan(start, end - start), expected, changed);
        return true;
    }
}
