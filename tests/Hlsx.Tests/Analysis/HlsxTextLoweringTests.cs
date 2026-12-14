using Hlsx.Language.Compilation;
using Hlsx.Language.Text;
using Xunit;

namespace Hlsx.Language.Tests.Analysis;

public sealed class HlsxTextLoweringTests
{
    [Fact]
    public void TextLayoutFollowsTheContentDeclarationAcrossAllTextFunctions()
    {
        const string source = """
cbuffer ShaderParams : register(b0)
{
    string title = "HELLO"; // [LetterSpacing(0.05)] [LineHeight(1.2)] [TextAlign("Center")] [WrapWidth(16)] [TextDirection("Stacked")]
    string font = "Arial";
};
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return Text.Mask(pos.xy, title, 20, font)
         + Text.Distance(pos.xy, title, 30, font)
         + Text.Measure(title, 40, font).x
         + Text.Mask(pos.xy, "HELLO", 20, font);
}
""";
        HlsxTextPlan plan = HlsxTextPlan.Create(source);
        Assert.Equal(2, plan.Requests.Count);
        HlsxTextRequest styled = plan.Requests[0];
        Assert.Equal(new HlsxTextLayoutOptions(0.05f, 1.2f, HlsxTextAlignment.Center, 16f, HlsxTextDirection.Stacked), styled.Layout);
        Assert.Equal("font", styled.FontFamily.ParameterName);
        Assert.Equal(HlsxTextLayoutOptions.Default, plan.Requests[1].Layout);
        Assert.True(plan.DependsOn("title"));
        Assert.True(plan.DependsOn("font"));
        Assert.False(plan.DependsOn("Title"));
        Assert.False(plan.DependsOn("Font"));
    }

    [Theory]
    [InlineData("[LetterSpacing(NaN)]")]
    [InlineData("[LineHeight(0)]")]
    [InlineData("[WrapWidth(-1)]")]
    [InlineData("[TextAlign(\"Middle\")]")]
    [InlineData("[TextDirection(\"Sideways\")]")]
    public void InvalidLayoutAnnotationsFailBeforeResourcePreparation(string annotation)
    {
        string source = "cbuffer ShaderParams : register(b0) { string title = \"HELLO\"; // " + annotation
            + "\n};\nfloat4 main(float4 pos : SV_POSITION) : SV_TARGET { return Text.Mask(pos.xy, title, 20); }";
        Assert.Throws<InvalidOperationException>(() => HlsxTextPlan.Create(source));
    }

    [Fact]
    public void LogicalStringsProduceSharedTextRowsWithoutGpuStringStorage()
    {
        const string source = """
cbuffer ShaderParams : register(b0)
{
    string caption = "Hello; // world";
    float fontSize = 24.0;
};
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 dimensions = Text.Measure(caption, fontSize);
    float coverage = Text.Mask(pos.xy - dimensions * 0.5, caption, fontSize);
    return float4(coverage, coverage, coverage, 1);
}
""";
        var backend = HlsxSourcePreparation.PrepareForFlatStorageBackend(source);
        HlsxTextPlan plan = Assert.IsType<HlsxTextPlan>(backend.TextPlan);
        HlsxTextRequest request = Assert.Single(plan.Requests);
        Assert.Equal("caption", request.Content.ParameterName);
        Assert.Equal("Hello; // world", request.Content.DefaultValue);
        Assert.True(plan.DependsOn("caption"));
        Assert.DoesNotContain("string caption", backend.Source);
        Assert.Contains("float fontSize", backend.Source);
        Assert.Contains($"register(t{HlsxTextPlan.TextureSlot})", backend.Source);
        Assert.Contains("HlsxTextMeasure(0u,", backend.Source);
        Assert.Contains("HlsxTextMask(0u,", backend.Source);
    }

    [Fact]
    public void TextOnlyBufferDisappearsAndLocalStringsUseDistinctRequests()
    {
        const string source = """
cbuffer ShaderParams : register(b0)
{
    string caption = "Hello";
};
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    string local = "Other";
    return Text.Mask(pos.xy, caption, 24) + Text.Mask(pos.xy, local, 24);
}
""";
        HlsxTextPlan plan = HlsxTextPlan.Create(source);
        Assert.Equal(2, plan.Requests.Count);
        Assert.DoesNotContain("cbuffer ShaderParams", plan.Source);
        Assert.DoesNotContain("string local", plan.Source);
        Assert.Null(plan.Requests[1].Content.ParameterName);
        Assert.Equal("Other", plan.Requests[1].Content.DefaultValue);
    }

