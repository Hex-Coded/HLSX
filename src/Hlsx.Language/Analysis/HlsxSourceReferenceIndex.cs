using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using Hlsx.Language.AutoParams;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Analysis;

public sealed class HlsxSourceReferenceIndex
{
    static readonly Regex CBufferPattern = new(@"\bcbuffer\b(?<header>[^\{]*)\{", RegexOptions.Compiled);
    static readonly Regex RegisterB0Pattern = new(@"\bregister\s*\(\s*b\s*0\s*\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    static readonly Regex ParameterPattern = new(@"(?<![A-Za-z0-9_])(?<type>[A-Za-z_]\w*(?:\d+x\d+)?)\s+(?<name>[A-Za-z_]\w*)\s*(?:\[[^\]]+\]\s*)?(?:=[^;]*)?;", RegexOptions.Compiled);
    readonly IReadOnlyDictionary<string, HlsxParameterReference> byName;
    readonly IReadOnlyDictionary<string, IReadOnlyList<HlsxEngineValueUsage>> engineUsagesByPath;

    public string Source { get; }
    public IReadOnlyList<HlsxParameterReference> Parameters { get; }
    public IReadOnlyList<HlsxEngineValueUsage> EngineValueUsages { get; }

    HlsxSourceReferenceIndex(string source, IReadOnlyList<HlsxParameterReference> parameters, IReadOnlyList<HlsxEngineValueUsage> engineValueUsages)
    {
        Source = source ?? "";
        Parameters = parameters ?? Array.Empty<HlsxParameterReference>();
        EngineValueUsages = engineValueUsages ?? Array.Empty<HlsxEngineValueUsage>();
        Dictionary<string, HlsxParameterReference> parameterMap = new(StringComparer.Ordinal);
        for(int i = 0; i < Parameters.Count; i++)
            if(!parameterMap.ContainsKey(Parameters[i].Name))
                parameterMap.Add(Parameters[i].Name, Parameters[i]);
        byName = new ReadOnlyDictionary<string, HlsxParameterReference>(parameterMap);
        Dictionary<string, IReadOnlyList<HlsxEngineValueUsage>> usageMap = new(StringComparer.Ordinal);
        foreach(IGrouping<string, HlsxEngineValueUsage> group in EngineValueUsages.GroupBy(usage => usage.Source.Path, StringComparer.Ordinal))
            usageMap[group.Key] = Array.AsReadOnly(group.OrderBy(usage => usage.Span.Start).ToArray());
        engineUsagesByPath = new ReadOnlyDictionary<string, IReadOnlyList<HlsxEngineValueUsage>>(usageMap);
    }

    public static HlsxSourceReferenceIndex Build(string? source) => Build(HlsxSourceScanner.CreateSnapshot(source));

    internal static HlsxSourceReferenceIndex Build(HlsxSourceSnapshot snapshot)
    {
        string source = snapshot.Source;
        if(source.Length == 0)
            return new HlsxSourceReferenceIndex(source, Array.Empty<HlsxParameterReference>(), Array.Empty<HlsxEngineValueUsage>());
        List<ParameterDeclaration> declarations = FindUserParameterDeclarations(snapshot);
        IReadOnlyList<HlsxEngineValueUsage> engineValueUsages = FindAllEngineValueUsages(snapshot, declarations);
        List<HlsxParameterReference> parameters = [];
        for(int i = 0; i < declarations.Count; i++)
        {
            ParameterDeclaration declaration = declarations[i];
            IReadOnlyList<HlsxParameterUsage> usages = FindUsages(snapshot, declaration);
            parameters.Add(new HlsxParameterReference(declaration.Name, declaration.HlslType, declaration.NameSpan, usages));
        }
        return new HlsxSourceReferenceIndex(source, new ReadOnlyCollection<HlsxParameterReference>(parameters), engineValueUsages);
    }

    public bool TryGetParameter(string? name, out HlsxParameterReference parameter)
    {
        if(!string.IsNullOrWhiteSpace(name) && byName.TryGetValue(name, out HlsxParameterReference? found))
        {
            parameter = found;
            return true;
        }
        parameter = null!;
        return false;
    }

    public bool TryGetParameterDeclarationAtOffset(int offset, out HlsxParameterReference parameter)
    {
        for(int i = 0; i < Parameters.Count; i++)
        {
            HlsxParameterReference candidate = Parameters[i];
            if(candidate.DeclarationSpan.ContainsInclusiveEnd(offset))
            {
                parameter = candidate;
                return true;
            }
        }
        parameter = null!;
        return false;
    }

