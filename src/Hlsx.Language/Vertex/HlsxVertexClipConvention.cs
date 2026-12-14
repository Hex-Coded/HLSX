namespace Hlsx.Language.Vertex;

/// <summary>Native clip-depth range used by a graphics backend after HLSX vertex semantics have been resolved.</summary>
public enum HlsxVertexClipDepthRange
{
    ZeroToOne,
    NegativeOneToOne
}

/// <summary>Direction of positive native clip-space Y after raster-space conversion.</summary>
public enum HlsxVertexClipYAxis
{
    Up,
    Down
}

/// <summary>
/// Describes only the native clip-space differences a backend must resolve for the canonical HLSX vertex model.
/// HLSX authoring space remains top-left-origin pixel space with Y increasing downward.
/// </summary>
public readonly record struct HlsxVertexClipConvention(HlsxVertexClipDepthRange DepthRange, HlsxVertexClipYAxis YAxis)
{
    public float MapDepth(float depth)
    {
        float centeredDepth = Math.Max(-0.5f, Math.Min(0.5f, depth));
        return DepthRange switch
        {
            HlsxVertexClipDepthRange.ZeroToOne => centeredDepth + 0.5f,
            HlsxVertexClipDepthRange.NegativeOneToOne => centeredDepth * 2f,
            _ => throw new ArgumentOutOfRangeException(nameof(DepthRange))
        };
    }

    public float MapNormalizedRasterY(float normalizedRasterY)
    {
        return YAxis switch
        {
            HlsxVertexClipYAxis.Up => 1f - normalizedRasterY * 2f,
            HlsxVertexClipYAxis.Down => normalizedRasterY * 2f - 1f,
            _ => throw new ArgumentOutOfRangeException(nameof(YAxis))
        };
    }
}