    [Fact]
    public void AnnotatedMaterialStringsShareFontAcrossTextOperationsAndRespectExplicitOverrides()
    {
        const string source = """
cbuffer ShaderParams : register(b0)
{
    string caption = "Hex Was Here"; //[FontFamily("Arial")]
    string subtitle = "Subtitle"; // [Group("Text")] [FontFamily("Times New Roman")]
    string selectedFont = "Consolas";
    string plain = "No font";
    float fontSize = 24;
};
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 captionSize = Text.Measure(caption, fontSize);
    float mask = Text.Mask(pos.xy, caption, fontSize);
    mask += Text.Distance(pos.xy, caption, fontSize);
    mask += Text.Mask(pos.xy, caption, fontSize, "Arial");
    mask += Text.Mask(pos.xy, subtitle, fontSize);
    mask += Text.Mask(pos.xy, caption, fontSize, "Verdana");
    mask += Text.Mask(pos.xy, caption, fontSize, selectedFont);
    mask += Text.Mask(pos.xy, plain, fontSize);
    return mask + captionSize.x;
}
""";
        var backend = HlsxSourcePreparation.PrepareForFlatStorageBackend(source);
        HlsxTextPlan plan = Assert.IsType<HlsxTextPlan>(backend.TextPlan);
        Assert.Collection(plan.Requests,
            request =>
            {
                Assert.Equal("caption", request.Content.ParameterName);
                Assert.Equal("Arial", request.FontFamily.DefaultValue);
                Assert.Null(request.FontFamily.ParameterName);
            },
            request =>
            {
                Assert.Equal("subtitle", request.Content.ParameterName);
                Assert.Equal("Times New Roman", request.FontFamily.DefaultValue);
            },
            request => Assert.Equal("Verdana", request.FontFamily.DefaultValue),
            request =>
            {
                Assert.Equal("selectedFont", request.FontFamily.ParameterName);
                Assert.Equal("Consolas", request.FontFamily.DefaultValue);
            },
            request =>
            {
                Assert.Equal("plain", request.Content.ParameterName);
                Assert.Equal("", request.FontFamily.DefaultValue);
            });
        Assert.Contains("HlsxTextMeasure(0u,", backend.Source);
        Assert.Contains("HlsxTextDistance(0u,", backend.Source);
        Assert.Contains("HlsxTextMask(0u,", backend.Source);
        Assert.True(plan.DependsOn("selectedFont"));
        Assert.DoesNotContain("string caption", backend.Source);

        // An annotation-only edit must change host font selection.
        HlsxTextPlan edited = HlsxTextPlan.Create(source.Replace("FontFamily(\"Arial\")", "FontFamily(\"Georgia\")", StringComparison.Ordinal));
        Assert.Equal("Georgia", edited.Requests[0].FontFamily.DefaultValue);
    }

    [Fact]
    public void FontAnnotationOnlyAppliesToTheAssociatedMaterialTextDeclaration()
    {
        const string source = """
cbuffer ShaderParams : register(b0)
{
    string caption = "[FontFamily(Arial)]";
    // [FontFamily("Verdana")]
    string plain = "Plain";
    string format = "0"; // [FontFamily("Arial")]
    float fontSize = 24; // [FontFamily("Consolas")]
};
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    string local = "Local";
    return Text.Mask(pos.xy, caption, fontSize)
        + Text.Mask(pos.xy, plain, fontSize)
        + Text.Mask(pos.xy, "Literal", fontSize)
        + Text.Mask(pos.xy, local, fontSize)
        + Text.NumberMask(pos.xy, 123, fontSize, format);
}
""";
        HlsxTextPlan plan = HlsxTextPlan.Create(source);
        Assert.Equal(5, plan.Requests.Count);
        Assert.All(plan.Requests, request => Assert.Equal("", request.FontFamily.DefaultValue));
        Assert.True(plan.Requests[4].IsNumber);
    }

    [Fact]
    public void OrdinaryShadersDoNotRequireTextResources()
    {
        const string source = """
// Text.Mask(pos.xy, "unused", 20)
float4 main(float4 pos : SV_POSITION) : SV_TARGET { return 1; }
""";
        Assert.False(HlsxTextPlan.MayUseText(source));
        HlsxTextPlan plan = HlsxTextPlan.Create(source);
        Assert.False(plan.RequiresTexture);
        Assert.Equal(source, plan.Source);
        Assert.Null(HlsxSourcePreparation.PrepareForFlatStorageBackend(source).TextPlan);
    }

    [Fact]
    public void ExplicitSlotCollisionAndUnsupportedStringExpressionsAreRejected()
    {
        string collision = $"Texture2D input : register(t{HlsxTextPlan.TextureSlot});\n" +
            "float4 main(float4 pos : SV_POSITION) : SV_TARGET { return Text.Mask(pos.xy, \"Hello\", 20); }";
        Assert.Throws<InvalidOperationException>(() => HlsxTextPlan.Create(collision));
        const string mutation = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    string caption = "A";
    caption = "B";
    return Text.Mask(pos.xy, caption, 20);
}
""";
        Assert.Throws<InvalidOperationException>(() => HlsxTextPlan.Create(mutation));
    }
}