    public bool TryGetEngineValueAtOffset(int offset, out HlsxEngineValueUsage usage)
    {
        for(int i = 0; i < EngineValueUsages.Count; i++)
        {
            HlsxEngineValueUsage candidate = EngineValueUsages[i];
            if(candidate.Span.Contains(offset))
            {
                usage = candidate;
                return true;
            }
        }
        usage = null!;
        return false;
    }

    public IReadOnlyList<HlsxEngineValueUsage> GetEngineValueUsages(string? path)
    {
        if(string.IsNullOrWhiteSpace(path) || !engineUsagesByPath.TryGetValue(path, out IReadOnlyList<HlsxEngineValueUsage>? usages))
            return Array.Empty<HlsxEngineValueUsage>();
        return usages;
    }

    static List<ParameterDeclaration> FindUserParameterDeclarations(HlsxSourceSnapshot snapshot)
    {
        string codeMask = snapshot.CodeMask;
        List<ParameterDeclaration> result = [];
        MatchCollection cbuffers = CBufferPattern.Matches(codeMask);
        for(int cbufferIndex = 0; cbufferIndex < cbuffers.Count; cbufferIndex++)
        {
            Match cbuffer = cbuffers[cbufferIndex];
            if(!RegisterB0Pattern.IsMatch(cbuffer.Groups["header"].Value))
                continue;
            int openBrace = cbuffer.Index + cbuffer.Length - 1;
            int closeBrace = snapshot.FindMatchingBrace(openBrace);
            if(closeBrace <= openBrace)
                continue;
            string body = codeMask.Substring(openBrace + 1, closeBrace - openBrace - 1);
            MatchCollection declarations = ParameterPattern.Matches(body);
            for(int i = 0; i < declarations.Count; i++)
            {
                Match match = declarations[i];
                Group name = match.Groups["name"];
                Group type = match.Groups["type"];
                int absoluteNameStart = openBrace + 1 + name.Index;
                result.Add(new ParameterDeclaration(name.Value, type.Value, new HlsxSourceSpan(absoluteNameStart, name.Length)));
            }
        }
        return result;
    }

    static IReadOnlyList<HlsxEngineValueUsage> FindAllEngineValueUsages(HlsxSourceSnapshot snapshot, IReadOnlyList<ParameterDeclaration> declarations)
    {
        string source = snapshot.Source;
        string codeMask = snapshot.CodeMask;
        List<HlsxEngineValueUsage> result = [];
        IReadOnlyList<HlsxEngineValueSource> sources = HlsxEngineValueCatalog.Sources;
        for(int sourceIndex = 0; sourceIndex < sources.Count; sourceIndex++)
        {
            HlsxEngineValueSource engineValue = sources[sourceIndex];
            Regex pattern = BuildEngineValuePattern(engineValue);
            MatchCollection matches = pattern.Matches(codeMask);
            for(int matchIndex = 0; matchIndex < matches.Count; matchIndex++)
            {
                Match match = matches[matchIndex];
                HlsxSourceSpan span = new(match.Index, match.Length);
                if(IsParameterDeclarationName(span, declarations) || !HlsxSourceIdentifierRewriter.IsValidReferenceStart(codeMask, match.Index) || !snapshot.IsExecutableRange(match.Index, match.Length))
                    continue;
                HlsxSourceSpan expressionSpan = FindExpressionSpan(codeMask, match.Index);
                result.Add(new HlsxEngineValueUsage(engineValue, span, expressionSpan, GetLineNumber(source, match.Index)));
            }
        }
        return Array.AsReadOnly(result.OrderBy(usage => usage.Span.Start).ThenByDescending(usage => usage.Span.Length).ToArray());
    }

    static bool IsParameterDeclarationName(HlsxSourceSpan span, IReadOnlyList<ParameterDeclaration> declarations)
    {
        for(int i = 0; i < declarations.Count; i++)
            if(span == declarations[i].NameSpan)
                return true;
        return false;
    }

