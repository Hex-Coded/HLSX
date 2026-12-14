using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using Hlsx.Language.Analysis;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Editor;

/// <summary>Finds explicitly color-annotated user cbuffer defaults. Does not
/// evaluate expressions or infer that ordinary vector constructors are colors.</summary>
public static class HlsxColorSourceEditor
{
    const string Number = @"(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]+)?[fF]?";
    static readonly Regex LiteralDeclaration = new(@"\Afloat(?<size>[34])\s+[A-Za-z_][A-Za-z0-9_]*\s*=\s*float\k<size>\s*\(\s*(?<channel>" + Number + @")(?:\s*,\s*(?<channel>" + Number + @")){2,3}\s*\)\z", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static IReadOnlyList<HlsxColorEditTarget> FindTargets(string source)
    {
        if(source is null)
            throw new ArgumentNullException(nameof(source));
        var snapshot = HlsxSourceScanner.CreateSnapshot(source);
        if(!HlslCBufferReader.TryFindCBufferByRegister(snapshot, HlsxConventions.CBuffer.UserRegister, out var body))
            return [];
        return FindTargets(source, snapshot, HlslCBufferReader.ReadDeclarations(body));
    }

    internal static IReadOnlyList<HlsxColorEditTarget> FindTargets(string source, HlsxSourceSnapshot snapshot, IReadOnlyList<HlslCBufferDeclaration> declarations)
    {
        var targets = new List<HlsxColorEditTarget>();
        foreach(var declaration in declarations)
        {
            if(!declaration.HasInitializer || !HlsxAnnotationParser.Parse(declaration.Comment).IsColor)
                continue;
            int start = declaration.StatementStart;
            string statement = declaration.Statement;
            if(start < 0 || start + statement.Length > source.Length || !source.AsSpan(start, statement.Length).SequenceEqual(statement.AsSpan()) || !snapshot.IsExecutableRange(start, statement.Length))
                continue;
            Match match = LiteralDeclaration.Match(statement);
            if(!match.Success)
                continue;
            int count = match.Groups["size"].Value == "3" ? 3 : 4;
            CaptureCollection channels = match.Groups["channel"].Captures;
            if(channels.Count != count)
                continue;
            var spans = new HlsxSourceSpan[count];
            var values = new float[count];
            bool valid = true;
            for(int i = 0; i < count; i++)
            {
                Capture token = channels[i];
                if(!float.TryParse(token.Value.TrimEnd('f', 'F'), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) || !float.IsFinite(value) || value < 0 || (i == 3 && value > 1))
                { valid = false; break; }
                spans[i] = new HlsxSourceSpan(start + token.Index, token.Length);
                values[i] = value;
            }
            if(valid)
                targets.Add(new HlsxColorEditTarget(source, start + match.Length, spans, values));
        }
        return targets;
    }
}

/// <summary>Immutable source-backed target for a single RGB or RGBA constructor.</summary>
public sealed class HlsxColorEditTarget
{
    readonly string source;
    readonly HlsxSourceSpan[] channels;
    readonly float[] values;
    public int End { get; }
    public bool HasAlpha => channels.Length == 4;
    public Vector4 InitialColor => new(values[0], values[1], values[2], HasAlpha ? values[3] : 1f);

    internal HlsxColorEditTarget(string source, int end, HlsxSourceSpan[] channels, float[] values)
    {
        this.source = source;
        End = end;
        this.channels = channels;
        this.values = values;
    }

    public bool TryCreateEdit(string currentSource, Vector4 color, out HlsxSourceEdit? edit)
    {
        edit = null;
        if(!string.Equals(source, currentSource, StringComparison.Ordinal))
            return false;
        float[] next = HasAlpha ? [color.X, color.Y, color.Z, color.W] : [color.X, color.Y, color.Z];
        if(next.Where((value, index) => !float.IsFinite(value) || value < 0 || (index == 3 && value > 1)).Any() || values.SequenceEqual(next))
            return false;
        int start = channels[0].Start;
        int end = channels[^1].End;
        string expected = source[start..end];
        var replacement = new StringBuilder(expected);
        for(int i = channels.Length - 1; i >= 0; i--)
        {
            if(values[i] == next[i])
                continue;
            var span = channels[i];
            string token = next[i].ToString("R", CultureInfo.InvariantCulture);
            char suffix = source[span.End - 1];
            if(suffix is 'f' or 'F')
                token += suffix;
            replacement.Remove(span.Start - start, span.Length);
            replacement.Insert(span.Start - start, token);
        }
        edit = new HlsxSourceEdit(new HlsxSourceSpan(start, end - start), expected, replacement.ToString());
        return true;
    }
}
