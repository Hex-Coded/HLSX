using ShaderUI.Core.Compilation.Slang;
using Xunit;

namespace Hlsx.Cli.Tests;

public sealed class WindowsNativeLoadDiagnosticsTests
{
    [Fact]
    public void DxcLoadFailurePreservesDiagnosticAndSuggestsWindowsRuntime()
    {
        const string failure = "error[E00100]: failed to load downstream compiler 'dxc'\nerror[E52002]: pass-through compiler not found";
        string result = WindowsNativeLoadDiagnostics.ForCompilerFailure(failure, true);
        Assert.StartsWith(failure, result);
        Assert.Contains("https://aka.ms/vc14/vc_redist.x64.exe", result);
        Assert.Equal(failure, WindowsNativeLoadDiagnostics.ForCompilerFailure(failure, false));
    }

    [Fact]
    public void UnrelatedCompilerFailureDoesNotSuggestRuntimeInstall()
    {
        const string failure = "dxc: Validation failed.";
        Assert.Equal(failure, WindowsNativeLoadDiagnostics.ForCompilerFailure(failure, true));
    }

    [Fact]
    public void MissingModuleRetainsWindowsLoaderError()
    {
        const string failure = "Failed to load native Slang library (Win32 error 126).";
        string result = WindowsNativeLoadDiagnostics.ForLibraryFailure(failure, 126);
        Assert.StartsWith(failure, result);
        Assert.Contains("Visual C++ x64 Redistributable", result);
        Assert.Equal(failure, WindowsNativeLoadDiagnostics.ForLibraryFailure(failure, 193));
    }
}
