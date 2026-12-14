using System.Numerics;

namespace Hlsx.Language.Materials;

public static class ShaderParameterUnitConverter
{
    public static float ResolveScale(ShaderParameterUnit unit, float width, float height)
    {
        float safeWidth = NormalizeDimension(width);
        float safeHeight = NormalizeDimension(height);

        return unit switch
        {
            ShaderParameterUnit.ViewportX => safeWidth,
            ShaderParameterUnit.ViewportY => safeHeight,
            ShaderParameterUnit.ViewportUniform => MathF.Min(safeWidth, safeHeight),
            _ => 1f
        };
    }

    public static float ToCanonical(float authoredValue, ShaderParameterUnit unit, float width, float height) => authoredValue / ResolveScale(unit, width, height);
    public static float ToAuthored(float canonicalValue, ShaderParameterUnit unit, float width, float height) => canonicalValue * ResolveScale(unit, width, height);
    public static object ToCanonical(object value, ShaderParameterUnit unit, float width, float height) => ScaleValue(value, 1f / ResolveScale(unit, width, height));
    public static object ToAuthored(object value, ShaderParameterUnit unit, float width, float height) => ScaleValue(value, ResolveScale(unit, width, height));

    static float NormalizeDimension(float value) => float.IsFinite(value) && value > 0f ? value : 1f;

    static object ScaleValue(object value, float scale) => value switch
    {
        float f => f * scale,
        double d => d * scale,
        Vector2 v => v * scale,
        Vector3 v => v * scale,
        Vector4 v => v * scale,
        float[] values => ScaleArray(values, scale),
        _ => value
    };

    static float[] ScaleArray(float[] values, float scale)
    {
        float[] result = new float[values.Length];
        for(int i = 0; i < values.Length; i++)
            result[i] = values[i] * scale;
        return result;
    }
}
