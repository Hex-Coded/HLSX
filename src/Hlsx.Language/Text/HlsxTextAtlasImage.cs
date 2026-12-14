using System.Globalization;
using C = Hlsx.Language.Text.HlsxTextAtlasLayout;

namespace Hlsx.Language.Text;

/// <summary>Host-independent packing; font resolution, shaping and rasterization are supplied by the host.</summary>
public sealed class HlsxTextAtlasImage
{
    HlsxTextAtlasImage(byte[] pixels, int width, int height, HlsxTextAtlasPixelFormat pixelFormat)
    {
        Pixels = pixels;
        Width = width;
        Height = height;
        PixelFormat = pixelFormat;
    }

    public byte[] Pixels { get; }
    public int Width { get; }
    public int Height { get; }
    public int Stride => Width * 4;
    public HlsxTextAtlasPixelFormat PixelFormat { get; }

    public static HlsxTextAtlasImage Build(HlsxTextPlan plan, IReadOnlyDictionary<string, object> materialValues, Func<string, string, HlsxTextLayoutOptions, HlsxTextRaster> rasterize)
    {
        if(!plan.RequiresTexture)
            throw new ArgumentException("There are no text requests to realize.", nameof(plan));
        return Build(plan.Requests, materialValues, rasterize);
    }

    /// <summary>Realizes an ordered compiler request manifest, including manifests transported to another host.</summary>
    public static HlsxTextAtlasImage Build(IReadOnlyList<HlsxTextRequest> requests, IReadOnlyDictionary<string, object> materialValues, Func<string, string, HlsxTextLayoutOptions, HlsxTextRaster> rasterize, HlsxTextAtlasPixelFormat pixelFormat = HlsxTextAtlasPixelFormat.Bgra8)
        => BuildAsync(requests, materialValues, (text, family, layout) => new ValueTask<HlsxTextRaster>(rasterize(text, family, layout)), pixelFormat).GetAwaiter().GetResult();