    static IReadOnlyList<HlsxParameterUsage> FindUsages(HlsxSourceSnapshot snapshot, ParameterDeclaration declaration)
    {
        string source = snapshot.Source;
        string codeMask = snapshot.CodeMask;
        List<HlsxParameterUsage> result = [];
        Regex identifier = new(@"(?<![A-Za-z0-9_])" + Regex.Escape(declaration.Name) + @"(?![A-Za-z0-9_])", RegexOptions.Compiled);
        MatchCollection matches = identifier.Matches(codeMask);
        for(int i = 0; i < matches.Count; i++)
        {
            Match match = matches[i];
            HlsxSourceSpan parameterSpan = new(match.Index, match.Length);
            if(parameterSpan == declaration.NameSpan || !HlsxSourceIdentifierRewriter.IsValidReferenceStart(codeMask, match.Index) || !snapshot.IsExecutableRange(match.Index, match.Length))
                continue;
            HlsxSourceSpan expressionSpan = FindExpressionSpan(codeMask, match.Index);
            IReadOnlyList<HlsxEngineValueReference> engineValues = FindEngineValues(codeMask, expressionSpan);
            int line = GetLineNumber(source, match.Index);
            result.Add(new HlsxParameterUsage(parameterSpan, expressionSpan, line, engineValues));
        }
        return new ReadOnlyCollection<HlsxParameterUsage>(result);
    }

    static IReadOnlyList<HlsxEngineValueReference> FindEngineValues(string codeMask, HlsxSourceSpan statementSpan)
    {
        if(statementSpan.IsEmpty)
            return Array.Empty<HlsxEngineValueReference>();
        string statement = codeMask.Substring(statementSpan.Start, statementSpan.Length);
        List<HlsxEngineValueReference> result = [];
        IReadOnlyList<HlsxEngineValueSource> sources = HlsxEngineValueCatalog.Sources;
        for(int sourceIndex = 0; sourceIndex < sources.Count; sourceIndex++)
        {
            HlsxEngineValueSource engineValue = sources[sourceIndex];
            MatchCollection matches = BuildEngineValuePattern(engineValue).Matches(statement);
            for(int matchIndex = 0; matchIndex < matches.Count; matchIndex++)
            {
                Match match = matches[matchIndex];
                result.Add(new HlsxEngineValueReference(engineValue, new HlsxSourceSpan(statementSpan.Start + match.Index, match.Length)));
            }
        }
        return new ReadOnlyCollection<HlsxEngineValueReference>(result.OrderBy(value => value.Span.Start).ThenByDescending(value => value.Span.Length).ToArray());
    }

    static Regex BuildEngineValuePattern(HlsxEngineValueSource source)
    {
        string[] parts = source.Path.Split('.');
        for(int i = 0; i < parts.Length; i++)
            parts[i] = Regex.Escape(parts[i].Trim());
        string body = string.Join(@"\s*\.\s*", parts);
        string trailing = HlsxEngineValuePaths.AllowsPathMemberAccess(source.HlslType) ? "" : @"(?!\s*\.\s*[A-Za-z_])";
        return new Regex(@"(?<![A-Za-z0-9_])" + body + trailing + @"(?![A-Za-z0-9_])", RegexOptions.Compiled);
    }

    static HlsxSourceSpan FindExpressionSpan(string codeMask, int offset)
    {
        int start = Math.Clamp(offset, 0, codeMask.Length);
        int nested = 0;
        for(int i = start - 1; i >= 0; i--)
        {
            char c = codeMask[i];
            if(c is ')' or ']')
            {
                nested++;
                continue;
            }
            if(c is '(' or '[')
            {
                if(nested > 0)
                {
                    nested--;
                    continue;
                }
                start = i + 1;
                break;
            }
            if(nested == 0 && c is ',' or ';' or '{' or '}')
            {
                start = i + 1;
                break;
            }
            if(i == 0)
                start = 0;
        }

        int end = Math.Clamp(offset, 0, codeMask.Length);
        nested = 0;
        for(int i = end; i < codeMask.Length; i++)
        {
            char c = codeMask[i];
            if(c is '(' or '[')
            {
                nested++;
                continue;
            }
            if(c is ')' or ']')
            {
                if(nested > 0)
                {
                    nested--;
                    continue;
                }
                end = i;
                break;
            }
            if(nested == 0 && c is ',' or ';' or '{' or '}')
            {
                end = i;
                break;
            }
            end = i + 1;
        }
        return new HlsxSourceSpan(start, Math.Max(0, end - start));
    }

    static int GetLineNumber(string source, int offset)
    {
        int line = 1;
        int end = Math.Clamp(offset, 0, source.Length);
        for(int i = 0; i < end; i++)
            if(source[i] == '\n')
                line++;
        return line;
    }

    readonly record struct ParameterDeclaration(string Name, string HlslType, HlsxSourceSpan NameSpan);
}
