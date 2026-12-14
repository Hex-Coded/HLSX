using System.Text;
using System.Text.RegularExpressions;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.StandardLibrary;

public static class HlsxStandardLibraryTransform
{
    public static string Rewrite(string source) => RewriteCore(source, null, HlsxShaderStageMask.None);

    /// <summary>Rewrites standard-library references for an explicitly selected ordinary shader entry point.</summary>
    public static string Rewrite(string source, string entryPoint, HlsxShaderStageMask stage)
    {
        if(string.IsNullOrWhiteSpace(entryPoint))
            throw new ArgumentException("An entry point is required.", nameof(entryPoint));
        return RewriteCore(source, entryPoint, stage);
    }

    /// <summary>Rewrites one graphics source using both explicitly selected roots.</summary>
    public static string RewriteGraphicsPipeline(string source, string vertexEntryPoint, string fragmentEntryPoint)
    {
        if(string.IsNullOrWhiteSpace(vertexEntryPoint))
            throw new ArgumentException("An entry point is required.", nameof(vertexEntryPoint));
        if(string.IsNullOrWhiteSpace(fragmentEntryPoint))
            throw new ArgumentException("An entry point is required.", nameof(fragmentEntryPoint));
        return RewriteCore(source, fragmentEntryPoint, HlsxShaderStageMask.Pixel, vertexEntryPoint);
    }

    /// <summary>Checks standard-library applicability for the selected entry point, independently of default graphics roots.</summary>
    public static IReadOnlyList<HlsxDiagnostic> ValidateEntryPointStage(string? source, string entryPoint, HlsxShaderStageMask stage)
    {
        List<HlsxDiagnostic> diagnostics = [];
        HlsxStandardLibraryStageValidator.Validate(source, entryPoint, stage, diagnostics);
        return diagnostics.AsReadOnly();
    }

    static string RewriteCore(string source, string? entryPoint, HlsxShaderStageMask stage, string? vertexEntryPoint = null)
    {
        source ??= "";

        List<HlsxDiagnostic> validationDiagnostics = [];
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        ValidateSnapshot(snapshot, validationDiagnostics);
        if(entryPoint == null)
            HlsxStandardLibraryStageValidator.ValidateDefaultSnapshot(snapshot, validationDiagnostics);
        else
            HlsxStandardLibraryStageValidator.ValidateExplicitSnapshot(snapshot, entryPoint, stage, validationDiagnostics);
        if(vertexEntryPoint != null)
            HlsxStandardLibraryStageValidator.ValidateExplicitSnapshot(snapshot, vertexEntryPoint, HlsxShaderStageMask.Vertex, validationDiagnostics);
        HlsxDiagnostic? validationError = validationDiagnostics.FirstOrDefault(static diagnostic => diagnostic.Severity == HlsxDiagnosticSeverity.Error);
        if(validationError != null)
            throw new InvalidOperationException(validationError.ToString());

        HashSet<string> requestedPaths = new(StringComparer.Ordinal);
        Dictionary<string, HashSet<int>> requestedOverloads = new(StringComparer.Ordinal);
        string rewritten = HlsxStandardLibraryReferenceProcessor.Rewrite(source, requestedPaths, requestedOverloads);
        if(requestedPaths.Count == 0)
            return rewritten;

        rewritten = HlsxBoolToFloatNormalizer.Normalize(rewritten);
        IReadOnlyList<HlsxStandardLibrarySymbol> emissionOrder = HlsxStandardLibraryDependencyPlanner.ResolveEmissionOrder(HlsxStandardLibraryRegistry.All, requestedPaths);
        return HlsxStandardLibraryEmitter.BuildPrefix(emissionOrder, requestedOverloads) + rewritten;
    }

    public static bool TryFindUnrewrittenReference(string? source, out string reference)
    {
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source ?? "");
        return HlsxStandardLibraryReferenceProcessor.TryFindUnrewrittenReference(snapshot, out reference);
    }

    public static bool ContainsUnrewrittenReferences(string? source) => TryFindUnrewrittenReference(source, out _);

    internal static void Validate(string? source, List<HlsxDiagnostic> diagnostics)
    {
        if(diagnostics == null)
            throw new ArgumentNullException(nameof(diagnostics));
        string hlsl = source ?? "";
        if(hlsl.Length == 0)
            return;

        ValidateSnapshot(HlsxSourceScanner.CreateSnapshot(hlsl), diagnostics);
    }

    static void ValidateSnapshot(HlsxSourceSnapshot snapshot, List<HlsxDiagnostic> diagnostics)
    {
        if(snapshot.Source.Length == 0)
            return;
        HashSet<string> requestedPaths = new(StringComparer.Ordinal);
        HlsxStandardLibraryReferenceProcessor.Validate(snapshot, requestedPaths, diagnostics);
        if(requestedPaths.Count == 0)
            return;

        IReadOnlyList<HlsxStandardLibrarySymbol> emissionOrder = HlsxStandardLibraryDependencyPlanner.ResolveEmissionOrder(HlsxStandardLibraryRegistry.All, requestedPaths);
        HlsxStandardLibraryGeneratedNameValidator.Validate(snapshot, emissionOrder, diagnostics);
    }

    internal static int CountCallArguments(string codeMask, int openParen) => HlsxStandardLibraryReferenceProcessor.CountCallArguments(codeMask, openParen);

    internal static IReadOnlyList<HlsxStandardLibrarySymbol> ResolveEmissionOrder(IReadOnlyList<HlsxStandardLibrarySymbol> symbols, IEnumerable<string> requestedPaths) => HlsxStandardLibraryDependencyPlanner.ResolveEmissionOrder(symbols, requestedPaths);
}
