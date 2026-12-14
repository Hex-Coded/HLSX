using System.Numerics;

namespace Hlsx.Language.AutoParams;

internal static class HlsxScreenSpaceMath
{
    public static float SafeAspect(Vector2 size) => size.Y > 0f ? size.X / size.Y : 0f;
    public static Vector2 SafeDivide(Vector2 value, Vector2 size) => new(size.X > 0f ? value.X / size.X : 0f, size.Y > 0f ? value.Y / size.Y : 0f);
    public static Vector2 SafeInverse(Vector2 size) => new(size.X > 0f ? 1f / size.X : 0f, size.Y > 0f ? 1f / size.Y : 0f);
}
