using ShaderUI.Core.Compilation.Slang;
using Xunit;

namespace Hlsx.Cli.Tests;

public sealed class NativeDxilFactAttribute : FactAttribute
{
    public NativeDxilFactAttribute()
    {
        if(Environment.GetEnvironmentVariable("HLSX_REQUIRE_CLI_DXIL_TESTS") == "1") return;
        string? library = SlangNativeToolchain.FindNativeLibraryPath();
        if(library is null || SlangNativeToolchain.FindDxcDirectory(library) is null)
            Skip = "Provision Slang and DXC, or set HLSX_REQUIRE_CLI_DXIL_TESTS=1 to require native DXIL proof.";
    }
}
