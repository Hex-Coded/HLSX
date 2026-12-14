using System.Globalization;
using System.Text.RegularExpressions;
using Hlsx.Language.Analysis;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Editor;

/// <summary>Recognizes literal defaults in the existing HLSX user parameter
/// cbuffer. Annotations retain their established parameter-inspector meaning.</summary>
public static class HlsxInlineValueSourceEditor
{
    const string Number = @"[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]+)?[fF]?";
    static readonly Regex Scalar = new(@"\A(?<type>float|int)[ \t]+[A-Za-z_][A-Za-z0-9_]*[ \t]*=[ \t]*(?<value>" + Number + @")\z", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    static readonly Regex Vector = new(@"\A(?<type>float(?<size>[234]))[ \t]+[A-Za-z_][A-Za-z0-9_]*[ \t]*=[ \t]*\k<type>[ \t]*\([ \t]*(?<value>" + Number + @")(?:[ \t]*,[ \t]*(?<value>" + Number + @")){1,3}[ \t]*\)\z", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static IReadOnlyList<HlsxInlineValueEditTarget> FindTargets(string source)
    {
        if(source == null)
            throw new ArgumentNullException(nameof(source));
        var snapshot = HlsxSourceScanner.CreateSnapshot(source);
        if(!HlslCBufferReader.TryFindCBufferByRegister(snapshot, HlsxConventions.CBuffer.UserRegister, out var body))
            return [];
        return FindTargets(source, snapshot, HlslCBufferReader.ReadDeclarations(body));
    }

    internal static IReadOnlyList<HlsxInlineValueEditTarget> FindTargets(string source, HlsxSourceSnapshot snapshot, IReadOnlyList<HlslCBufferDeclaration> declarations)
    {
        var targets = new List<HlsxInlineValueEditTarget>();
        foreach(var declaration in declarations)
        {
            if(!declaration.HasInitializer)
                continue;
            var metadata = HlsxAnnotationParser.Parse(declaration.Comment);
            if(metadata.IsColor || metadata.Hidden)
                continue;
            string statement = declaration.Statement;
            int start = declaration.StatementStart;
            if(start < 0 || start + statement.Length > source.Length || !source.AsSpan(start, statement.Length).SequenceEqual(statement.AsSpan()) || !snapshot.IsExecutableRange(start, statement.Length))
                continue;
            Match match = Scalar.Match(statement);
            if(!match.Success)
                match = Vector.Match(statement);
            if(!match.Success)
                continue;
            bool integral = match.Groups["type"].Value == "int";
            int count = match.Groups["size"].Success ? int.Parse(match.Groups["size"].Value, CultureInfo.InvariantCulture) : 1;
            CaptureCollection tokens = match.Groups["value"].Captures;
            if(tokens.Count != count)
                continue;
            var spans = new HlsxSourceSpan[count];
            var values = new double[count];
            bool valid = true;
            for(int i = 0; i < count; i++)
            {
                Capture token = tokens[i];
                if(!TryParseValue(token.Value, integral, out values[i])) { valid = false; break; }
                spans[i] = new HlsxSourceSpan(start + token.Index, token.Length);
            }
            if(!valid)
                continue;

            // Enum and toggle hints apply only to a scalar. Do not turn an
            // unknown encoding or out-of-range choice into a different value.
            if(metadata.EnumOptions is { Count: > 0 } choices)
            {
                if(count != 1 || values[0] != Math.Truncate(values[0]) || values[0] < 0 || values[0] >= choices.Count)
                    continue;
            }
            else if(metadata.IsBool && (count != 1 || values[0] is not (0d or 1d)))
                continue;

            targets.Add(new HlsxInlineValueEditTarget(source, start + statement.Length, declaration.Name, integral, spans, values, metadata));
        }
        return targets;
    }

    public static bool TryParseValue(string text, bool integral, out double value)
    {
        value = 0;
        if(integral)
        {
            if(!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int integer))
                return false;
            value = integer;
            return true;
        }
        if(!float.TryParse(text.Trim().TrimEnd('f', 'F'), NumberStyles.Float, CultureInfo.InvariantCulture, out float single) || !float.IsFinite(single))
            return false;
        value = single;
        return true;
    }

    public static string FormatValue(double value, bool integral)
        => integral ? ((int)value).ToString(CultureInfo.InvariantCulture) : ((float)value).ToString("R", CultureInfo.InvariantCulture);
}
