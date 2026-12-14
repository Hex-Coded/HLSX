using ShaderUI.Core.Compilation.Slang;
using Xunit;

namespace Hlsx.Cli.Tests;

public sealed class NativeSlangFactAttribute : FactAttribute
{
    public NativeSlangFactAttribute()
    {
        if(Environment.GetEnvironmentVariable("HLSX_REQUIRE_CLI_NATIVE_TESTS") != "1" && SlangNativeToolchain.FindNativeLibraryPath() == null)
            Skip = "Provision the native Slang runtime, or set HLSX_REQUIRE_CLI_NATIVE_TESTS=1 to require native proof.";
    }
}
