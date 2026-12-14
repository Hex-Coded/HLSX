using Hlsx.Language.Editor;
using Xunit;

namespace Hlsx.Tests.Editor;

public sealed class HlsxSyntaxCatalogTests
{
    [Fact]
    public void Catalog_ContainsHlsxAndModernHlslTokens()
    {
        Assert.Contains("Time", HlsxSyntaxCatalog.EngineRoots);
        Assert.Contains("Math", HlsxSyntaxCatalog.StandardLibraryNamespaces);
        Assert.Contains("Warp", HlsxSyntaxCatalog.StandardLibraryNamespaces);
        Assert.Contains("Color", HlsxSyntaxCatalog.AnnotationTags);
        Assert.Contains("LayoutUnit", HlsxSyntaxCatalog.AnnotationTags);
        Assert.Contains("AuthoringResolution", HlsxSyntaxCatalog.AnnotationTags);
        Assert.Contains("LayoutString", HlsxSyntaxCatalog.AnnotationTags);
        Assert.Contains("FontFamily", HlsxSyntaxCatalog.AnnotationTags);
        Assert.DoesNotContain("WindowCapture", HlsxSyntaxCatalog.AnnotationTags);
        Assert.Contains("UnityRender", HlsxSyntaxCatalog.AnnotationTags);
        Assert.Contains("typealias", HlsxSyntaxCatalog.SlangKeywords);
        Assert.Contains("extension", HlsxSyntaxCatalog.SlangKeywords);
        Assert.Contains("numthreads", HlsxSyntaxCatalog.HlslAttributes);
        Assert.Contains("Texture2DMS", HlsxSyntaxCatalog.Types);
        Assert.Contains("VertexData", HlsxSyntaxCatalog.AuthoringTypes);
        Assert.Contains("PixelData", HlsxSyntaxCatalog.AuthoringTypes);
        Assert.Contains("InstanceData", HlsxSyntaxCatalog.AuthoringTypes);
        Assert.Contains("WorleyResult", HlsxSyntaxCatalog.AuthoringTypes);
        Assert.DoesNotContain("UVCell", HlsxSyntaxCatalog.AuthoringTypes);
        Assert.Contains("VertexData", HlsxSyntaxCatalog.Types);
        Assert.Contains("PixelData", HlsxSyntaxCatalog.Types);
        Assert.Contains("InstanceData", HlsxSyntaxCatalog.Types);
        Assert.Contains("WorleyResult", HlsxSyntaxCatalog.Types);
        Assert.DoesNotContain("UVCell", HlsxSyntaxCatalog.Types);
        Assert.Contains("atan2", HlsxSyntaxCatalog.Intrinsics);
        Assert.Contains("linear", HlsxSyntaxCatalog.Keywords);
        Assert.Contains("point", HlsxSyntaxCatalog.Keywords);
        Assert.Contains("line", HlsxSyntaxCatalog.Keywords);
        Assert.Equal("#9966FF", HlsxEditorSyntaxPalette.Dark.Keyword);
    }
}
