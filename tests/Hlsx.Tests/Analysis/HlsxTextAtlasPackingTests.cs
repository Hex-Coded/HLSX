using Hlsx.Language.Text;
using Xunit;

namespace Hlsx.Language.Tests.Analysis;

public sealed class HlsxTextAtlasPackingTests
{
    [Fact]
    public void TransportedRequestsPackExactlyLikeTheCompilerPlan()
    {
        HlsxTextPlan plan = HlsxTextPlan.Create("""
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return Text.Mask(pos.xy, "Hello", 24) + Text.NumberMask(pos.xy, 1.25, 24, "0.00");
}
""");
        HlsxTextRaster Raster(string text, string font, HlsxTextLayoutOptions layout) => new(1, 1, 0, 0, text.Length, 80, [192]);
        Dictionary<string, object> values = new();
        HlsxTextAtlasImage first = HlsxTextAtlasImage.Build(plan, values, Raster);
        HlsxTextAtlasImage transported = HlsxTextAtlasImage.Build(plan.Requests.ToArray(), values, Raster);
        Assert.Equal(first.Width, transported.Width);
        Assert.Equal(first.Height, transported.Height);
        Assert.Equal(first.Pixels, transported.Pixels);
        HlsxTextAtlasImage rgba = HlsxTextAtlasImage.Build(plan.Requests, values, Raster, HlsxTextAtlasPixelFormat.Rgba8);
        Assert.Equal(HlsxTextAtlasPixelFormat.Bgra8, first.PixelFormat);
        Assert.Equal(HlsxTextAtlasPixelFormat.Rgba8, rgba.PixelFormat);
        Assert.Equal(first.Width, rgba.Width);
        Assert.Equal(first.Height, rgba.Height);
        Assert.Equal((byte)HlsxTextAtlasLayout.ReadyMarker, rgba.Pixels[0]);
        for(int index = 0; index < first.Pixels.Length; index += 4)
        {
            Assert.Equal(first.Pixels[index + 2], rgba.Pixels[index]);
            Assert.Equal(first.Pixels[index + 1], rgba.Pixels[index + 1]);
            Assert.Equal(first.Pixels[index], rgba.Pixels[index + 2]);
            Assert.Equal(first.Pixels[index + 3], rgba.Pixels[index + 3]);
        }
    }

    [Fact]
    public async Task AsynchronousHostsUseExactlyTheSameDeduplicatedAtlasAsSynchronousHosts()
    {
        HlsxTextPlan plan = HlsxTextPlan.Create("""
cbuffer ShaderParams : register(b0)
{
    string a = "HELLO";
    string b = "HELLO";
};
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return Text.Mask(pos.xy, a, 24) + Text.Mask(pos.xy, b, 30) + Text.NumberMask(pos.xy, 1.25, 24, "0.00");
}
""");
        HlsxTextRaster Raster(string text, string font, HlsxTextLayoutOptions layout) => new(1, 1, 0, 0, text.Length, 80, [192]);
        Dictionary<string, object> values = new();
        HlsxTextAtlasImage expected = HlsxTextAtlasImage.Build(plan.Requests, values, Raster, HlsxTextAtlasPixelFormat.Rgba8);
        HashSet<(string, string, HlsxTextLayoutOptions)> realized = [];
        HlsxTextAtlasImage actual = await HlsxTextAtlasImage.BuildAsync(plan.Requests, values, async (text, font, layout) =>
        {
            Assert.True(realized.Add((text, font, layout)), "Each raster must be realized once.");
            await Task.Yield();
            return Raster(text, font, layout);
        }, HlsxTextAtlasPixelFormat.Rgba8);
        Assert.Equal(expected.Width, actual.Width);
        Assert.Equal(expected.Height, actual.Height);
        Assert.Equal(expected.Pixels, actual.Pixels);
    }

