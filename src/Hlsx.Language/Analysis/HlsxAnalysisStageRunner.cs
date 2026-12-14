using Hlsx.Language.Diagnostics;

namespace Hlsx.Language.Analysis;

internal static class HlsxAnalysisStageRunner
{
    public static T Run<T>(string source, List<HlsxDiagnostic> diagnostics, string diagnosticCode, string failureMessage, T fallback, Func<T> stage)
    {
        if(diagnostics == null)
            throw new ArgumentNullException(nameof(diagnostics));
        if(stage == null)
            throw new ArgumentNullException(nameof(stage));

        try
        {
            return stage();
        }
        catch(Exception ex) when(IsRecoverable(ex))
        {
            diagnostics.Add(HlsxDiagnostic.Error(diagnosticCode, BuildFailureMessage(failureMessage, ex), source));
            return fallback;
        }
    }

    public static void Run(string source, List<HlsxDiagnostic> diagnostics, string diagnosticCode, string failureMessage, Action stage)
    {
        if(diagnostics == null)
            throw new ArgumentNullException(nameof(diagnostics));
        if(stage == null)
            throw new ArgumentNullException(nameof(stage));

        try
        {
            stage();
        }
        catch(Exception ex) when(IsRecoverable(ex))
        {
            diagnostics.Add(HlsxDiagnostic.Error(diagnosticCode, BuildFailureMessage(failureMessage, ex), source));
        }
    }

    static bool IsRecoverable(Exception exception) =>
        exception is not OutOfMemoryException && exception is not StackOverflowException && exception is not AccessViolationException;

    static string BuildFailureMessage(string failureMessage, Exception exception)
    {
        string prefix = string.IsNullOrWhiteSpace(failureMessage)
            ? "Source analysis stage failed"
            : failureMessage.Trim();
        string detail = string.IsNullOrWhiteSpace(exception.Message)
            ? exception.GetType().Name
            : exception.Message;
        return prefix + ": " + detail;
    }
}
