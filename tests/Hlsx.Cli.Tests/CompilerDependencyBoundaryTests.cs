using Hlsx.Compiler;
using Hlsx.Language.ShaderLanguage;
using Xunit;

namespace Hlsx.Cli.Tests;

public sealed class CompilerDependencyBoundaryTests
{
    [Fact]
    public void CompilerAndLanguageDoNotReferenceEditorAssemblies()
    {
        foreach (var assembly in new[] { typeof(HlsxCompiler).Assembly, typeof(HlsxConventions).Assembly })
            Assert.DoesNotContain(assembly.GetReferencedAssemblies(), reference =>
                reference.Name is "Hlsx.Editor" or "SyntaxTools" or "TextSyntax.Core");
    }
}
