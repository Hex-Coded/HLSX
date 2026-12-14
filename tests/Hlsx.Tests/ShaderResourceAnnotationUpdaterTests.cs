using System.Linq;
using Hlsx.Language.Materials;
using Hlsx.Language.ShaderLanguage;
using Xunit;

namespace Hlsx.Tests;

// ShaderResourceAnnotationUpdater now shares HlsxSourcePatterns'
// BindableTextureDeclRegex with the parser and diagnostics: whatever the
// updater annotates, the parser recognises, by construction.
public class ShaderResourceAnnotationUpdaterTests
{
    [Fact]
    public void SetMediaAnnotation_WritesTagTheParserRoundTrips()
    {
        const string shader = "Texture2D coolTex : register(t2);\nfloat4 main(float4 p : SV_POSITION) : SV_TARGET { return 0; }";
        string updated = ShaderResourceAnnotationUpdater.SetMediaAnnotation(shader, "coolTex", 2, "Cool Texture", "media/cat.png");
        var resource = Assert.Single(ShaderResourceParser.Parse(updated));
        Assert.Equal("coolTex", resource.Name);
        Assert.Equal(ShaderResourceKind.MediaFile, resource.Kind);
        Assert.Equal("Cool Texture", resource.DisplayName);
        Assert.Equal("media/cat.png", resource.DefaultAssetPath);
        Assert.Equal("Media", resource.Group);
    }

    [Fact]
    public void SetLiveAudioAnnotation_OnGenericTexture_RoundTrips()
    {
        const string shader = "Texture2D<float4> fftTex : register(t0);\nfloat4 main(float4 p : SV_POSITION) : SV_TARGET { return 0; }";
        string updated = ShaderResourceAnnotationUpdater.SetLiveAudioAnnotation(shader, "fftTex", 0, "Spectrum");
        var resource = Assert.Single(ShaderResourceParser.Parse(updated));
        Assert.Equal(ShaderResourceKind.LiveAudio, resource.Kind);
        Assert.Equal("Spectrum", resource.DisplayName);
        Assert.Equal("Audio", resource.Group);
    }

    [Fact]
    public void SetMediaAnnotation_ReplacesExistingKindTag_ButKeepsOtherTags()
    {
        const string shader = "Texture2D tex : register(t1); // [LiveAudio(\"Old\")] [Group(Custom)] [Hide]";
        string updated = ShaderResourceAnnotationUpdater.SetMediaAnnotation(shader, "tex", 1, "New Label", "");
        var resource = Assert.Single(ShaderResourceParser.Parse(updated));
        Assert.Equal(ShaderResourceKind.MediaFile, resource.Kind);
        Assert.Equal("New Label", resource.DisplayName);
        // Pre-existing non-kind tags survive; no default group is forced in.
        Assert.Equal("Custom", resource.Group);
        Assert.True(resource.Hidden);
        Assert.DoesNotContain("LiveAudio", updated);
    }

    [Fact]
    public void ClearResourceKindAnnotation_RemovesKindTag_KeepsRemainingComment()
    {
        const string shader = "Texture2D tex : register(t3); // [Media(\"Label\")] [Group(Stuff)]";
        string updated = ShaderResourceAnnotationUpdater.ClearResourceKindAnnotation(shader, "tex", 3);
        Assert.Empty(ShaderResourceParser.Parse(updated));
        Assert.Contains("[Group(Stuff)]", updated);
        Assert.DoesNotContain("[Media", updated);
    }

    [Fact]
    public void Updater_MatchesLinesWithTrailingComments()
    {
        // The shared regex has an optional trailing comment group; lines that
        // already carry annotations must still match by name and slot.
        const string shader = "Texture2D tex : register(t7); // [Media(\"X\")]";
        string updated = ShaderResourceAnnotationUpdater.SetMediaAnnotation(shader, "tex", 7, "Y", "");
        var resource = Assert.Single(ShaderResourceParser.Parse(updated));
        Assert.Equal("Y", resource.DisplayName);
    }

    [Fact]
    public void SetMediaAnnotation_SkipsNestedSlangDecoysAndUpdatesTopLevelBinding()
    {
        const string shader = """
struct Holder<T>
{
    Texture2D<float4> tex : register(t2); // [Media("Nested")]
    T value;
}

extension<T> Holder<T>
{
    Texture2D<float4> tex : register(t2); // [Media("Extension")]
}

float4 ReadLocal()
{
    Texture2D<float4> tex : register(t2); // [Media("Local")]
    return float4(0.0, 0.0, 0.0, 1.0);
}

Texture2D<float4> tex : register(t2);
""";

        string updated = ShaderResourceAnnotationUpdater.SetMediaAnnotation(shader, "tex", 2, "Top Level", "media/top.png");

        Assert.Contains("Texture2D<float4> tex : register(t2); // [Media(\"Nested\")]", updated, StringComparison.Ordinal);
        Assert.Contains("Texture2D<float4> tex : register(t2); // [Media(\"Extension\")]", updated, StringComparison.Ordinal);
        Assert.Contains("Texture2D<float4> tex : register(t2); // [Media(\"Local\")]", updated, StringComparison.Ordinal);
        ShaderResourceDeclaration resource = Assert.Single(ShaderResourceParser.Parse(updated));
        Assert.Equal("tex", resource.Name);
        Assert.Equal("Top Level", resource.DisplayName);
        Assert.Equal("media/top.png", resource.DefaultAssetPath);
    }

    [Fact]
    public void ClearResourceKindAnnotation_UsesWholeSourceLexicalStateAndSkipsRawStringDecoy()
    {
        const string shader = """
String sourceText = R"hlsx(
Texture2D<float4> tex : register(t3); // [Media("Literal")]
)hlsx";

Texture2D<float4> tex : register(t3); // [Media("Real")] [Group(Stuff)]
""";

        string updated = ShaderResourceAnnotationUpdater.ClearResourceKindAnnotation(shader, "tex", 3);

        Assert.Contains("Texture2D<float4> tex : register(t3); // [Media(\"Literal\")]", updated, StringComparison.Ordinal);
        Assert.Contains("Texture2D<float4> tex : register(t3); // [Group(Stuff)]", updated, StringComparison.Ordinal);
        Assert.Empty(ShaderResourceParser.Parse(updated));
    }

    [Fact]
    public void Updater_DoesNotTouchNonBindableTextureTypes()
    {
        // TextureCube is recognised for source hygiene but is not a bindable
        // resource; the updater must leave it alone, consistent with the
        // parser and diagnostics.
        const string shader = "TextureCube envMap : register(t4);";
        string updated = ShaderResourceAnnotationUpdater.SetMediaAnnotation(shader, "envMap", 4, "Env", "");
        Assert.Equal(shader, updated);
    }
}
