namespace Hlsx.Language.ShaderLanguage;

public enum HlsxScreenOrigin : byte
{
    TopLeft = 0,
    BottomLeft = 1
}

public static class HlsxScreenSpaceConvention
{
    public const HlsxScreenOrigin AuthorOrigin = HlsxScreenOrigin.TopLeft;
    public const bool AuthorYIncreasesDown = true;

    public static float ToAuthorPixelY(float nativeY, float height, HlsxScreenOrigin nativeOrigin)
    {
        return nativeOrigin == AuthorOrigin ? nativeY : height - nativeY;
    }

    public static float ToAuthorUvY(float nativeY, HlsxScreenOrigin nativeOrigin)
    {
        return nativeOrigin == AuthorOrigin ? nativeY : 1f - nativeY;
    }

    public static float ToAuthorDeltaY(float nativeDeltaY, HlsxScreenOrigin nativeOrigin)
    {
        return nativeOrigin == AuthorOrigin ? nativeDeltaY : -nativeDeltaY;
    }

    public static string ToAuthorPixelYExpression(string nativeYExpression, string heightExpression, HlsxScreenOrigin nativeOrigin)
    {
        string nativeY = RequireExpression(nativeYExpression, nameof(nativeYExpression));

        if(nativeOrigin == AuthorOrigin)
            return $"({nativeY})";

        string height = RequireExpression(heightExpression, nameof(heightExpression));
        return $"({height}) - ({nativeY})";
    }

    public static string ToAuthorUvYExpression(string nativeYExpression, HlsxScreenOrigin nativeOrigin)
    {
        string nativeY = RequireExpression(nativeYExpression, nameof(nativeYExpression));
        return nativeOrigin == AuthorOrigin ? $"({nativeY})" : $"1.0 - ({nativeY})";
    }

    static string RequireExpression(string expression, string paramName)
    {
        if(string.IsNullOrWhiteSpace(expression))
            throw new ArgumentException("A coordinate expression is required.", paramName);

        return expression.Trim();
    }
}