    /// <summary>Uses the same ordered atlas realization for hosts with asynchronous font rasterization.</summary>
    public static async ValueTask<HlsxTextAtlasImage> BuildAsync(IReadOnlyList<HlsxTextRequest> requests, IReadOnlyDictionary<string, object> materialValues, Func<string, string, HlsxTextLayoutOptions, ValueTask<HlsxTextRaster>> rasterize, HlsxTextAtlasPixelFormat pixelFormat = HlsxTextAtlasPixelFormat.Bgra8)
    {
        int redOffset = pixelFormat switch
        {
            HlsxTextAtlasPixelFormat.Bgra8 => 2,
            HlsxTextAtlasPixelFormat.Rgba8 => 0,
            _ => throw new ArgumentOutOfRangeException(nameof(pixelFormat))
        };
        if(requests.Count == 0 || requests.Count > HlsxTextPlan.MaximumRequests)
            throw new ArgumentException("The text request count is outside the supported range.", nameof(requests));
        Dictionary<(string Text, string Font, HlsxTextLayoutOptions Layout), RasterEntry> shared = new();
        long totalRasterPixels = 0;
        RasterEntry?[,] cells = new RasterEntry?[requests.Count, C.CellsPerRequest];
        HlsxTextNumberFormat?[] formats = new HlsxTextNumberFormat?[requests.Count];
        for(int row = 0; row < requests.Count; row++)
        {
            HlsxTextRequest request = requests[row];
            string content = request.Content.Resolve(materialValues);
            string font = request.FontFamily.Resolve(materialValues);
            if(!request.IsNumber)
            {
                cells[row, C.PrefixCell] = await Get(content, font, request.Layout);
                continue;
            }
            if(!HlsxTextNumberFormat.TryParse(content, out HlsxTextNumberFormat? format) || format == null)
                throw new InvalidOperationException($"Unsupported Text.NumberMask format '{content}'.");
            formats[row] = format;
            cells[row, C.PrefixCell] = await Get(format.Prefix, font);
            cells[row, C.SuffixCell] = await Get(format.Suffix, font);
            for(int digit = 0; digit <= 9; digit++)
                cells[row, C.FirstDigitCell + digit] = await Get(digit.ToString(CultureInfo.InvariantCulture), font);
            cells[row, C.MinusCell] = await Get("-", font);
            cells[row, C.DotCell] = await Get(".", font);
            cells[row, C.InvalidCell] = await Get(HlsxTextNumberFormat.InvalidValueText, font);
        }

        int width = C.MetadataWidth;
        foreach(RasterEntry entry in shared.Values)
            width = Math.Max(width, entry.Raster.Width);
        width = Math.Min(C.MaximumDimension, Math.Max(width, 512));
        int x = 0, y = requests.Count, rowHeight = 0;
        foreach(RasterEntry entry in shared.Values)
        {
            if(entry.Raster.Width == 0 || entry.Raster.Height == 0)
                continue;
            if(x + entry.Raster.Width > width)
            {
                x = 0;
                y += rowHeight;
                rowHeight = 0;
            }
            entry.X = x;
            entry.Y = y;
            x += entry.Raster.Width;
            rowHeight = Math.Max(rowHeight, entry.Raster.Height);
        }
        int height = y + rowHeight;
        if(height > C.MaximumDimension || (long)width * height > C.MaximumPixels)
            throw new InvalidOperationException("The shader text texture exceeds the bounded resource capacity.");
        byte[] pixels = new byte[checked(width * height * 4)];
        // Opaque metadata survives image upload.
        for(int i = 3; i < pixels.Length; i += 4)
            pixels[i] = 255;
        foreach(RasterEntry entry in shared.Values)
        {
            HlsxTextRaster raster = entry.Raster;
            for(int sy = 0; sy < raster.Height; sy++)
                for(int sx = 0; sx < raster.Width; sx++)
                {
                    int destination = ((entry.Y + sy) * width + entry.X + sx) * 4;
                    byte coverage = raster.Pixels[sy * raster.Width + sx];
                    pixels[destination] = coverage;
                    pixels[destination + 1] = coverage;
                    pixels[destination + 2] = coverage;
                }
        }
        for(int row = 0; row < requests.Count; row++)
        {
            HlsxTextNumberFormat? format = formats[row];
            Write(row, 0, C.ReadyMarker); // Ready marker; an unbound texture never looks like valid text.
            Write(row, 1, format?.MinimumIntegerDigits ?? 0);
            Write(row, 2, format?.FractionDigits ?? 0);
            Write(row, 3, format?.Scale ?? 1);
            if(format != null)
                WriteNumberBounds(row);
            for(int cell = 0; cell < C.CellsPerRequest; cell++)
            {
                RasterEntry? entry = cells[row, cell];
                if(entry == null)
                    continue;
                HlsxTextRaster raster = entry.Raster;
                int word = C.HeaderWords + cell * C.WordsPerCell;
                Write(row, word, entry.X);
                Write(row, word + 1, entry.Y);
                Write(row, word + 2, raster.Width);
                Write(row, word + 3, raster.Height);
                Write(row, word + 4, raster.OriginX + C.OriginBias);
                Write(row, word + 5, raster.OriginY + C.OriginBias);
                Write(row, word + 6, raster.AdvanceWidth);
                Write(row, word + 7, raster.LineHeight);
            }
        }
        return new HlsxTextAtlasImage(pixels, width, height, pixelFormat);

        void WriteNumberBounds(int row)
        {
            int left = int.MaxValue, top = int.MaxValue;
            int right = int.MinValue, bottom = int.MinValue;
            int maximumDigitAdvance = 0;
            // All advances are nonnegative. Every component's translated ink
            // stays inside the union of these local boxes plus the largest
            // possible numeric advance (seven digits including fractions).
            for(int cellIndex = 0; cellIndex < C.CellsPerRequest; cellIndex++)
            {
                HlsxTextRaster? component = cells[row, cellIndex]?.Raster;
                if(component == null)
                    continue;
                if(cellIndex >= C.FirstDigitCell && cellIndex < C.MinusCell)
                    maximumDigitAdvance = Math.Max(maximumDigitAdvance, component.AdvanceWidth);
                if(component.Width == 0 || component.Height == 0)
                    continue;
                left = Math.Min(left, component.OriginX);
                top = Math.Min(top, component.OriginY);
                right = Math.Max(right, component.OriginX + component.Width);
                bottom = Math.Max(bottom, component.OriginY + component.Height);
            }
            if(left == int.MaxValue)
                return;
            int maximumAdvance = maximumDigitAdvance * HlsxTextNumberFormat.MaximumIntegerDigits;
            maximumAdvance += cells[row, C.PrefixCell]!.Raster.AdvanceWidth;
            maximumAdvance += cells[row, C.SuffixCell]!.Raster.AdvanceWidth;
            maximumAdvance += cells[row, C.MinusCell]!.Raster.AdvanceWidth;
            maximumAdvance += cells[row, C.DotCell]!.Raster.AdvanceWidth;

            // The texel-center interpolation interval extends half a pixel
            // beyond the stored rectangle. Round outward by one raster pixel.
            left--;
            top--;
            right += maximumAdvance + 1;
            bottom++;
            if(left < -C.OriginBias || top < -C.OriginBias || right >= C.OriginBias || bottom >= C.OriginBias)
                return; // Keep correct rendering when the bound cannot be encoded.
            Write(row, C.NumberBoundsLeftWord, left + C.OriginBias);
            Write(row, C.NumberBoundsTopWord, top + C.OriginBias);
            Write(row, C.NumberBoundsRightWord, right + C.OriginBias);
            Write(row, C.NumberBoundsBottomWord, bottom + C.OriginBias);
        }

        async ValueTask<RasterEntry> Get(string value, string family, HlsxTextLayoutOptions? layout = null)
        {
            if(value.Length > HlsxTextPlan.MaximumTextLength || family.Length > HlsxTextPlan.MaximumTextLength)
                throw new InvalidOperationException("A shader text string or font name exceeds the supported length.");
            layout ??= HlsxTextLayoutOptions.Default;
            var key = (value, family, layout);
            if(shared.TryGetValue(key, out RasterEntry? existing))
                return existing;
            HlsxTextRaster raster = await rasterize(value, family, layout);
            if(raster.Width < 0 || raster.Width > C.MaximumDimension || raster.Height < 0 || raster.Height > C.MaximumDimension || raster.AdvanceWidth < 0 || raster.AdvanceWidth > ushort.MaxValue || raster.LineHeight < 0 || raster.LineHeight > ushort.MaxValue || raster.OriginX < -C.OriginBias || raster.OriginX >= C.OriginBias ||
                raster.OriginY < -C.OriginBias || raster.OriginY >= C.OriginBias || (long)raster.Width * raster.Height != raster.Pixels.Length)
                throw new InvalidOperationException("Invalid or oversized shaped text raster.");
            totalRasterPixels += raster.Pixels.Length;
            if(totalRasterPixels > C.MaximumPixels)
                throw new InvalidOperationException("The shader text raster data exceeds the bounded resource capacity.");
            RasterEntry result = new(raster);
            shared.Add(key, result);
            return result;
        }

        void Write(int row, int word, int value)
        {
            int index = (row * width + word) * 4;
            pixels[index + redOffset] = (byte)(value & 255); // R
            pixels[index + 1] = (byte)(value >> 8);  // G
        }
    }

    sealed class RasterEntry(HlsxTextRaster raster)
    {
        internal HlsxTextRaster Raster { get; } = raster;
        internal int X;
        internal int Y;
    }
}