    [Fact]
    public void AtlasSharesIdenticalLayoutsButNotDifferentLayoutsForIdenticalTextAndFont()
    {
        const string source = """
cbuffer ShaderParams : register(b0)
{
    string first = "HELLO"; // [LetterSpacing(0.1)]
    string second = "HELLO"; // [LetterSpacing(0.1)]
    string third = "HELLO"; // [TextDirection("Vertical")]
};
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return Text.Mask(pos.xy, first, 20) + Text.Mask(pos.xy, second, 30)
        + Text.Mask(pos.xy, third, 20);
}
""";
        HlsxTextPlan plan = HlsxTextPlan.Create(source);
        List<HlsxTextLayoutOptions> layouts = [];
        _ = HlsxTextAtlasImage.Build(plan, new Dictionary<string, object>(),
            (value, font, layout) =>
            {
                Assert.Equal("HELLO", value);
                layouts.Add(layout);
                return new HlsxTextRaster(1, 1, 0, 0, 1, 1, [255]);
            });
        Assert.Equal(2, layouts.Count);
        Assert.Contains(new HlsxTextLayoutOptions(LetterSpacing: 0.1f), layouts);
        Assert.Contains(new HlsxTextLayoutOptions(Direction: HlsxTextDirection.Vertical), layouts);
    }

    [Fact]
    public void NumericValuesShareAFormatResourceAndDoNotChangeItsPixels()
    {
        const string source = """
cbuffer ShaderParams : register(b0)
{
    float counter = 1;
    string format = "'A'00.00'Z'";
};
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return Text.NumberMask(pos.xy, counter, 20, format, "Arial")
        + Text.NumberMask(pos.xy, -counter, 30, format, "Arial");
}
""";
        HlsxTextPlan plan = HlsxTextPlan.Create(source);
        HlsxTextRequest request = Assert.Single(plan.Requests);
        Assert.True(request.IsNumber);
        Assert.True(plan.DependsOn("format"));
        Assert.False(plan.DependsOn("counter"));
        Assert.Contains("counter", plan.Source);

        var firstValues = new Dictionary<string, object> { ["counter"] = 1f };
        var secondValues = new Dictionary<string, object> { ["counter"] = 12345f };
        List<string> built = [];
        HlsxTextAtlasImage first = HlsxTextAtlasImage.Build(plan, firstValues, (value, font, layout) =>
        {
            Assert.Equal(HlsxTextLayoutOptions.Default, layout);
            built.Add(value);
            return Raster(value, font);
        });
        HlsxTextAtlasImage second = HlsxTextAtlasImage.Build(plan, secondValues, (value, font, layout) => Raster(value, font));
        Assert.Equal(HlsxTextAtlasLayout.CellsPerRequest, built.Distinct().Count());
        Assert.Equal(first.Width, second.Width);
        Assert.Equal(first.Height, second.Height);
        Assert.Equal(first.Pixels, second.Pixels);

        // The packed culling rectangle must contain the ink of every
        // formatted component, including signs, fractions and placeholders.
        int left = ReadBound(HlsxTextAtlasLayout.NumberBoundsLeftWord);
        int top = ReadBound(HlsxTextAtlasLayout.NumberBoundsTopWord);
        int right = ReadBound(HlsxTextAtlasLayout.NumberBoundsRightWord);
        int bottom = ReadBound(HlsxTextAtlasLayout.NumberBoundsBottomWord);
        Assert.True(left < right && top < bottom);
        Assert.True(HlsxTextNumberFormat.TryParse(request.Content.DefaultValue, out HlsxTextNumberFormat? parsed));
        foreach(float value in new[] { 0f, 0.001f, -0.125f, 99.99f, -99999.99f, float.NaN, float.PositiveInfinity, 100000f })
        {
            string formatted = parsed!.FormatReference(value);
            IEnumerable<string> components = formatted == HlsxTextNumberFormat.InvalidValueText
                ? new[] { formatted }
                : formatted.Select(character => character.ToString());
            int advance = 0;
            foreach(string component in components)
            {
                HlsxTextRaster raster = Raster(component, "Arial");
                Assert.True(left <= advance + raster.OriginX - 1);
                Assert.True(right >= advance + raster.OriginX + raster.Width + 1);
                Assert.True(top <= raster.OriginY - 1);
                Assert.True(bottom >= raster.OriginY + raster.Height + 1);
                advance += raster.AdvanceWidth;
            }
        }

        int ReadBound(int word) => first.Pixels[word * 4 + 2] + first.Pixels[word * 4 + 1] * 256 - HlsxTextAtlasLayout.OriginBias;
        static HlsxTextRaster Raster(string value, string font)
        {
            Assert.Equal("Arial", font);
            int width = value.Length * 3 + 1;
            int advance = value.Length * 12 + (value[0] % 5);
            return new HlsxTextRaster(width, 4, -3, 2, advance, 12, new byte[width * 4]);
        }
    }

