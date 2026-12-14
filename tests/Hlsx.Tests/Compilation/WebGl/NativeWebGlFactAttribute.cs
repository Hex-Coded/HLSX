using ShaderUI.Core.Compilation.Slang;
using Xunit;

namespace Hlsx.Language.Tests.Compilation.WebGl;

public sealed class NativeWebGlFactAttribute : FactAttribute
{
    public NativeWebGlFactAttribute()
    {
        if(!OperatingSystem.IsWindows() && !OperatingSystem.IsLinux())
            Skip = "The existing SPIRV-Cross native toolchain is qualified on Windows and Linux.";
        else if(Environment.GetEnvironmentVariable("HLSX_REQUIRE_NATIVE_WEBGL_TESTS") != "1" &&
            SlangNativeToolchain.FindNativeLibraryPath() is null)
            Skip = "Provision native Slang or set HLSX_REQUIRE_NATIVE_WEBGL_TESTS=1 to require native proof.";
    }
}
