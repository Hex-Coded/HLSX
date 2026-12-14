namespace Hlsx.Language.Text;

/// <summary>Portable sampled-texture ABI. All metadata uses exact UNORM byte pairs.</summary>
public static class HlsxTextAtlasLayout
{
    public const int RasterSize = 80;
    public const int Spread = 8;
    public const int MaximumDimension = 4096;
    public const int MaximumPixels = 4 * 1024 * 1024;
    public const int CellsPerRequest = 15;
    public const int HeaderWords = 8;
    // A shader must not read rows produced by the older four-word layout.
    internal const int ReadyMarker = 2;
    // Optional conservative numeric ink bounds in raster pixels. A zero
    // rectangle disables culling (e.g. if a bound cannot fit the word ABI).
    internal const int NumberBoundsLeftWord = 4;
    internal const int NumberBoundsTopWord = 5;
    internal const int NumberBoundsRightWord = 6;
    internal const int NumberBoundsBottomWord = 7;
    public const int WordsPerCell = 8;
    public const int MetadataWidth = HeaderWords + CellsPerRequest * WordsPerCell;
    public const int OriginBias = 32768;
    public const int PrefixCell = 0;
    public const int SuffixCell = 1;
    public const int FirstDigitCell = 2;
    public const int MinusCell = 12;
    public const int DotCell = 13;
    public const int InvalidCell = 14;
}