    [Fact]
    public void NumericBoundsThatCannotBeEncodedDisableCullingRatherThanClippingText()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return Text.NumberMask(pos.xy, 123, 20);
}
""";
        HlsxTextPlan plan = HlsxTextPlan.Create(source);
        HlsxTextAtlasImage image = HlsxTextAtlasImage.Build(plan, new Dictionary<string, object>(),
            (value, _, _) => value.Length == 0
                ? new HlsxTextRaster(0, 0, 0, 0, 0, 0, [])
                : new HlsxTextRaster(1, 1, 0, 0, ushort.MaxValue, 1, [255]));
        for(int word = HlsxTextAtlasLayout.NumberBoundsLeftWord; word <= HlsxTextAtlasLayout.NumberBoundsBottomWord; word++)
        {
            Assert.Equal((byte)0, image.Pixels[word * 4 + 2]);
            Assert.Equal((byte)0, image.Pixels[word * 4 + 1]);
        }
        Assert.Equal((byte)HlsxTextAtlasLayout.ReadyMarker, image.Pixels[2]); // Ready even without bounds.
    }

    [Fact]
    public void MaterialFontAnnotationsReachRasterizerWithEditedTextAndExplicitOverrides()
    {
        const string source = """
cbuffer ShaderParams : register(b0)
{
    string caption = "Original"; // [FontFamily("Arial")]
    string family = "Consolas";
};
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return Text.Mask(pos.xy, caption, 20)
        + Text.Distance(pos.xy, caption, 30)
        + Text.Mask(pos.xy, caption, 20, family);
}
""";
        HlsxTextPlan plan = HlsxTextPlan.Create(source);
        Assert.Equal(2, plan.Requests.Count);
        List<(string Text, string Font)> rasterized = [];
        _ = HlsxTextAtlasImage.Build(plan,
            new Dictionary<string, object>
            {
                ["caption"] = "Hex Was Here",
                ["family"] = "Verdana"
            },
            (value, font, layout) =>
            {
                rasterized.Add((value, font));
                return new HlsxTextRaster(2, 1, -1, 2, 5, 8, [17, 209]);
            });
        Assert.Equal(2, rasterized.Count);
        Assert.Contains(("Hex Was Here", "Arial"), rasterized);
        Assert.Contains(("Hex Was Here", "Verdana"), rasterized);
    }

    [Fact]
    public void LiveStringValuesAreResolvedWithoutChangingProgramOrDuplicatingRaster()
    {
        const string source = """
cbuffer ShaderParams : register(b0) { string caption = "Original"; };
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return Text.Mask(pos.xy, caption, 20) + Text.Distance(pos.xy, caption, 30);
}
""";
        HlsxTextPlan plan = HlsxTextPlan.Create(source);
        Assert.Single(plan.Requests);
        List<string> rasterized = [];
        HlsxTextAtlasImage image = HlsxTextAtlasImage.Build(plan,
            new Dictionary<string, object> { ["caption"] = "Edited" },
            (value, _, _) =>
            {
                rasterized.Add(value);
                return new HlsxTextRaster(2, 1, -1, 2, 5, 8, [17, 209]);
            });
        Assert.Equal("Edited", Assert.Single(rasterized));
        int header = HlsxTextAtlasLayout.HeaderWords;
        Assert.Equal(HlsxTextAtlasLayout.ReadyMarker, ReadWord(0));
        int x = ReadWord(header);
        int y = ReadWord(header + 1);
        Assert.True(y >= plan.Requests.Count);
        Assert.Equal(2, ReadWord(header + 2));
        Assert.Equal(1, ReadWord(header + 3));
        Assert.Equal(HlsxTextAtlasLayout.OriginBias - 1, ReadWord(header + 4));
        Assert.Equal(HlsxTextAtlasLayout.OriginBias + 2, ReadWord(header + 5));
        Assert.Equal(5, ReadWord(header + 6));
        Assert.Equal(8, ReadWord(header + 7));
        int pixel = (y * image.Width + x) * 4;
        Assert.Equal((byte)17, image.Pixels[pixel + 2]);
        Assert.Equal((byte)209, image.Pixels[pixel + 6]);
        Assert.Equal(byte.MaxValue, image.Pixels[pixel + 3]);

        int ReadWord(int word) => image.Pixels[word * 4 + 2] + image.Pixels[word * 4 + 1] * 256;
    }
}
