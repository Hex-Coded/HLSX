using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;
using Docs = Hlsx.Language.StandardLibrary.HlsxStandardLibraryDocumentation;
namespace Hlsx.Language.StandardLibrary.Math3D;
public static class HlsxMath3DLibrary
{
    const string Namespace = "Math3D";
    public static IReadOnlyList<HlsxStandardLibrarySymbol> Symbols { get; } = HlsxCollectionSnapshot.Freeze(new HlsxStandardLibrarySymbol[]
    {
        F("RotateX", ["float3 Math3D.RotateX(float3 value, float angle)"], Docs.Function("Rotates a 3D vector about the positive X axis using a right-handed rotation.", equivalent: "Right-handed X-axis rotation matrix applied to value.", warning: "angle is in radians. Rotation operates around the origin; subtract and restore a pivot to rotate about another center.", example: "float3 rotated = Math3D.RotateX(position, Time);"), """
float3 _Math3D_RotateX(float3 value, float angle)
{
    float s = sin(angle);
    float c = cos(angle);
    return float3(value.x, value.y * c - value.z * s, value.y * s + value.z * c);
}
"""),
        F("RotateY", ["float3 Math3D.RotateY(float3 value, float angle)"], Docs.Function("Rotates a 3D vector about the positive Y axis using a right-handed rotation.", equivalent: "Right-handed Y-axis rotation matrix applied to value.", warning: "angle is in radians. The rotation is around the origin.", example: "float3 rotated = Math3D.RotateY(position, Time);"), """
float3 _Math3D_RotateY(float3 value, float angle)
{
    float s = sin(angle);
    float c = cos(angle);
    return float3(value.x * c + value.z * s, value.y, -value.x * s + value.z * c);
}
"""),
        F("RotateZ", ["float3 Math3D.RotateZ(float3 value, float angle)"], Docs.Function("Rotates a 3D vector about the positive Z axis using a right-handed rotation.", equivalent: "Right-handed Z-axis rotation matrix applied to value.", warning: "angle is in radians. The rotation is around the origin.", example: "float3 rotated = Math3D.RotateZ(position, Time);"), """
float3 _Math3D_RotateZ(float3 value, float angle)
{
    float s = sin(angle);
    float c = cos(angle);
    return float3(value.x * c - value.y * s, value.x * s + value.y * c, value.z);
}
"""),
        F("Rotate", [
            "float3 Math3D.Rotate(float3 value, float3 angles)",
            "float3 Math3D.Rotate(float3 value, float3 angles, float3 center)"
        ], Docs.Function("Rotates a 3D position using Euler angles, applied X then Y then Z.", equivalent: "Right-handed X/Y/Z rotations composed in that order.", warning: "All angles are radians. An optional center is appended after the required value and angles parameters. Rotating SDF sampling coordinates into local space requires the inverse rotation.", example: "float3 rotated = Math3D.Rotate(position, float3(0.0, Time, 0.0), center);"), """
float3 _Math3D_Rotate(float3 value, float3 angles)
{
    return _Math3D_RotateZ(_Math3D_RotateY(_Math3D_RotateX(value, angles.x), angles.y), angles.z);
}

float3 _Math3D_Rotate(float3 value, float3 angles, float3 center)
{
    return _Math3D_Rotate(value - center, angles) + center;
}
""", "Math3D.RotateX", "Math3D.RotateY", "Math3D.RotateZ"),
        F("RotateAround", [
            "float3 Math3D.RotateAround(float3 value, float3 axis, float angle)",
            "float3 Math3D.RotateAround(float3 value, float3 axis, float angle, float3 center)"
        ], Docs.Function("Rotates a 3D position about an arbitrary axis using a right-handed axis-angle rotation.", equivalent: "Rodrigues' rotation formula with a normalized axis, optionally applied about center.", warning: "angle is in radians; a near-zero axis produces no rotation. Without center the rotation axis passes through the origin.", example: "float3 rotated = Math3D.RotateAround(position, float3(1.0, 1.0, 0.0), Time, center);"), """
float3 _Math3D_RotateAround(float3 value, float3 axis, float angle)
{
    float axisLength = length(axis);
    if(axisLength < _Math_Epsilon)
        return value;
    float3 unitAxis = axis / axisLength;
    float s = sin(angle);
    float c = cos(angle);
    return value * c + cross(unitAxis, value) * s + unitAxis * dot(unitAxis, value) * (1.0 - c);
}

float3 _Math3D_RotateAround(float3 value, float3 axis, float angle, float3 center)
{
    return _Math3D_RotateAround(value - center, axis, angle) + center;
}
""", "Math.Epsilon"),
        F("OrthographicRayDirection", [
            "float3 Math3D.OrthographicRayDirection(float3 cameraPosition, float3 cameraTarget)"
        ], Docs.Function("Returns the common normalized direction of all orthographic camera rays.", equivalent: "normalize(cameraTarget - cameraPosition)", warning: "Coincident camera position and target use +Z forward, matching PerspectiveRayDirection.", example: "float3 rayDirection = Math3D.OrthographicRayDirection(cameraPosition, cameraTarget);"), """
float3 _Math3D_OrthographicRayDirection(float3 cameraPosition, float3 cameraTarget)
{
    float3 direction = cameraTarget - cameraPosition;
    float magnitude = length(direction);
    return magnitude < _Math_Epsilon ? float3(0.0, 0.0, 1.0) : direction / magnitude;
}
""", "Math.Epsilon"),
        F("OrthographicRayOrigin", [
            "float3 Math3D.OrthographicRayOrigin(float2 pixelPosition, float2 viewportSize, float3 cameraPosition, float3 cameraTarget, float verticalSpan)",
            "float3 Math3D.OrthographicRayOrigin(float2 pixelPosition, float2 viewportSize, float3 cameraPosition, float3 cameraTarget, float verticalSpan, float3 worldUp)"
        ], Docs.Function("Returns the world-space origin of a parallel orthographic camera ray through a screen pixel.", equivalent: "Camera position offset by the screen pixel's right and up displacements using verticalSpan world units.", warning: "Pixel origin is top-left; verticalSpan is a positive world-space height (absolute value used). Viewport dimensions below 1 are treated as 1. Near-zero verticalSpan is clamped to Math.Epsilon. Camera/up degeneracies use the same fallbacks as PerspectiveRayDirection. The 5-parameter overload assumes Y-up.", example: "float3 rayOrigin = Math3D.OrthographicRayOrigin(pos.xy, Size, cameraPosition, cameraTarget, 4.0);"), """
float3 _Math3D_OrthographicRayOrigin(float2 pixelPosition, float2 viewportSize, float3 cameraPosition, float3 cameraTarget, float verticalSpan, float3 worldUp)
{
    float3 forwardDirection = _Math3D_OrthographicRayDirection(cameraPosition, cameraTarget);
    float upLength = length(worldUp);
    float3 upAxis = upLength < _Math_Epsilon ? float3(0.0, 1.0, 0.0) : worldUp / upLength;
    float3 rightDirection = cross(upAxis, forwardDirection);
    float rightLength = length(rightDirection);
    if(rightLength < _Math_Epsilon)
    {
        float3 fallbackUp = abs(forwardDirection.y) < 0.9 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
        rightDirection = normalize(cross(fallbackUp, forwardDirection));
    }
    else
        rightDirection /= rightLength;

    float3 upDirection = cross(forwardDirection, rightDirection);
    float2 safeSize = max(viewportSize, float2(1.0, 1.0));
    float2 screenPosition = (pixelPosition - safeSize * 0.5) / safeSize.y;
    float span = max(abs(verticalSpan), _Math_Epsilon);
    return cameraPosition + (rightDirection * screenPosition.x - upDirection * screenPosition.y) * span;
}

float3 _Math3D_OrthographicRayOrigin(float2 pixelPosition, float2 viewportSize, float3 cameraPosition, float3 cameraTarget, float verticalSpan)
{
    return _Math3D_OrthographicRayOrigin(pixelPosition, viewportSize, cameraPosition, cameraTarget, verticalSpan, float3(0.0, 1.0, 0.0));
}
""", "Math3D.OrthographicRayDirection", "Math.Epsilon"),
        F("Repeat", ["float3 Math3D.Repeat(float3 value, float3 cellSize)"], Docs.Function("Maps a 3D position into a centered, infinitely repeating cell.", equivalent: "value - floor(value / cellSize + 0.5) * cellSize componentwise.", warning: "Cell sizes use absolute values; zero or near-zero cell sizes leave the corresponding coordinate unchanged. A repetition transform does not preserve a global SDF distance bound across arbitrary scaling or warping.", example: "float3 local = Math3D.Repeat(position, float3(2.0, 2.0, 2.0));"), """
float3 _Math3D_Repeat(float3 value, float3 cellSize)
{
    float3 size = abs(cellSize);
    float3 safeSize = max(size, float3(_Math_Epsilon, _Math_Epsilon, _Math_Epsilon));
    float3 repeated = value - floor(value / safeSize + 0.5) * safeSize;
    return float3(size.x < _Math_Epsilon ? value.x : repeated.x,
                  size.y < _Math_Epsilon ? value.y : repeated.y,
                  size.z < _Math_Epsilon ? value.z : repeated.z);
}
""", "Math.Epsilon"),
        F("RepeatLimited", ["float3 Math3D.RepeatLimited(float3 value, float3 cellSize, int3 cellCount)"], Docs.Function("Maps a 3D position to the nearest cell of a finite, origin-centered regular lattice.", equivalent: "Clamps each axis to cellCount centers, then subtracts the selected center.", warning: "cellCount is the total number of cells along each axis, not the number to either side; counts less than 1 are clamped to 1. For even counts, lattice centers lie at half-cell offsets from the origin. Near-zero cell sizes leave their coordinates unchanged.", example: "float3 local = Math3D.RepeatLimited(position, float3(2.0, 2.0, 2.0), int3(3, 2, 3));"), """
float3 _Math3D_RepeatLimited(float3 value, float3 cellSize, int3 cellCount)
{
    float3 size = abs(cellSize);
    float3 safeSize = max(size, float3(_Math_Epsilon, _Math_Epsilon, _Math_Epsilon));
    int3 count = max(cellCount, int3(1, 1, 1));
    float3 lastIndex = float3(count) - 1.0;
    float3 halfIndex = lastIndex * 0.5;
    float3 nearestIndex = clamp(floor(value / safeSize + halfIndex + 0.5), float3(0.0, 0.0, 0.0), lastIndex);
    float3 repeated = value - (nearestIndex - halfIndex) * safeSize;
    return float3(size.x < _Math_Epsilon ? value.x : repeated.x,
                  size.y < _Math_Epsilon ? value.y : repeated.y,
                  size.z < _Math_Epsilon ? value.z : repeated.z);
}
""", "Math.Epsilon"),
        F("PerspectiveRayDirection", [
            "float3 Math3D.PerspectiveRayDirection(float2 pixelPosition, float2 viewportSize, float3 cameraPosition, float3 cameraTarget, float verticalFovRadians)",
            "float3 Math3D.PerspectiveRayDirection(float2 pixelPosition, float2 viewportSize, float3 cameraPosition, float3 cameraTarget, float verticalFovRadians, float3 worldUp)"
        ], Docs.Function("Returns a normalized world-space perspective ray direction through a screen pixel, looking from cameraPosition toward cameraTarget.", equivalent: "Orthonormal camera basis and vertical field-of-view projection; the image origin is top-left, so increasing pixel Y points downward.", warning: "Field of view is in radians and clamped to (0.001, 3.13). Viewport dimensions below 1 are treated as 1. Coincident camera position/target defaults to forward +Z; zero-length or parallel up vectors use a deterministic fallback. The 5-argument overload uses Y-up.", example: "float3 rayDirection = Math3D.PerspectiveRayDirection(pos.xy, Size, cameraPosition, float3(0.0, 0.0, 0.0), radians(35.0));"), """
float3 _Math3D_PerspectiveRayDirection(float2 pixelPosition, float2 viewportSize, float3 cameraPosition, float3 cameraTarget, float verticalFovRadians, float3 worldUp)
{
    float3 forwardDirection = cameraTarget - cameraPosition;
    float forwardLength = length(forwardDirection);
    if(forwardLength < _Math_Epsilon)
        forwardDirection = float3(0.0, 0.0, 1.0);
    else
        forwardDirection /= forwardLength;

    float3 upAxis = worldUp;
    float upLength = length(upAxis);
    if(upLength < _Math_Epsilon)
        upAxis = float3(0.0, 1.0, 0.0);
    else
        upAxis /= upLength;

    float3 rightDirection = cross(upAxis, forwardDirection);
    float rightLength = length(rightDirection);
    if(rightLength < _Math_Epsilon)
    {
        float3 fallbackUp = abs(forwardDirection.y) < 0.9 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
        rightDirection = normalize(cross(fallbackUp, forwardDirection));
    }
    else
        rightDirection /= rightLength;

    float3 upDirection = cross(forwardDirection, rightDirection);
    float2 safeSize = max(viewportSize, float2(1.0, 1.0));
    float2 screenPosition = (pixelPosition - safeSize * 0.5) / safeSize.y;
    float perspectiveScale = 2.0 * tan(clamp(verticalFovRadians, 0.001, 3.13) * 0.5);
    return normalize(forwardDirection + (rightDirection * screenPosition.x - upDirection * screenPosition.y) * perspectiveScale);
}

float3 _Math3D_PerspectiveRayDirection(float2 pixelPosition, float2 viewportSize, float3 cameraPosition, float3 cameraTarget, float verticalFovRadians)
{
    return _Math3D_PerspectiveRayDirection(pixelPosition, viewportSize, cameraPosition, cameraTarget, verticalFovRadians, float3(0.0, 1.0, 0.0));
}
""", "Math.Epsilon")
    });
    static HlsxStandardLibrarySymbol F(string name, IReadOnlyList<string> signatures, HlsxDocumentation documentation, string hlsl, params string[] dependencies) => new(Namespace, name, HlsxStandardLibrarySymbolKind.Function, signatures, documentation, hlsl, dependencies);
}
