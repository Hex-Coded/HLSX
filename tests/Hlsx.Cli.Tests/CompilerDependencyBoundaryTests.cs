using System.Reflection;
using System.Runtime.Versioning;
using Hlsx.Compiler;
using Hlsx.SpirvCross;
using Hlsx.Slang;
using Hlsx.Language.ShaderLanguage;
using Xunit;

namespace Hlsx.Cli.Tests;

public sealed class CompilerDependencyBoundaryTests
{
    [Fact]
    public void CompilerLibrariesUseRequestedFramework()
    {
#if HLSX_TEST_NETSTANDARD
        const string expected = ".NETStandard,Version=v2.1";
#else
        const string expected = ".NETCoreApp,Version=v10.0";
#endif
        foreach(var assembly in new[] { typeof(HlsxCompiler).Assembly, typeof(SlangDxbcCompiler).Assembly, typeof(SpirvCrossSampledImageTranslator).Assembly })
            Assert.Equal(expected, assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName);
    }

    [Fact]
    public void NativeCompilerDoesNotReferenceRetiredManagedDxbcDependencies()
    {
        foreach(var assembly in new[] { typeof(HlsxCompiler).Assembly, typeof(SlangDxbcCompiler).Assembly })
            Assert.DoesNotContain(assembly.GetReferencedAssemblies(), reference => reference.Name is string name && (name.StartsWith("Vortice.", StringComparison.OrdinalIgnoreCase) || name.StartsWith("SharpGen.", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void CompilerAndLanguageDoNotReferenceEditorAssemblies()
    {
        foreach (var assembly in new[] { typeof(HlsxCompiler).Assembly, typeof(HlsxConventions).Assembly })
            Assert.DoesNotContain(assembly.GetReferencedAssemblies(), reference =>
                reference.Name is "Hlsx.Editor" or "SyntaxTools" or "TextSyntax.Core");
    }
}
