using System.Text.RegularExpressions;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Multipass;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.Vertex;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;

namespace Hlsx.Language.StandardLibrary;

internal static class HlsxStandardLibraryStageValidator
{
    static readonly Regex StandardLibraryFunctionCallRegex = new(@"\b(?<ns>[A-Z][A-Za-z0-9_]*)\s*\.\s*(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*\(", RegexOptions.Compiled);

    public static void Validate(string? source, List<HlsxDiagnostic> diagnostics)
    {
        if(diagnostics == null)
            throw new ArgumentNullException(nameof(diagnostics));
        string hlsl = source ?? "";
        if(hlsl.Length == 0)
            return;
        ValidateDefaultSnapshot(HlsxSourceScanner.CreateSnapshot(hlsl), diagnostics);
    }

    internal static void ValidateDefaultSnapshot(HlsxSourceSnapshot snapshot, List<HlsxDiagnostic> diagnostics)
    {
        string hlsl = snapshot.Source;
        if(hlsl.Length == 0)
            return;
        List<HlsxDiagnostic> parseDiagnostics = [];
        HlsxPassGraph passGraph = HlsxSourceFastPrefilter.ContainsIdentifier(hlsl, "Pass", ignoreCase: true) || HlsxSourceFastPrefilter.ContainsIdentifier(hlsl, "PassTexture", ignoreCase: true) ? HlsxPassGraphParser.Parse(hlsl, parseDiagnostics) : HlsxPassGraph.Empty;
        HlsxVertexDeclaration? vertexStage = HlsxSourceFastPrefilter.ContainsIdentifier(hlsl, "Vertex", ignoreCase: true) ? HlsxVertexDeclarationParser.Parse(hlsl, parseDiagnostics) : null;
        if(parseDiagnostics.Any(static diagnostic => diagnostic.Severity == HlsxDiagnosticSeverity.Error))
            return;
        ValidateSnapshot(snapshot, passGraph, vertexStage, diagnostics);
    }

    public static void Validate(string? source, HlsxPassGraph passGraph, HlsxVertexDeclaration? vertexStage, List<HlsxDiagnostic> diagnostics)
    {
        if(diagnostics == null)
            throw new ArgumentNullException(nameof(diagnostics));
        string hlsl = source ?? "";
        if(hlsl.Length == 0)
            return;
        ValidateSnapshot(HlsxSourceScanner.CreateSnapshot(hlsl), passGraph, vertexStage, diagnostics);
    }

    static void ValidateSnapshot(HlsxSourceSnapshot snapshot, HlsxPassGraph passGraph, HlsxVertexDeclaration? vertexStage, List<HlsxDiagnostic> diagnostics)
    {
        IReadOnlyList<HlsxStandardLibraryStageFunction> functions = HlsxStandardLibraryStageReachability.Analyze(snapshot, passGraph ?? HlsxPassGraph.Empty, vertexStage);
        if(functions.Count == 0)
            return;
        ValidateCalls(snapshot, functions, diagnostics);
    }

    public static void Validate(string? source, string entryPoint, HlsxShaderStageMask stage, List<HlsxDiagnostic> diagnostics)
    {
        if(diagnostics == null)
            throw new ArgumentNullException(nameof(diagnostics));
        ValidateEntryPoint(entryPoint, stage);
        if(string.IsNullOrEmpty(source))
            return;
        ValidateExplicitSnapshot(HlsxSourceScanner.CreateSnapshot(source!), entryPoint, stage, diagnostics);
    }

    internal static void ValidateExplicitSnapshot(HlsxSourceSnapshot snapshot, string entryPoint, HlsxShaderStageMask stage, List<HlsxDiagnostic> diagnostics)
    {
        ValidateEntryPoint(entryPoint, stage);
        if(snapshot.Source.Length == 0)
            return;
        ValidateCalls(snapshot, HlsxStandardLibraryStageReachability.Analyze(snapshot, entryPoint, stage), diagnostics);
    }

    static void ValidateEntryPoint(string entryPoint, HlsxShaderStageMask stage)
    {
        if(string.IsNullOrWhiteSpace(entryPoint))
            throw new ArgumentException("An entry point is required.", nameof(entryPoint));
        if(stage is not (HlsxShaderStageMask.Vertex or HlsxShaderStageMask.Pixel or HlsxShaderStageMask.Compute))
            throw new ArgumentOutOfRangeException(nameof(stage));
    }

