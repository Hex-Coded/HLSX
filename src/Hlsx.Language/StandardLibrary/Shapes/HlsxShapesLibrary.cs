using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;
using Docs = Hlsx.Language.StandardLibrary.HlsxStandardLibraryDocumentation;
namespace Hlsx.Language.StandardLibrary.Shapes;
public static class HlsxShapesLibrary
{
    const string Namespace = "Shapes";
    public static IReadOnlyList<HlsxStandardLibrarySymbol> Symbols { get; } = HlsxCollectionSnapshot.Freeze(new HlsxStandardLibrarySymbol[]
    {
        F("Circle", ["float Shapes.Circle(float2 value, float radius)"], Docs.Function("Returns signed distance to a circle centered at the origin.", equivalent: "length(value) - abs(radius)", warning: "The input coordinates and radius must use the same units.", example: "float distance = Shapes.Circle(centeredUv, 0.3);"), """
float _Shapes_Circle(float2 value, float radius)
{
    return length(value) - abs(radius);
}
"""),
        F("Ellipse",
            ["float Shapes.Ellipse(float2 value, float2 radius)"],
            Docs.Function(
                "Returns an approximate signed distance to an axis-aligned ellipse centered at the origin.",
                equivalent: "Scaled radial distance in normalized ellipse space.",
                warning: "Unlike Circle, the value is exact on the boundary but only an approximation away from it.",
                example: "float distance = Shapes.Ellipse(centeredUv, float2(0.4, 0.2));",
                facts: [Docs.Info("radius.x", "Horizontal radius"), Docs.Info("radius.y", "Vertical radius")]),
            """
float _Shapes_Ellipse(float2 value, float2 radius)
{
    float2 safeRadius = max(abs(radius), float2(_Math_Epsilon, _Math_Epsilon));
    float normalizedRadius = length(value / safeRadius);
    return (normalizedRadius - 1.0) * min(safeRadius.x, safeRadius.y);
}
""",
            "Math.Epsilon"),
        F("Box", ["float Shapes.Box(float2 value, float2 halfSize)"], Docs.Function("Returns signed distance to an axis-aligned box centered at the origin.", equivalent: "Distance to abs(value) - abs(halfSize).", warning: "halfSize represents center-to-edge extents, not full width and height.", example: "float distance = Shapes.Box(centeredUv, float2(0.4, 0.2));"), """
float _Shapes_Box(float2 value, float2 halfSize)
{
    float2 delta = abs(value) - abs(halfSize);
    return length(max(delta, 0.0)) + min(max(delta.x, delta.y), 0.0);
}
"""),
        F("RoundedBox", ["float Shapes.RoundedBox(float2 value, float2 halfSize, float radius)"], Docs.Function("Returns signed distance to an axis-aligned box with rounded corners.", equivalent: "Box distance after shrinking the extents by the corner radius.", warning: "The radius is clamped to the smaller half extent so the shape cannot invert.", example: "float distance = Shapes.RoundedBox(centeredUv, float2(0.4, 0.2), 0.05);"), """
float _Shapes_RoundedBox(float2 value, float2 halfSize, float radius)
{
    float2 safeHalfSize = abs(halfSize);
    float safeRadius = min(max(radius, 0.0), min(safeHalfSize.x, safeHalfSize.y));
    float2 delta = abs(value) - safeHalfSize + safeRadius;
    return length(max(delta, 0.0)) + min(max(delta.x, delta.y), 0.0) - safeRadius;
}
"""),
        F("Segment", ["float Shapes.Segment(float2 value, float2 segmentStart, float2 segmentEnd)"], Docs.Function("Returns unsigned distance to the nearest position on a finite segment.", range: "0 or greater", equivalent: "Distance to the clamped projection onto segmentStart..segmentEnd.", warning: "A zero-length segment is treated as a single position and has no negative interior.", example: "float distance = Shapes.Segment(centeredUv, float2(-0.3, 0.0), float2(0.3, 0.0));"), """
float _Shapes_Segment(float2 value, float2 segmentStart, float2 segmentEnd)
{
    float2 segmentVector = segmentEnd - segmentStart;
    float denominator = max(dot(segmentVector, segmentVector), 0.000000000001);
    float amount = saturate(dot(value - segmentStart, segmentVector) * rcp(denominator));
    float2 nearest = segmentStart + segmentVector * amount;
    return length(value - nearest);
}
"""),
        F("Capsule", ["float Shapes.Capsule(float2 value, float2 segmentStart, float2 segmentEnd, float radius)"], Docs.Function("Returns signed distance to a finite segment expanded by a circular radius.", equivalent: "Shapes.Segment(value, segmentStart, segmentEnd) - abs(radius)", warning: "A zero-length segment becomes a circle centered at segmentStart.", example: "float distance = Shapes.Capsule(centeredUv, float2(-0.3, 0.0), float2(0.3, 0.0), 0.08);"), """
float _Shapes_Capsule(float2 value, float2 segmentStart, float2 segmentEnd, float radius)
{
    return _Shapes_Segment(value, segmentStart, segmentEnd) - abs(radius);
}
""", "Shapes.Segment"),
        F("Hexagon", ["float Shapes.Hexagon(float2 value, float radius)"], Docs.Function("Returns signed distance to a regular flat-sided hexagon centered at the origin.", equivalent: "Exact Euclidean distance to the nearest finite hexagon edge after symmetry folding.", warning: "radius is the center-to-flat distance; corner distance is larger.", example: "float distance = Shapes.Hexagon(centeredUv, 0.3);"), """
float _Shapes_Hexagon(float2 value, float radius)
{
    const float3 hexagonFold = float3(-0.8660254037844386, 0.5, 0.5773502691896258);
    float safeRadius = abs(radius);
    float2 foldedValue = abs(value);
    foldedValue -= 2.0 * min(dot(hexagonFold.xy, foldedValue), 0.0) * hexagonFold.xy;
    foldedValue -= float2(clamp(foldedValue.x, -hexagonFold.z * safeRadius, hexagonFold.z * safeRadius), safeRadius);
    return length(foldedValue) * sign(foldedValue.y);
}
"""),
        F("Triangle", ["float Shapes.Triangle(float2 value, float2 vertexA, float2 vertexB, float2 vertexC)"], Docs.Function("Returns signed distance to a triangle defined by three vertices.", equivalent: "Minimum edge distance with a winding-aware inside sign.", warning: "Degenerate or collinear vertices produce an unsigned distance to the remaining edges.", example: "float distance = Shapes.Triangle(centeredUv, float2(0.0, -0.35), float2(0.3, 0.2), float2(-0.3, 0.2));"), """
float _Shapes_TriangleCross(float2 a, float2 b)
{
    return a.x * b.y - a.y * b.x;
}
float _Shapes_Triangle(float2 value, float2 vertexA, float2 vertexB, float2 vertexC)
{
    float2 edgeA = vertexB - vertexA;
    float2 edgeB = vertexC - vertexB;
    float2 edgeC = vertexA - vertexC;
    float2 relativeA = value - vertexA;
    float2 relativeB = value - vertexB;
    float2 relativeC = value - vertexC;
    float amountA = saturate(dot(relativeA, edgeA) * rcp(max(dot(edgeA, edgeA), 0.000000000001)));
    float amountB = saturate(dot(relativeB, edgeB) * rcp(max(dot(edgeB, edgeB), 0.000000000001)));
    float amountC = saturate(dot(relativeC, edgeC) * rcp(max(dot(edgeC, edgeC), 0.000000000001)));
    float2 nearestA = relativeA - edgeA * amountA;
    float2 nearestB = relativeB - edgeB * amountB;
    float2 nearestC = relativeC - edgeC * amountC;
    float distanceSquared = min(dot(nearestA, nearestA), min(dot(nearestB, nearestB), dot(nearestC, nearestC)));
    float doubledArea = _Shapes_TriangleCross(vertexB - vertexA, vertexC - vertexA);
    float orientation = sign(doubledArea);
    float sideA = orientation * _Shapes_TriangleCross(edgeA, relativeA);
    float sideB = orientation * _Shapes_TriangleCross(edgeB, relativeB);
    float sideC = orientation * _Shapes_TriangleCross(edgeC, relativeC);
    float inside = step(0.000000000001, abs(doubledArea)) * step(0.0, min(sideA, min(sideB, sideC)));
    return sqrt(max(distanceSquared, 0.0)) * lerp(1.0, -1.0, inside);
}
"""),
        F("EquilateralTriangle", ["float Shapes.EquilateralTriangle(float2 value, float radius)"], Docs.Function("Returns signed distance to a centered equilateral triangle.", equivalent: "Shapes.Triangle with three vertices on a circle.", warning: "radius is the center-to-vertex distance, unlike Shapes.Hexagon's center-to-flat radius.", example: "float distance = Shapes.EquilateralTriangle(centeredUv, 0.35);"), """
float _Shapes_EquilateralTriangle(float2 value, float radius)
{
    float safeRadius = abs(radius);
    float2 vertexA = float2(0.0, -safeRadius);
    float2 vertexB = float2(0.8660254037844386 * safeRadius, 0.5 * safeRadius);
    float2 vertexC = float2(-0.8660254037844386 * safeRadius, 0.5 * safeRadius);
    return _Shapes_Triangle(value, vertexA, vertexB, vertexC);
}
""", "Shapes.Triangle"),
        F("Heart",
            ["float Shapes.Heart(float2 value, float size)"],
            Docs.Function(
                "Returns signed distance to a stylized upright heart centered at the origin.",
                equivalent: "Union of two circular lobes and a downward triangular body.",
                warning: "The composed field is intended for rendering and shaping; it is not perfectly distance-preserving where the three parts overlap.",
                example: "float distance = Shapes.Heart(centeredUv, 0.35);",
                facts: [Docs.Info("Orientation", "Lobes upward · tip downward"), Docs.Info("Size", "Approximate outer extent")]),
            """
float _Shapes_Heart(float2 value, float size)
{
    float safeSize = max(abs(size), _Math_Epsilon);
    float2 normalizedValue = value * rcp(safeSize);
    float leftLobe = _Shapes_Circle(normalizedValue - float2(-0.32, -0.20), 0.42);
    float rightLobe = _Shapes_Circle(normalizedValue - float2(0.32, -0.20), 0.42);
    float body = _Shapes_Triangle(normalizedValue, float2(-0.68, -0.05), float2(0.68, -0.05), float2(0.0, 0.95));
    return min(min(leftLobe, rightLobe), body) * safeSize;
}
""",
            "Math.Epsilon",
            "Shapes.Circle",
            "Shapes.Triangle"),
        F("Star",
            ["float Shapes.Star(float2 value, float outerRadius, float innerRadius, int pointCount)"],
            Docs.Function(
                "Returns signed distance to a regular star with alternating outer and inner radii.",
                equivalent: "Exact distance to a 2 * pointCount vertex polygon after rotational symmetry folding.",
                warning: "pointCount is clamped to 3..16. innerRadius is clamped to the outer radius.",
                example: "float distance = Shapes.Star(centeredUv, 0.4, 0.18, 5);",
                facts: [Docs.Info("Orientation", "One outer tip faces upward"), Docs.Info("Point count", "3 to 16")]),
            """
float _Shapes_Star(float2 value, float outerRadius, float innerRadius, int pointCount)
{
    int safePointCount = clamp(pointCount, 3, 16);
    float safeOuterRadius = max(abs(outerRadius), _Math_Epsilon);
    float safeInnerRadius = clamp(abs(innerRadius), _Math_Epsilon, safeOuterRadius);
    float sectorAngle = _Math_Tau * rcp(float(safePointCount));
    float halfSectorAngle = sectorAngle * 0.5;
    float angle = atan2(value.y, value.x) + _Math_HalfPi;
    float foldedAngle = frac((angle + halfSectorAngle) * rcp(sectorAngle)) * sectorAngle - halfSectorAngle;
    float radialDistance = length(value);
    float foldedSine;
    float foldedCosine;
    float halfSectorSine;
    float halfSectorCosine;
    sincos(foldedAngle, foldedSine, foldedCosine);
    sincos(halfSectorAngle, halfSectorSine, halfSectorCosine);
    float2 foldedValue = float2(foldedCosine, abs(foldedSine)) * radialDistance;
    float2 outerVertex = float2(safeOuterRadius, 0.0);
    float2 innerVertex = float2(halfSectorCosine, halfSectorSine) * safeInnerRadius;
    float2 edgeVector = innerVertex - outerVertex;
    float edgeLengthSquared = max(dot(edgeVector, edgeVector), _Math_Epsilon * _Math_Epsilon);
    float edgeAmount = saturate(dot(foldedValue - outerVertex, edgeVector) * rcp(edgeLengthSquared));
    float2 edgeDelta = foldedValue - (outerVertex + edgeVector * edgeAmount);
    float distance = sqrt(max(dot(edgeDelta, edgeDelta), 0.0));
    float side = edgeVector.x * (foldedValue.y - outerVertex.y) - edgeVector.y * (foldedValue.x - outerVertex.x);
    float inside = step(0.0, side);
    return distance * lerp(1.0, -1.0, inside);
}
""",
            "Math.Epsilon",
            "Math.HalfPi",
            "Math.Tau"),
        F("RegularPolygon",
            ["float Shapes.RegularPolygon(float2 value, float radius, uint sides)"],
            Docs.Function(
                "Returns signed distance to a centered regular polygon with one vertex facing upward.",
                equivalent: "Fold the point into one edge sector and measure exact distance to that finite edge.",
                warning: "sides is clamped to 3..64. radius is the center-to-vertex distance, unlike Shapes.Hexagon's center-to-flat radius.",
                example: "float distance = Shapes.RegularPolygon(centeredUv, 0.35, 7u);",
                facts: [Docs.Info("Orientation", "One vertex faces upward"), Docs.Info("Side count", "3 to 64")]),
            """
float _Shapes_RegularPolygon(float2 value, float radius, uint sides)
{
    uint safeSides = clamp(sides, 3u, 64u);
    float safeRadius = max(abs(radius), _Math_Epsilon);
    float sectorAngle = _Math_Tau * rcp(float(safeSides));
    float halfSectorAngle = sectorAngle * 0.5;
    float baseEdgeNormalAngle = -_Math_HalfPi + halfSectorAngle;
    float angle = atan2(value.y, value.x);
    float foldedAngle = frac((angle - baseEdgeNormalAngle) * rcp(sectorAngle) + 0.5) * sectorAngle - halfSectorAngle;
    float radialDistance = length(value);
    float sineValue;
    float cosineValue;
    sincos(foldedAngle, sineValue, cosineValue);
    float2 foldedValue = float2(cosineValue, sineValue) * radialDistance;
    float halfSectorSine;
    float halfSectorCosine;
    sincos(halfSectorAngle, halfSectorSine, halfSectorCosine);
    float apothem = safeRadius * halfSectorCosine;
    float halfEdgeLength = safeRadius * halfSectorSine;
    float2 nearestBoundary = float2(apothem, clamp(foldedValue.y, -halfEdgeLength, halfEdgeLength));
    float distance = length(foldedValue - nearestBoundary);
    float inside = step(foldedValue.x, apothem);
    return distance * lerp(1.0, -1.0, inside);
}
""",
            "Math.Epsilon",
            "Math.HalfPi",
            "Math.Tau"),
        F("Arc",
            ["float Shapes.Arc(float2 value, float radius, float startAngle, float sweepAngle)"],
            Docs.Function(
                "Returns unsigned distance to a finite circular arc path.",
                equivalent: "Distance to the circle while the point angle lies within the sweep, otherwise distance to the nearest arc endpoint.",
                warning: "Angles are radians. sweepAngle is clamped to one full turn; positive follows increasing atan2 angle and negative reverses direction.",
                example: "float distance = Shapes.Arc(centeredUv, 0.35, -Math.HalfPi, progress * Math.Tau);",
                facts:
                [
                    Docs.Info("0 radians", "+X direction"),
                    Docs.Info("Positive sweep", "Increasing atan2 angle; visually clockwise in +Y-down screen coordinates"),
                    Docs.Info("Negative sweep", "Opposite direction")
                ]),
            """
struct _Shapes_ArcState
{
    float2 startValue;
    float2 endValue;
    float safeRadius;
    float radialDistance;
    float sweepMagnitude;
    float angleMask;
    float arcDistance;
};
_Shapes_ArcState _Shapes_EvaluateArc(float2 value, float radius, float startAngle, float sweepAngle)
{
    _Shapes_ArcState state;
    state.safeRadius = abs(radius);
    float safeSweep = clamp(sweepAngle, -_Math_Tau, _Math_Tau);
    state.sweepMagnitude = abs(safeSweep);
    float sweepDirection = step(0.0, safeSweep) * 2.0 - 1.0;
    float startSine;
    float startCosine;
    float endSine;
    float endCosine;
    sincos(startAngle, startSine, startCosine);
    sincos(startAngle + safeSweep, endSine, endCosine);
    float2 startDirection = float2(startCosine, startSine);
    state.startValue = startDirection * state.safeRadius;
    state.endValue = float2(endCosine, endSine) * state.safeRadius;
    state.radialDistance = length(value);
    float relativeAngle = atan2(startDirection.x * value.y - startDirection.y * value.x, dot(startDirection, value)) * sweepDirection;
    float wrappedAngle = frac(relativeAngle * (_Math_InvPi * 0.5) + 1.0) * _Math_Tau;
    float withinSweep = step(wrappedAngle, state.sweepMagnitude);
    float fullSweep = step(_Math_Tau - _Math_Epsilon, state.sweepMagnitude);
    float atOrigin = 1.0 - step(_Math_Epsilon, state.radialDistance);
    float nonzeroSweep = step(_Math_Epsilon, state.sweepMagnitude);
    state.angleMask = max(max(withinSweep, fullSweep), atOrigin * nonzeroSweep);
    float2 startDelta = value - state.startValue;
    float2 endDelta = value - state.endValue;
    float endpointDistance = sqrt(max(min(dot(startDelta, startDelta), dot(endDelta, endDelta)), 0.0));
    float circleDistance = abs(state.radialDistance - state.safeRadius);
    state.arcDistance = lerp(endpointDistance, circleDistance, state.angleMask);
    return state;
}
float _Shapes_Arc(float2 value, float radius, float startAngle, float sweepAngle)
{
    _Shapes_ArcState state = _Shapes_EvaluateArc(value, radius, startAngle, sweepAngle);
    return state.arcDistance;
}
""",
            "Math.Epsilon",
            "Math.InvPi",
            "Math.Tau"),
        F("Sector",
            ["float Shapes.Sector(float2 value, float radius, float startAngle, float sweepAngle)"],
            Docs.Function(
                "Returns signed distance to a filled circular sector centered at the origin.",
                equivalent: "Distance to the outer arc and two radial boundaries with an angular-and-radius inside sign.",
                warning: "Angles follow Shapes.Arc. A full-turn sweep becomes a circle; a zero sweep degenerates to a radial segment.",
                example: "float distance = Shapes.Sector(centeredUv, 0.8, -0.5, 1.0);",
                facts:
                [
                    Docs.Info("0 radians", "+X direction"),
                    Docs.Info("Positive sweep", "Increasing atan2 angle; visually clockwise in +Y-down screen coordinates"),
                    Docs.Positive("Wheel slices", "Subtract an inner Shapes.Circle from the sector to create an annular slice")
                ]),
            """
float _Shapes_Sector(float2 value, float radius, float startAngle, float sweepAngle)
{
    _Shapes_ArcState arcState = _Shapes_EvaluateArc(value, radius, startAngle, sweepAngle);
    float radiusSquared = max(arcState.safeRadius * arcState.safeRadius, 0.000000000001);
    float inverseRadiusSquared = rcp(radiusSquared);
    float startAmount = saturate(dot(value, arcState.startValue) * inverseRadiusSquared);
    float endAmount = saturate(dot(value, arcState.endValue) * inverseRadiusSquared);
    float2 startDelta = value - arcState.startValue * startAmount;
    float2 endDelta = value - arcState.endValue * endAmount;
    float radialBoundaryDistance = sqrt(max(min(dot(startDelta, startDelta), dot(endDelta, endDelta)), 0.0));
    float fullSweep = step(_Math_Tau - _Math_Epsilon, arcState.sweepMagnitude);
    float boundaryDistance = lerp(min(arcState.arcDistance, radialBoundaryDistance), arcState.arcDistance, fullSweep);
    float insideRadius = step(arcState.radialDistance, arcState.safeRadius);
    float nonzeroSweep = step(_Math_Epsilon, arcState.sweepMagnitude);
    float inside = arcState.angleMask * insideRadius * max(nonzeroSweep, fullSweep);
    return boundaryDistance * lerp(1.0, -1.0, inside);
}
""",
            "Math.Epsilon",
            "Math.Tau",
            "Shapes.Arc"),
        F("Union",
            ["float Shapes.Union(float a, float b)"],
            Docs.Function("Combines two signed-distance fields by keeping their union.", equivalent: "min(a, b)", warning: "Both inputs should use compatible signed-distance units and coordinate scales.", example: "float shape = Shapes.Union(circle, box);"),
            """
float _Shapes_Union(float a, float b)
{
    return min(a, b);
}
"""),
        F("Intersection",
            ["float Shapes.Intersection(float a, float b)"],
            Docs.Function("Keeps only the overlapping interior of two signed-distance fields.", equivalent: "max(a, b)", warning: "Both inputs should use compatible signed-distance units and coordinate scales.", example: "float overlap = Shapes.Intersection(circle, box);"),
            """
float _Shapes_Intersection(float a, float b)
{
    return max(a, b);
}
"""),
        F("Subtract",
            ["float Shapes.Subtract(float a, float b)"],
            Docs.Function("Subtracts signed-distance field b from field a.", equivalent: "max(a, -b)", warning: "Argument order matters: b is removed from a.", example: "float cutout = Shapes.Subtract(body, hole);"),
            """
float _Shapes_Subtract(float a, float b)
{
    return max(a, -b);
}
"""),
        F("SmoothUnion",
            ["float Shapes.SmoothUnion(float a, float b, float smoothness)"],
            Docs.Function("Blends the union of two signed-distance fields across a smooth transition.", equivalent: "Polynomial smooth minimum.", warning: "Smoothness is treated as an absolute distance and raised to Math.Epsilon when zero.", example: "float blob = Shapes.SmoothUnion(circleA, circleB, 0.08);"),
            """
float _Shapes_SmoothUnion(float a, float b, float smoothness)
{
    float k = max(abs(smoothness), _Math_Epsilon);
    float h = saturate(0.5 + 0.5 * (b - a) / k);
    return lerp(b, a, h) - k * h * (1.0 - h);
}
""",
            "Math.Epsilon"),
        F("SmoothIntersection",
            ["float Shapes.SmoothIntersection(float a, float b, float smoothness)"],
            Docs.Function("Blends the intersection of two signed-distance fields across a smooth transition.", equivalent: "Polynomial smooth maximum.", warning: "Smoothness is treated as an absolute distance and raised to Math.Epsilon when zero.", example: "float lens = Shapes.SmoothIntersection(circleA, circleB, 0.04);"),
            """
float _Shapes_SmoothIntersection(float a, float b, float smoothness)
{
    float k = max(abs(smoothness), _Math_Epsilon);
    float h = saturate(0.5 - 0.5 * (b - a) / k);
    return lerp(b, a, h) + k * h * (1.0 - h);
}
""",
            "Math.Epsilon"),
        F("SmoothSubtract",
            ["float Shapes.SmoothSubtract(float a, float b, float smoothness)"],
            Docs.Function("Smoothly subtracts signed-distance field b from field a.", equivalent: "Polynomial smooth maximum of a and -b.", warning: "Argument order matters: b is removed from a.", example: "float carved = Shapes.SmoothSubtract(body, hole, 0.03);"),
            """
float _Shapes_SmoothSubtract(float a, float b, float smoothness)
{
    float k = max(abs(smoothness), _Math_Epsilon);
    float h = saturate(0.5 - 0.5 * (a + b) / k);
    return lerp(a, -b, h) + k * h * (1.0 - h);
}
""",
            "Math.Epsilon"),
        F("Round",
            ["float Shapes.Round(float distance, float radius)"],
            Docs.Function("Expands a signed-distance field outward to round its corners and edges.", equivalent: "distance - abs(radius)", warning: "This changes the boundary by the supplied distance rather than changing the original primitive geometry.", example: "float rounded = Shapes.Round(boxDistance, 0.03);"),
            """
float _Shapes_Round(float distance, float radius)
{
    return distance - abs(radius);
}
"""),
        F("Onion",
            ["float Shapes.Onion(float distance, float thickness)"],
            Docs.Function("Converts a signed-distance field into a centered shell.", equivalent: "abs(distance) - abs(thickness)", warning: "The resulting shell extends by thickness on both sides of the original boundary.", example: "float ringDistance = Shapes.Onion(circleDistance, 0.02);"),
            """
float _Shapes_Onion(float distance, float thickness)
{
    return abs(distance) - abs(thickness);
}
""")

    });
    static HlsxStandardLibrarySymbol F(string name, IReadOnlyList<string> signatures, HlsxDocumentation documentation, string hlsl, params string[] dependencies) => new(Namespace, name, HlsxStandardLibrarySymbolKind.Function, signatures, documentation, hlsl, dependencies);
}
