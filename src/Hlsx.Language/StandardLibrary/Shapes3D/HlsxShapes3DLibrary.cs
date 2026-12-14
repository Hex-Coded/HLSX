using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;
using Docs = Hlsx.Language.StandardLibrary.HlsxStandardLibraryDocumentation;
namespace Hlsx.Language.StandardLibrary.Shapes3D;
public static class HlsxShapes3DLibrary
{
    const string Namespace = "Shapes3D";
    public static IReadOnlyList<HlsxStandardLibrarySymbol> Symbols { get; } = HlsxCollectionSnapshot.Freeze(new HlsxStandardLibrarySymbol[]
    {
        F("Sphere", ["float Shapes3D.Sphere(float3 value, float radius)"], Docs.Function("Returns exact signed distance to a sphere centered at the origin.", equivalent: "length(value) - abs(radius)", warning: "value and radius must share the same spatial units.", example: "float distance = Shapes3D.Sphere(position, 1.0);"), """
float _Shapes3D_Sphere(float3 value, float radius)
{
    return length(value) - abs(radius);
}
"""),
        F("Box", ["float Shapes3D.Box(float3 value, float3 halfSize)"], Docs.Function("Returns exact signed distance to an axis-aligned box centered at the origin.", equivalent: "Distance to abs(value) - abs(halfSize).", warning: "halfSize contains center-to-face extents, not the full box dimensions.", example: "float distance = Shapes3D.Box(position, float3(0.5, 0.5, 0.5));"), """
float _Shapes3D_Box(float3 value, float3 halfSize)
{
    float3 delta = abs(value) - abs(halfSize);
    return length(max(delta, 0.0)) + min(max(delta.x, max(delta.y, delta.z)), 0.0);
}
"""),
        F("RoundedBox", ["float Shapes3D.RoundedBox(float3 value, float3 halfSize, float radius)"], Docs.Function("Returns signed distance to a box whose edges and corners have been rounded.", equivalent: "Box distance with inward-adjusted extents, minus rounding radius.", warning: "radius is clamped to the smallest absolute half extent; a nonpositive radius produces a sharp box.", example: "float distance = Shapes3D.RoundedBox(position, float3(0.5, 0.5, 0.5), 0.1);"), """
float _Shapes3D_RoundedBox(float3 value, float3 halfSize, float radius)
{
    float3 safeHalfSize = abs(halfSize);
    float safeRadius = min(max(radius, 0.0), min(safeHalfSize.x, min(safeHalfSize.y, safeHalfSize.z)));
    float3 delta = abs(value) - safeHalfSize + safeRadius;
    return length(max(delta, 0.0)) + min(max(delta.x, max(delta.y, delta.z)), 0.0) - safeRadius;
}
"""),
        F("Ellipsoid", ["float Shapes3D.Ellipsoid(float3 value, float3 radii)"], Docs.Function("Returns a practical signed-distance estimate for an axis-aligned ellipsoid centered at the origin.", equivalent: "First-order ellipsoid distance estimator based on normalized radial lengths.", warning: "This is an approximation, not a guaranteed exact or conservative signed-distance bound. Radii below Math.Epsilon are clamped. Use cautious raymarch step sizes for strongly eccentric ellipsoids.", example: "float distance = Shapes3D.Ellipsoid(position, float3(0.7, 1.1, 0.4));"), """
float _Shapes3D_Ellipsoid(float3 value, float3 radii)
{
    float3 r = max(abs(radii), float3(_Math_Epsilon, _Math_Epsilon, _Math_Epsilon));
    float scaledLength = length(value / r);
    float gradientLength = length(value / (r * r));
    if(gradientLength < _Math_Epsilon)
        return -min(r.x, min(r.y, r.z));
    return scaledLength * (scaledLength - 1.0) / gradientLength;
}
""", "Math.Epsilon"),
        F("CappedCone", ["float Shapes3D.CappedCone(float3 value, float bottomRadius, float topRadius, float halfHeight)"], Docs.Function("Returns signed distance to a Y-axis truncated cone with flat top and bottom caps.", equivalent: "Minimum distance to the two-dimensional radial cross-section of a capped frustum.", warning: "bottomRadius is at Y=-halfHeight; topRadius is at Y=+halfHeight. Radii use absolute values and halfHeight is clamped above Math.Epsilon.", example: "float distance = Shapes3D.CappedCone(position, 0.6, 0.2, 0.8);"), """
float _Shapes3D_CappedCone(float3 value, float bottomRadius, float topRadius, float halfHeight)
{
    float bottom = abs(bottomRadius);
    float top = abs(topRadius);
    float h = max(abs(halfHeight), _Math_Epsilon);
    float2 section = float2(length(value.xz), value.y);
    float2 topCorner = float2(top, h);
    float2 side = float2(top - bottom, 2.0 * h);
    float2 capDelta = float2(section.x - min(section.x, section.y < 0.0 ? bottom : top), abs(section.y) - h);
    float fraction = saturate(dot(topCorner - section, side) / max(dot(side, side), _Math_Epsilon * _Math_Epsilon));
    float2 sideDelta = section - topCorner + side * fraction;
    float signValue = sideDelta.x < 0.0 && capDelta.y < 0.0 ? -1.0 : 1.0;
    return signValue * sqrt(min(dot(capDelta, capDelta), dot(sideDelta, sideDelta)));
}
""", "Math.Epsilon"),
        F("BoxFrame", ["float Shapes3D.BoxFrame(float3 value, float3 halfSize, float thickness)"], Docs.Function("Returns signed distance to the twelve solid edges of a box-shaped frame.", equivalent: "Minimum distance to the union of the three perpendicular edge-bar families.", warning: "halfSize is center-to-face extent and thickness is nonnegative. A zero thickness describes infinitely thin edges.", example: "float distance = Shapes3D.BoxFrame(position, float3(0.6, 0.6, 0.6), 0.06);"), """
float _Shapes3D_BoxFrame(float3 value, float3 halfSize, float thickness)
{
    float3 delta = abs(value) - abs(halfSize);
    float t = abs(thickness);
    float3 edgeDelta = abs(delta + t) - t;
    float3 d0 = float3(delta.x, edgeDelta.y, edgeDelta.z);
    float3 d1 = float3(edgeDelta.x, delta.y, edgeDelta.z);
    float3 d2 = float3(edgeDelta.x, edgeDelta.y, delta.z);
    float a = length(max(d0, 0.0)) + min(max(d0.x, max(d0.y, d0.z)), 0.0);
    float b = length(max(d1, 0.0)) + min(max(d1.x, max(d1.y, d1.z)), 0.0);
    float c = length(max(d2, 0.0)) + min(max(d2.x, max(d2.y, d2.z)), 0.0);
    return min(a, min(b, c));
}
"""),
        F("HexagonalPrism", ["float Shapes3D.HexagonalPrism(float3 value, float radius, float halfHeight)"], Docs.Function("Returns signed distance to a regular hexagonal prism aligned with the Y axis.", equivalent: "Exact 2D regular-hexagon distance extruded between the two Y caps.", warning: "radius is the center-to-corner circumradius in the XZ plane; halfHeight is center-to-cap distance. Dimensions are absolute values.", example: "float distance = Shapes3D.HexagonalPrism(position, 0.6, 0.8);"), """
float _Shapes3D_HexagonalPrism(float3 value, float radius, float halfHeight)
{
    float r = abs(radius);
    float2 section = abs(value.xz);
    float2 axis = float2(-0.866025403784, 0.5);
    section -= 2.0 * min(dot(axis, section), 0.0) * axis;
    section -= float2(clamp(section.x, -0.5 * r, 0.5 * r), 0.866025403784 * r);
    float radialDistance = length(section) * (section.y < 0.0 ? -1.0 : 1.0);
    float2 delta = float2(radialDistance, abs(value.y) - abs(halfHeight));
    return length(max(delta, 0.0)) + min(max(delta.x, delta.y), 0.0);
}
"""),
        F("TriangularPrism", ["float Shapes3D.TriangularPrism(float3 value, float radius, float halfHeight)"], Docs.Function("Returns signed distance to an equilateral triangular prism aligned with the Y axis.", equivalent: "Exact 2D triangle-edge distance extruded between the two Y caps.", warning: "radius is the equilateral triangle circumradius in the XZ plane; one vertex points along +Z. halfHeight is center-to-cap distance.", example: "float distance = Shapes3D.TriangularPrism(position, 0.6, 0.8);"), """
float _Shapes3D_TriangularPrism(float3 value, float radius, float halfHeight)
{
    float r = max(abs(radius), _Math_Epsilon);
    float2 a = float2(0.0, r);
    float2 b = float2(-0.866025403784 * r, -0.5 * r);
    float2 c = float2(0.866025403784 * r, -0.5 * r);
    float2 sectionPosition = value.xz;
    float2 ab = b - a;
    float2 bc = c - b;
    float2 ca = a - c;
    float2 ap = sectionPosition - a;
    float2 bp = sectionPosition - b;
    float2 cp = sectionPosition - c;
    float2 closestAB = ap - ab * saturate(dot(ap, ab) / max(dot(ab, ab), _Math_Epsilon * _Math_Epsilon));
    float2 closestBC = bp - bc * saturate(dot(bp, bc) / max(dot(bc, bc), _Math_Epsilon * _Math_Epsilon));
    float2 closestCA = cp - ca * saturate(dot(cp, ca) / max(dot(ca, ca), _Math_Epsilon * _Math_Epsilon));
    float radialDistance = sqrt(min(dot(closestAB, closestAB), min(dot(closestBC, closestBC), dot(closestCA, closestCA))));
    bool inside = ab.x * ap.y - ab.y * ap.x >= 0.0 && bc.x * bp.y - bc.y * bp.x >= 0.0 && ca.x * cp.y - ca.y * cp.x >= 0.0;
    radialDistance = inside ? -radialDistance : radialDistance;
    float2 delta = float2(radialDistance, abs(value.y) - abs(halfHeight));
    return length(max(delta, 0.0)) + min(max(delta.x, delta.y), 0.0);
}
""", "Math.Epsilon"),
        F("Octahedron", ["float Shapes3D.Octahedron(float3 value, float radius)"], Docs.Function("Returns exact signed distance to a regular octahedron centered at the origin.", equivalent: "Distance to the regular eight-face polyhedron with vertices on the coordinate axes.", warning: "radius is the origin-to-vertex distance. Dimensions use absolute values.", example: "float distance = Shapes3D.Octahedron(position, 0.8);"), """
float _Shapes3D_Octahedron(float3 value, float radius)
{
    float3 p = abs(value);
    float r = abs(radius);
    float m = p.x + p.y + p.z - r;
    float3 q;
    if(3.0 * p.x < m)
        q = p.xyz;
    else if(3.0 * p.y < m)
        q = p.yzx;
    else if(3.0 * p.z < m)
        q = p.zxy;
    else
        return m * 0.577350269189626;
    float k = clamp(0.5 * (q.z - q.y + r), 0.0, r);
    return length(float3(q.x, q.y - r + k, q.z - k));
}
"""),
        F("Pyramid", ["float Shapes3D.Pyramid(float3 value, float halfBaseSize, float height)"], Docs.Function("Returns signed distance to a square-based pyramid centered vertically about the origin.", equivalent: "Exact closest distance to the four triangular sides and square base, with a convex-inside sign test.", warning: "Base is at Y=-height/2 and apex at Y=+height/2; halfBaseSize is the half-width of the square base. Very small dimensions are clamped to Math.Epsilon. Exact distance costs more arithmetic than simpler bound estimators.", example: "float distance = Shapes3D.Pyramid(position, 0.6, 1.2);"), """
float _Shapes3D_PyramidTriangleDistanceSquared(float3 position, float3 a, float3 b, float3 c)
{
    float3 ab = b - a;
    float3 ac = c - a;
    float3 ap = position - a;
    float d1 = dot(ab, ap);
    float d2 = dot(ac, ap);
    if(d1 <= 0.0 && d2 <= 0.0) return dot(ap, ap);
    float3 bp = position - b;
    float d3 = dot(ab, bp);
    float d4 = dot(ac, bp);
    if(d3 >= 0.0 && d4 <= d3) return dot(bp, bp);
    float vc = d1 * d4 - d3 * d2;
    if(vc <= 0.0 && d1 >= 0.0 && d3 <= 0.0)
    {
        float fraction = d1 / (d1 - d3);
        float3 delta = ap - ab * fraction;
        return dot(delta, delta);
    }
    float3 cp = position - c;
    float d5 = dot(ab, cp);
    float d6 = dot(ac, cp);
    if(d6 >= 0.0 && d5 <= d6) return dot(cp, cp);
    float vb = d5 * d2 - d1 * d6;
    if(vb <= 0.0 && d2 >= 0.0 && d6 <= 0.0)
    {
        float fraction = d2 / (d2 - d6);
        float3 delta = ap - ac * fraction;
        return dot(delta, delta);
    }
    float va = d3 * d6 - d5 * d4;
    if(va <= 0.0 && d4 - d3 >= 0.0 && d5 - d6 >= 0.0)
    {
        float fraction = (d4 - d3) / ((d4 - d3) + (d5 - d6));
        float3 delta = bp - (c - b) * fraction;
        return dot(delta, delta);
    }
    float denominator = max(va + vb + vc, 1.0e-20);
    float v = vb / denominator;
    float w = vc / denominator;
    float3 delta = ap - ab * v - ac * w;
    return dot(delta, delta);
}

float _Shapes3D_Pyramid(float3 value, float halfBaseSize, float height)
{
    float b = max(abs(halfBaseSize), _Math_Epsilon);
    float h = max(abs(height), _Math_Epsilon);
    float halfHeight = h * 0.5;
    float3 apex = float3(0.0, halfHeight, 0.0);
    float3 a = float3(-b, -halfHeight, -b);
    float3 c = float3(b, -halfHeight, -b);
    float3 d = float3(b, -halfHeight, b);
    float3 e = float3(-b, -halfHeight, b);
    float closest = min(_Shapes3D_PyramidTriangleDistanceSquared(value, a, c, apex),
                    min(_Shapes3D_PyramidTriangleDistanceSquared(value, c, d, apex),
                    min(_Shapes3D_PyramidTriangleDistanceSquared(value, d, e, apex),
                        _Shapes3D_PyramidTriangleDistanceSquared(value, e, a, apex))));
    float3 baseDelta = value - float3(clamp(value.x, -b, b), -halfHeight, clamp(value.z, -b, b));
    closest = min(closest, dot(baseDelta, baseDelta));
    float allowableExtent = b * (halfHeight - value.y) / h;
    bool inside = value.y >= -halfHeight && value.y <= halfHeight && abs(value.x) <= allowableExtent && abs(value.z) <= allowableExtent;
    float signedDistance = sqrt(max(closest, 0.0));
    return inside ? -signedDistance : signedDistance;
}
""", "Math.Epsilon"),
        F("Segment", ["float Shapes3D.Segment(float3 value, float3 segmentStart, float3 segmentEnd)"], Docs.Function("Returns unsigned distance from a 3D position to the nearest point on a finite segment.", range: "0 or greater", equivalent: "Distance to a clamped projection onto the segment.", warning: "A zero-length segment behaves as a single point.", example: "float distance = Shapes3D.Segment(position, float3(0.0, -1.0, 0.0), float3(0.0, 1.0, 0.0));"), """
float _Shapes3D_Segment(float3 value, float3 segmentStart, float3 segmentEnd)
{
    float3 segmentVector = segmentEnd - segmentStart;
    float denominator = max(dot(segmentVector, segmentVector), _Math_Epsilon * _Math_Epsilon);
    float amount = saturate(dot(value - segmentStart, segmentVector) / denominator);
    return length(value - (segmentStart + segmentVector * amount));
}
""", "Math.Epsilon"),
        F("Capsule", ["float Shapes3D.Capsule(float3 value, float3 segmentStart, float3 segmentEnd, float radius)"], Docs.Function("Returns signed distance to a finite segment expanded by a spherical radius.", equivalent: "Shapes3D.Segment(value, segmentStart, segmentEnd) - abs(radius)", warning: "A zero-length segment becomes a sphere centered at segmentStart.", example: "float distance = Shapes3D.Capsule(position, float3(0.0, -0.5, 0.0), float3(0.0, 0.5, 0.0), 0.2);"), """
float _Shapes3D_Capsule(float3 value, float3 segmentStart, float3 segmentEnd, float radius)
{
    return _Shapes3D_Segment(value, segmentStart, segmentEnd) - abs(radius);
}
""", "Shapes3D.Segment"),
        F("Cylinder", ["float Shapes3D.Cylinder(float3 value, float radius, float halfHeight)"], Docs.Function("Returns signed distance to a finite cylinder centered on the Y axis with flat end caps.", equivalent: "Capped cylinder signed distance using radial and Y-axis extents.", warning: "halfHeight is center-to-cap distance; the cylinder runs along the Y axis.", example: "float distance = Shapes3D.Cylinder(position, 0.5, 1.0);"), """
float _Shapes3D_Cylinder(float3 value, float radius, float halfHeight)
{
    float2 delta = abs(float2(length(value.xz), value.y)) - float2(abs(radius), abs(halfHeight));
    return min(max(delta.x, delta.y), 0.0) + length(max(delta, 0.0));
}
"""),
        F("Torus", ["float Shapes3D.Torus(float3 value, float majorRadius, float minorRadius)"], Docs.Function("Returns signed distance to a torus centered at the origin with its ring in the XZ plane.", equivalent: "length(float2(length(value.xz) - abs(majorRadius), value.y)) - abs(minorRadius)", warning: "majorRadius measures center-to-tube-center; minorRadius measures tube thickness. Values should be nonnegative and majorRadius should normally exceed minorRadius.", example: "float distance = Shapes3D.Torus(position, 0.8, 0.2);"), """
float _Shapes3D_Torus(float3 value, float majorRadius, float minorRadius)
{
    float2 section = float2(length(value.xz) - abs(majorRadius), value.y);
    return length(section) - abs(minorRadius);
}
"""),
        F("Plane", ["float Shapes3D.Plane(float3 value, float3 normal, float offset)"], Docs.Function("Returns signed distance to a plane with the given outward normal and signed offset from the origin.", equivalent: "dot(value, normalize(normal)) - offset", warning: "normal is normalized internally; if it is nearly zero, the default normal is +Y.", example: "float floorDistance = Shapes3D.Plane(position, float3(0.0, 1.0, 0.0), 0.0);"), """
float _Shapes3D_Plane(float3 value, float3 normal, float offset)
{
    float magnitude = length(normal);
    float3 unitNormal = magnitude < _Math_Epsilon ? float3(0.0, 1.0, 0.0) : normal / magnitude;
    return dot(value, unitNormal) - offset;
}
""", "Math.Epsilon"),
        F("Union", ["float Shapes3D.Union(float a, float b)"], Docs.Function("Combines two signed-distance fields using their union.", equivalent: "min(a, b)", warning: "Both fields must use compatible distance units.", example: "float distance = Shapes3D.Union(sphereDistance, boxDistance);"), """
float _Shapes3D_Union(float a, float b)
{
    return min(a, b);
}
"""),
        F("Intersection", ["float Shapes3D.Intersection(float a, float b)"], Docs.Function("Keeps only the overlapping interior of two signed-distance fields.", equivalent: "max(a, b)", example: "float distance = Shapes3D.Intersection(sphereDistance, boxDistance);"), """
float _Shapes3D_Intersection(float a, float b)
{
    return max(a, b);
}
"""),
        F("Subtract", ["float Shapes3D.Subtract(float a, float b)"], Docs.Function("Subtracts field b from field a.", equivalent: "max(a, -b)", warning: "Argument order matters: the second field is removed from the first.", example: "float distance = Shapes3D.Subtract(body, hole);"), """
float _Shapes3D_Subtract(float a, float b)
{
    return max(a, -b);
}
"""),
        F("SmoothUnion", ["float Shapes3D.SmoothUnion(float a, float b, float smoothness)"], Docs.Function("Smoothly blends the union of two signed-distance fields.", equivalent: "Polynomial smooth minimum.", warning: "Smoothness is in distance units and is clamped to Math.Epsilon when near zero.", example: "float distance = Shapes3D.SmoothUnion(sphereDistance, boxDistance, 0.2);"), """
float _Shapes3D_SmoothUnion(float a, float b, float smoothness)
{
    float k = max(abs(smoothness), _Math_Epsilon);
    float h = saturate(0.5 + 0.5 * (b - a) / k);
    return lerp(b, a, h) - k * h * (1.0 - h);
}
""", "Math.Epsilon"),
        F("SmoothIntersection", ["float Shapes3D.SmoothIntersection(float a, float b, float smoothness)"], Docs.Function("Smoothly blends the intersection of two signed-distance fields.", equivalent: "Polynomial smooth maximum.", warning: "Smoothness is in distance units and is clamped to Math.Epsilon when near zero.", example: "float distance = Shapes3D.SmoothIntersection(sphereDistance, boxDistance, 0.2);"), """
float _Shapes3D_SmoothIntersection(float a, float b, float smoothness)
{
    float k = max(abs(smoothness), _Math_Epsilon);
    float h = saturate(0.5 - 0.5 * (b - a) / k);
    return lerp(b, a, h) + k * h * (1.0 - h);
}
""", "Math.Epsilon"),
        F("SmoothSubtract", ["float Shapes3D.SmoothSubtract(float a, float b, float smoothness)"], Docs.Function("Smoothly removes field b from field a.", equivalent: "Polynomial smooth maximum of a and -b.", warning: "Argument order matters: the second field is removed from the first.", example: "float distance = Shapes3D.SmoothSubtract(body, hole, 0.2);"), """
float _Shapes3D_SmoothSubtract(float a, float b, float smoothness)
{
    float k = max(abs(smoothness), _Math_Epsilon);
    float h = saturate(0.5 - 0.5 * (a + b) / k);
    return lerp(a, -b, h) + k * h * (1.0 - h);
}
""", "Math.Epsilon"),
        F("Round", ["float Shapes3D.Round(float distance, float radius)"], Docs.Function("Expands a signed-distance field outward by radius.", equivalent: "distance - abs(radius)", warning: "This changes the zero boundary rather than modifying the underlying primitive parameters.", example: "float rounded = Shapes3D.Round(boxDistance, 0.1);"), """
float _Shapes3D_Round(float distance, float radius)
{
    return distance - abs(radius);
}
"""),
        F("Onion", ["float Shapes3D.Onion(float distance, float thickness)"], Docs.Function("Converts a signed-distance field into a centered hollow shell.", equivalent: "abs(distance) - abs(thickness)", warning: "The shell extends by thickness on both sides of the source boundary.", example: "float shell = Shapes3D.Onion(sphereDistance, 0.05);"), """
float _Shapes3D_Onion(float distance, float thickness)
{
    return abs(distance) - abs(thickness);
}
""")
    });
    static HlsxStandardLibrarySymbol F(string name, IReadOnlyList<string> signatures, HlsxDocumentation documentation, string hlsl, params string[] dependencies) => new(Namespace, name, HlsxStandardLibrarySymbolKind.Function, signatures, documentation, hlsl, dependencies);
}