    static void ValidateCalls(HlsxSourceSnapshot snapshot, IReadOnlyList<HlsxStandardLibraryStageFunction> functions, List<HlsxDiagnostic> diagnostics)
    {
        string code = snapshot.CodeMask;
        if(functions.Count == 0)
            return;
        MatchCollection matches = StandardLibraryFunctionCallRegex.Matches(code);
        // Both declarations and regex matches are ordered by source position.
        int functionIndex = 0;
        for(int i = 0; i < matches.Count; i++)
        {
            Match match = matches[i];
            if(!snapshot.IsExecutableRange(match.Index, match.Length) || !AutoParams.HlsxSourceIdentifierRewriter.IsValidReferenceStart(code, match.Index))
                continue;
            string path = match.Groups["ns"].Value + "." + match.Groups["name"].Value;
            if(!HlsxStandardLibraryRegistry.TryGetSymbol(path, out HlsxStandardLibrarySymbol? symbol) || symbol?.Kind != HlsxStandardLibrarySymbolKind.Function)
                continue;
            while(functionIndex < functions.Count && functions[functionIndex].BodyClose <= match.Index)
                functionIndex++;
            if(functionIndex == functions.Count)
                break;
            HlsxStandardLibraryStageFunction owner = functions[functionIndex];
            if(match.Index <= owner.BodyOpen || owner.Stages == HlsxShaderStageMask.None)
                continue;
            int argumentCount = HlsxStandardLibraryTransform.CountCallArguments(code, match.Index + match.Length - 1);
            if(argumentCount < 0)
                continue;
            HlsxStandardLibraryOverload? representative = null;
            HlsxShaderStageMask availableStages = HlsxShaderStageMask.None;
            foreach(HlsxStandardLibraryOverload overload in symbol.Overloads)
            {
                if(overload.ParameterCount != argumentCount)
                    continue;
                representative ??= overload;
                availableStages |= GetAvailableStages(overload);
            }
            HlsxShaderStageMask invalidStages = owner.Stages & (HlsxShaderStageMask.Vertex | HlsxShaderStageMask.Pixel | HlsxShaderStageMask.Compute) & ~availableStages;
            if(representative == null || invalidStages == HlsxShaderStageMask.None)
                continue;
            int start = match.Groups["ns"].Index;
            int end = match.Groups["name"].Index + match.Groups["name"].Length;
            string message = BuildDiagnosticMessage(symbol, representative, invalidStages);
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.StandardLibraryStageUnavailable, message, snapshot.Source, start, System.Math.Max(1, end - start), path));
        }
    }

    static string BuildDiagnosticMessage(HlsxStandardLibrarySymbol symbol, HlsxStandardLibraryOverload overload, HlsxShaderStageMask invalidStages)
    {
        string stages = HlsxStandardLibraryApplicabilityFormatter.FormatStages(invalidStages);
        string allowed = HlsxStandardLibraryApplicabilityFormatter.FormatStages(overload.AllowedStages);
        string capabilities = HlsxStandardLibraryApplicabilityFormatter.FormatCapabilities(overload.RequiredCapabilities);
        string message = $"HLSX standard-library overload '{overload.Signature}' is not available in {stages}-reachable code. Allowed stages: {allowed}.";
        if(capabilities.Length > 0)
            message += $" Required capability: {capabilities}.";
        HlsxStandardLibraryOverload? alternative = symbol.Overloads.FirstOrDefault(candidate => candidate.ParameterCount != overload.ParameterCount && (GetAvailableStages(candidate) & invalidStages) == invalidStages);
        if(alternative != null)
            message += $" Use '{alternative.Signature}' when that overload matches the intended operation.";
        return message;
    }

    static HlsxShaderStageMask GetAvailableStages(HlsxStandardLibraryOverload overload)
    {
        HlsxShaderStageMask stages = HlsxShaderStageMask.None;
        if((overload.RequiredCapabilities & ~HlsxShaderCapability.Derivatives) == 0)
            stages |= HlsxShaderStageMask.Pixel;
        if(overload.RequiredCapabilities == HlsxShaderCapability.None)
            stages |= HlsxShaderStageMask.Vertex | HlsxShaderStageMask.Compute;
        return overload.AllowedStages & stages;
    }
}
