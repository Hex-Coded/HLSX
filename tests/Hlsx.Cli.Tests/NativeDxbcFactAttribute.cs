using Xunit;

namespace Hlsx.Cli.Tests;

public sealed class NativeDxbcFactAttribute : FactAttribute
{
    public NativeDxbcFactAttribute()
    {
        Skip = !OperatingSystem.IsWindows()
            ? "DXBC emission requires Windows."
            : new NativeSlangFactAttribute().Skip;
    }
}
