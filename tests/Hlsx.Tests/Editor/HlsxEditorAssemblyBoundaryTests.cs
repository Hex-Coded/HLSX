using Hlsx.Language.Editor.Intellisense;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.Syntax;
using SyntaxTools;
using Xunit;

namespace Hlsx.Tests.Editor;

public sealed class HlsxEditorAssemblyBoundaryTests
{
    [Fact]
    public void EditorUsesLanguageAndGenericContractsWithoutReverseDependency()
    {
        var language = typeof(HlsxConventions).Assembly;
        var editor = typeof(HlsxEditorIntellisenseService).Assembly;
        Assert.Equal("Hlsx.Language", language.GetName().Name);
        Assert.Equal("Hlsx.Editor", editor.GetName().Name);
        Assert.Same(editor, typeof(HlsxSyntaxClassifier).Assembly);
        Assert.DoesNotContain(language.GetReferencedAssemblies(), reference =>
            reference.Name is "SyntaxTools" or "TextSyntax.Core" or "Hlsx.Editor");
        Assert.Contains(editor.GetReferencedAssemblies(), reference => reference.Name == "Hlsx.Language");
        Assert.Contains(editor.GetReferencedAssemblies(), reference => reference.Name == "SyntaxTools");
        Assert.DoesNotContain(editor.GetReferencedAssemblies(), reference =>
            reference.Name is "Hlsx.Compiler" or "Hlsx.Slang" or "Hlsx.SpirvCross" or "TextSyntax.Core");
    }

    [Fact]
    public async Task ShaderClassifiersPreserveLanguageIdentityAndScopes()
    {
        foreach (var classifier in new ISyntaxClassifier[] { new HlsxSyntaxClassifier(), new HlslSyntaxClassifier(), new SlangSyntaxClassifier() })
        {
            var snapshot = await classifier.ClassifyAsync(new SyntaxClassificationRequest("float4 main() { return 1; }", 1));
            Assert.Equal(classifier.LanguageId, snapshot.LanguageId);
            Assert.Contains(snapshot.Spans, span => span.Scope.Value == "type.builtin.hlsl");
        }
        Assert.Equal("hlsx", new HlsxSyntaxClassifier().LanguageId);
        Assert.Equal("hlsl", new HlslSyntaxClassifier().LanguageId);
        Assert.Equal("slang", new SlangSyntaxClassifier().LanguageId);
    }
}
