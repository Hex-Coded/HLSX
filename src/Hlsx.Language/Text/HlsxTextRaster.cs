namespace Hlsx.Language.Text;

/// <summary>A shaped run at the shared raster em size. Values above 128 are inside ink.</summary>
public sealed record HlsxTextRaster(int Width, int Height, int OriginX, int OriginY,
    int AdvanceWidth, int LineHeight, byte[] Pixels);
