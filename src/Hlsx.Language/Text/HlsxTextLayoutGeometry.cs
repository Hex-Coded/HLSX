using System.Globalization;

namespace Hlsx.Language.Text;

/// <summary>Host-neutral placement of measured, host-shaped text runs. All distances are raster pixels.</summary>
public static class HlsxTextLayoutGeometry
{
    public static float Align(float remaining, HlsxTextAlignment alignment) => alignment switch
    {
        HlsxTextAlignment.Center => remaining * 0.5f,
        HlsxTextAlignment.Right => remaining,
        _ => 0f
    };

    public static float ClusterGap(float advance, float spacing) => Math.Max(-Math.Max(0f, advance), spacing);

    public static HlsxTextRunLayout<T> Horizontal<T>(IReadOnlyList<HlsxTextMeasuredRun<T>> lines, float naturalHeight, HlsxTextLayoutOptions options)
    {
        float width = options.WrapWidth * HlsxTextAtlasLayout.RasterSize;
        foreach(HlsxTextMeasuredRun<T> line in lines)
            width = Math.Max(width, line.Width);
        float step = naturalHeight * options.LineHeight;
        List<HlsxTextPlacedRun<T>> runs = new(lines.Count);
        for(int i = 0; i < lines.Count; i++)
            runs.Add(new(lines[i].Run, Align(width - lines[i].Width, options.Alignment), i * step));
        return new(width, lines.Count == 0 ? 0f : naturalHeight + (lines.Count - 1) * step, runs);
    }

    public static HlsxTextRunLayout<T> Stacked<T>(string text, float naturalHeight, HlsxTextLayoutOptions options, Func<string, (T Run, float Width)> shape)
    {
        float spacing = options.LetterSpacing * HlsxTextAtlasLayout.RasterSize;
        float wrap = options.WrapWidth * HlsxTextAtlasLayout.RasterSize;
        List<HlsxTextColumn<T>> columns = [];
        foreach(string paragraph in text.Split('\n'))
        {
            HlsxTextColumn<T> column = new(naturalHeight);
            columns.Add(column);
            int[] breaks = StringInfo.ParseCombiningCharacters(paragraph);
            for(int i = 0; i < breaks.Length; i++)
            {
                int end = i + 1 < breaks.Length ? breaks[i + 1] : paragraph.Length;
                var (run, width) = shape(paragraph.Substring(breaks[i], end - breaks[i]));
                if(wrap > 0 && column.Pieces.Count != 0 && column.PenY + column.Gap(spacing) + naturalHeight > wrap)
                {
                    column = new(naturalHeight);
                    columns.Add(column);
                }
                column.Add(new(run, Math.Max(naturalHeight, width), naturalHeight, false, width), spacing);
            }
        }
        return Columns(columns, options);
    }

    public static HlsxTextRunLayout<T> Columns<T>(IReadOnlyList<HlsxTextColumn<T>> columns, HlsxTextLayoutOptions options)
    {
        float height = options.WrapWidth * HlsxTextAtlasLayout.RasterSize;
        float width = 0f;
        float offset = 0f;
        foreach(HlsxTextColumn<T> item in columns)
        {
            height = Math.Max(height, item.Height);
            width = Math.Max(width, offset + item.Width);
            offset += item.Width * options.LineHeight;
        }

        bool stacked = options.Direction == HlsxTextDirection.Stacked;
        List<HlsxTextPlacedRun<T>> placements = [];
        float cross = stacked ? 0f : width;
        foreach(HlsxTextColumn<T> item in columns)
        {
            float left = stacked ? cross : cross - item.Width;
            float top = Align(height - item.Height, options.Alignment);
            foreach(var placed in item.Pieces)
            {
                HlsxTextMeasuredRun<T> piece = placed.Piece;
                float x = left + (item.Width - piece.CrossContentWidth) * 0.5f;
                placements.Add(new(piece.Run, x, top + placed.Y, piece.RotateClockwise));
            }
            cross += (stacked ? 1f : -1f) * item.Width * options.LineHeight;
        }
        return new(width, height, placements);
    }

    /// <summary>Choose a legal shaped-cluster break, preferring whitespace and separators, retaining oversized clusters intact.</summary>
    public static int FindWrapBreak(string paragraphText, int localStart, float availableWidth, int[] breaks, float[] prefixWidths)
    {
        int startBreakIndex = Array.BinarySearch(breaks, localStart);
        if(startBreakIndex < 0)
            startBreakIndex = Math.Max(0, ~startBreakIndex - 1);
        int firstCandidate = Math.Min(breaks.Length - 1, startBreakIndex + 1);
        if(firstCandidate <= startBreakIndex)
            return paragraphText.Length;
        int lo = firstCandidate;
        int hi = breaks.Length - 1;
        int bestIndex = firstCandidate;
        float startWidth = prefixWidths[startBreakIndex];
        while(lo <= hi)
        {
            int mid = lo + ((hi - lo) / 2);
            float width = Math.Max(0f, prefixWidths[mid] - startWidth);
            if(width <= availableWidth)
            {
                bestIndex = mid;
                lo = mid + 1;
            }
            else
                hi = mid - 1;
        }
        int split = breaks[bestIndex];
        if(split <= localStart)
            split = breaks[firstCandidate];
        if(split < paragraphText.Length)
        {
            for(int i = Math.Min(bestIndex, breaks.Length - 1); i > startBreakIndex; i--)
            {
                int candidate = breaks[i];
                if(candidate <= localStart || candidate > split || candidate > paragraphText.Length)
                    continue;
                char previous = paragraphText[candidate - 1];
                if(char.IsWhiteSpace(previous) || previous == '-' || previous == '/' || previous == '\\')
                {
                    split = candidate;
                    break;
                }
            }
        }
        return Math.Clamp(split, localStart + 1, paragraphText.Length);
    }
}

public sealed record HlsxTextMeasuredRun<T>(T Run, float Width, float Height, bool RotateClockwise = false, float CrossContentWidth = 0f);

public readonly record struct HlsxTextPlacedRun<T>(T Run, float X, float Y, bool RotateClockwise = false);

public sealed record HlsxTextRunLayout<T>(float Width, float Height, IReadOnlyList<HlsxTextPlacedRun<T>> Runs);

/// <summary>Accumulates pieces along a column, with spacing between pieces and no trailing gap.</summary>
public sealed class HlsxTextColumn<T>(float naturalWidth)
{
    readonly List<(HlsxTextMeasuredRun<T> Piece, float Y)> _pieces = [];
    public float Width { get; private set; } = naturalWidth;
    public float Height { get; private set; }
    public float PenY { get; private set; }
    public IReadOnlyList<(HlsxTextMeasuredRun<T> Piece, float Y)> Pieces => _pieces;

    public float Gap(float spacing) => _pieces.Count == 0 ? 0f : HlsxTextLayoutGeometry.ClusterGap(_pieces[^1].Piece.Height, spacing);

    public void Add(HlsxTextMeasuredRun<T> piece, float spacing)
    {
        float y = PenY + Gap(spacing);
        _pieces.Add((piece, y));
        PenY = y + piece.Height;
        Height = Math.Max(Height, PenY);
        Width = Math.Max(Width, piece.Width);
    }
}
