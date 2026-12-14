namespace ShaderUI.Core.Compilation.Slang;

internal static class WindowsNativeLoadDiagnostics
{
    const string RuntimeHint = "On Windows, install or repair the Microsoft Visual C++ x64 Redistributable from https://aka.ms/vc14/vc_redist.x64.exe. If it is already installed, verify the native compiler files and their architecture.";

    internal static string ForLibraryFailure(string message, int errorCode) => errorCode == 126 ? message + Environment.NewLine + RuntimeHint : message;

    internal static string ForCompilerFailure(string diagnostics, bool windows)
    {
        if(!windows || !diagnostics.Contains("failed to load downstream compiler 'dxc'", StringComparison.OrdinalIgnoreCase))
            return diagnostics;
        return diagnostics + Environment.NewLine + RuntimeHint;
    }
}
