using Hlsx.Language.Text;
using Xunit;

namespace Hlsx.Language.Tests.Analysis;

public sealed class HlsxTextLayoutGeometryTests
{
    [Theory]
    [InlineData(HlsxTextAlignment.Left, 0f)]
    [InlineData(HlsxTextAlignment.Center, 60f)]
    [InlineData(HlsxTextAlignment.Right, 120f)]
    public void HorizontalUsesWrapExtentLineHeightAndAlignment(HlsxTextAlignment alignment, float firstX)
    {
        HlsxTextMeasuredRun<string>[] lines = [new("one", 40, 100), new("two", 100, 100), new("", 0, 100)];
        HlsxTextLayoutOptions options = new(LineHeight: 1.5f, Alignment: alignment, WrapWidth: 2f);
        HlsxTextRunLayout<string> result = HlsxTextLayoutGeometry.Horizontal(lines, 100, options);
        Assert.Equal(160f, result.Width);
        Assert.Equal(400f, result.Height);
        Assert.Equal(firstX, result.Runs[0].X);
        Assert.Equal(150f, result.Runs[1].Y);
        Assert.Equal(300f, result.Runs[2].Y);
    }

    [Fact]
    public void StackedPreservesGraphemesBlankColumnsWrappingAndNoTrailingSpacing()
    {
        HlsxTextLayoutOptions options = new(LetterSpacing: 0.25f, LineHeight: 1.5f,
            Alignment: HlsxTextAlignment.Right, WrapWidth: 2f, Direction: HlsxTextDirection.Stacked);
        HlsxTextRunLayout<string> result = HlsxTextLayoutGeometry.Stacked<string>("A\u0301B\n\n🙂", 80, options, value => (value, 40f));
        // A and B cannot both fit in 160px once the 20px inter-grapheme gap is added.
        // A, B, blank, emoji occupy four columns (including the authored empty paragraph).
        Assert.Equal(440f, result.Width);
        Assert.Equal(160f, result.Height);
        Assert.Collection(result.Runs,
            run => { Assert.Equal("A\u0301", run.Run); Assert.Equal(20f, run.X); Assert.Equal(80f, run.Y); },
            run => { Assert.Equal("B", run.Run); Assert.Equal(140f, run.X); Assert.Equal(80f, run.Y); },
            run => { Assert.Equal("🙂", run.Run); Assert.Equal(380f, run.X); Assert.Equal(80f, run.Y); });
    }

    [Fact]
    public void ColumnsUseDirectionAwarePlacementAndClampNegativeInterRunSpacing()
    {
        HlsxTextColumn<string> first = new(80);
        first.Add(new("a", 80, 30, CrossContentWidth: 40), -80);
        first.Add(new("b", 80, 20, CrossContentWidth: 40), -80);
        HlsxTextColumn<string> second = new(80);
        second.Add(new("c", 80, 50, CrossContentWidth: 80), -80);
        HlsxTextRunLayout<string> result = HlsxTextLayoutGeometry.Columns(new[] { first, second }, new(Direction: HlsxTextDirection.Vertical));
        Assert.Equal(160f, result.Width);
        Assert.Equal(50f, result.Height);
        Assert.Collection(result.Runs,
            run => { Assert.Equal(100f, run.X); Assert.Equal(0f, run.Y); },
            run => { Assert.Equal(100f, run.X); Assert.Equal(0f, run.Y); },
            run => Assert.Equal(0f, run.X));
    }

    [Fact]
    public void WrappingPrefersSeparatorsAndRetainsOversizedClusters()
    {
        Assert.Equal(3, HlsxTextLayoutGeometry.FindWrapBreak("AB CD", 0, 40, [0, 1, 2, 3, 4, 5], [0, 10, 20, 30, 40, 50]));
        Assert.Equal(5, HlsxTextLayoutGeometry.FindWrapBreak("AB CD", 3, 20, [0, 1, 2, 3, 4, 5], [0, 10, 20, 30, 40, 50]));
        Assert.Equal(2, HlsxTextLayoutGeometry.FindWrapBreak("🙂A", 0, 1, [0, 2, 3], [0, 80, 120]));
    }
}
