using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;
using Docs = Hlsx.Language.StandardLibrary.HlsxStandardLibraryDocumentation;
namespace Hlsx.Language.StandardLibrary.Ease;
public static class HlsxEaseLibrary
{
    const string Namespace = "Ease";
    public static IReadOnlyList<HlsxStandardLibrarySymbol> Symbols { get; } = HlsxCollectionSnapshot.Freeze(new HlsxStandardLibrarySymbol[]
    {
        F("SmootherStep", "float Ease.SmootherStep(float t)", Docs.Function("Quintic interpolation with smooth first and second derivatives.", range: "0 to 1 when t is 0 to 1", equivalent: "t³ * (t * (t * 6 - 15) + 10)", warning: "t is not clamped; use saturate(t) when overshoot is unwanted.", example: "float eased = Ease.SmootherStep(saturate(progress));"), """
float _Ease_SmootherStep(float t)
{
    return t * t * t * (t * (t * 6.0 - 15.0) + 10.0);
}
"""),
        F("InQuad", "float Ease.InQuad(float t)", D("Accelerates from rest with a quadratic curve.", "t * t"), """
float _Ease_InQuad(float t)
{
    return t * t;
}
"""),
        F("OutQuad", "float Ease.OutQuad(float t)", D("Decelerates to rest with a quadratic curve.", "1 - (1 - t)²"), """
float _Ease_OutQuad(float t)
{
    float u = 1.0 - t;
    return 1.0 - u * u;
}
"""),
        F("InOutQuad", "float Ease.InOutQuad(float t)", D("Quadratic acceleration followed by deceleration.", "Piecewise quadratic"), """
float _Ease_InOutQuad(float t)
{
    float left = 2.0 * t * t;
    float u = -2.0 * t + 2.0;
    float right = 1.0 - 0.5 * u * u;
    return lerp(left, right, step(0.5, t));
}
"""),
        F("InCubic", "float Ease.InCubic(float t)", D("Accelerates from rest with a cubic curve.", "t * t * t"), """
float _Ease_InCubic(float t)
{
    return t * t * t;
}
"""),
        F("OutCubic", "float Ease.OutCubic(float t)", D("Decelerates to rest with a cubic curve.", "1 - (1 - t)³"), """
float _Ease_OutCubic(float t)
{
    float u = 1.0 - t;
    return 1.0 - u * u * u;
}
"""),
        F("InOutCubic", "float Ease.InOutCubic(float t)", D("Cubic acceleration followed by deceleration.", "Piecewise cubic"), """
float _Ease_InOutCubic(float t)
{
    float left = 4.0 * t * t * t;
    float u = -2.0 * t + 2.0;
    float right = 1.0 - 0.5 * u * u * u;
    return lerp(left, right, step(0.5, t));
}
"""),
        F("InSine", "float Ease.InSine(float t)", D("Smooth sine-based acceleration from rest.", "1 - cos(t * Math.HalfPi)"), """
float _Ease_InSine(float t)
{
    return 1.0 - cos(t * _Math_HalfPi);
}
""", "Math.HalfPi"),
        F("OutSine", "float Ease.OutSine(float t)", D("Smooth sine-based deceleration to rest.", "sin(t * Math.HalfPi)"), """
float _Ease_OutSine(float t)
{
    return sin(t * _Math_HalfPi);
}
""", "Math.HalfPi"),
        F("InOutSine", "float Ease.InOutSine(float t)", D("Smooth sine acceleration and deceleration.", "(1 - cos(Math.Pi * t)) * 0.5"), """
float _Ease_InOutSine(float t)
{
    return (1.0 - cos(_Math_Pi * t)) * 0.5;
}
""", "Math.Pi"),
        F("InBack", "float Ease.InBack(float t)", BackDocs("Pulls backward before accelerating forward."), """
float _Ease_InBack(float t)
{
    const float c1 = 1.70158;
    const float c3 = 2.70158;
    return c3 * t * t * t - c1 * t * t;
}
"""),
        F("OutBack", "float Ease.OutBack(float t)", BackDocs("Overshoots the target before settling."), """
float _Ease_OutBack(float t)
{
    const float c1 = 1.70158;
    const float c3 = 2.70158;
    float u = t - 1.0;
    return 1.0 + c3 * u * u * u + c1 * u * u;
}
"""),
        F("InOutBack", "float Ease.InOutBack(float t)", BackDocs("Pulls back, accelerates, overshoots, then settles."), """
float _Ease_InOutBack(float t)
{
    const float c1 = 1.70158;
    const float c2 = 2.5949095;
    float leftT = 2.0 * t;
    float left = 0.5 * (leftT * leftT * ((c2 + 1.0) * leftT - c2));
    float rightT = 2.0 * t - 2.0;
    float right = 0.5 * (rightT * rightT * ((c2 + 1.0) * rightT + c2) + 2.0);
    return lerp(left, right, step(0.5, t));
}
"""),
        F("InQuart", "float Ease.InQuart(float t)", D("Accelerates from rest with a quartic curve.", "t⁴"), """
float _Ease_InQuart(float t)
{
    float squared = t * t;
    return squared * squared;
}
"""),
        F("OutQuart", "float Ease.OutQuart(float t)", D("Decelerates to rest with a quartic curve.", "1 - (1 - t)⁴"), """
float _Ease_OutQuart(float t)
{
    float u = 1.0 - t;
    float squared = u * u;
    return 1.0 - squared * squared;
}
"""),
        F("InOutQuart", "float Ease.InOutQuart(float t)", D("Quartic acceleration followed by deceleration.", "8t⁴ for the first half; mirrored for the second"), """
float _Ease_InOutQuart(float t)
{
    float distanceToEnd = min(t, 1.0 - t);
    float squared = distanceToEnd * distanceToEnd;
    float halfCurve = 8.0 * squared * squared;
    return lerp(halfCurve, 1.0 - halfCurve, step(0.5, t));
}
"""),
        F("InQuint", "float Ease.InQuint(float t)", D("Accelerates from rest with a quintic curve.", "t⁵"), """
float _Ease_InQuint(float t)
{
    float squared = t * t;
    return squared * squared * t;
}
"""),
        F("OutQuint", "float Ease.OutQuint(float t)", D("Decelerates to rest with a quintic curve.", "1 - (1 - t)⁵"), """
float _Ease_OutQuint(float t)
{
    float u = 1.0 - t;
    float squared = u * u;
    return 1.0 - squared * squared * u;
}
"""),
        F("InOutQuint", "float Ease.InOutQuint(float t)", D("Quintic acceleration followed by deceleration.", "16t⁵ for the first half; mirrored for the second"), """
float _Ease_InOutQuint(float t)
{
    float distanceToEnd = min(t, 1.0 - t);
    float squared = distanceToEnd * distanceToEnd;
    float halfCurve = 16.0 * squared * squared * distanceToEnd;
    return lerp(halfCurve, 1.0 - halfCurve, step(0.5, t));
}
"""),
        F("InExpo", "float Ease.InExpo(float t)", D("Accelerates exponentially from rest.", "2^(10t - 10), with an exact zero endpoint"), """
float _Ease_InExpo(float t)
{
    float active = 1.0 - step(t, 0.0);
    return exp2(10.0 * t - 10.0) * active;
}
"""),
        F("OutExpo", "float Ease.OutExpo(float t)", D("Decelerates exponentially to rest.", "1 - 2^(-10t), with an exact one endpoint"), """
float _Ease_OutExpo(float t)
{
    float eased = 1.0 - exp2(-10.0 * t);
    return lerp(eased, 1.0, step(1.0, t));
}
"""),
        F("InOutExpo", "float Ease.InOutExpo(float t)", D("Exponential acceleration followed by deceleration.", "Piecewise exponential easing with exact endpoints"), """
float _Ease_InOutExpo(float t)
{
    float tail = 0.5 * exp2(-10.0 * abs(2.0 * t - 1.0));
    float eased = lerp(tail, 1.0 - tail, step(0.5, t));
    eased = lerp(eased, 0.0, step(t, 0.0));
    return lerp(eased, 1.0, step(1.0, t));
}
"""),
        F("InCirc", "float Ease.InCirc(float t)", D("Accelerates along a circular arc.", "1 - sqrt(1 - t²)"), """
float _Ease_InCirc(float t)
{
    return 1.0 - sqrt(max(1.0 - t * t, 0.0));
}
"""),
        F("OutCirc", "float Ease.OutCirc(float t)", D("Decelerates along a circular arc.", "sqrt(1 - (t - 1)²)"), """
float _Ease_OutCirc(float t)
{
    float u = t - 1.0;
    return sqrt(max(1.0 - u * u, 0.0));
}
"""),
        F("InOutCirc", "float Ease.InOutCirc(float t)", D("Circular acceleration followed by deceleration.", "Piecewise circular easing"), """
float _Ease_InOutCirc(float t)
{
    float halfInput = 1.0 - abs(2.0 * t - 1.0);
    float arc = 0.5 * sqrt(max(1.0 - halfInput * halfInput, 0.0));
    return lerp(0.5 - arc, 0.5 + arc, step(0.5, t));
}
"""),
        F("InElastic", "float Ease.InElastic(float t)", ElasticDocs("Oscillates before accelerating forward."), """
float _Ease_InElastic(float t)
{
    const float period = _Math_Tau / 3.0;
    float eased = -exp2(10.0 * t - 10.0) * sin((10.0 * t - 10.75) * period);
    eased = lerp(eased, 0.0, step(t, 0.0));
    return lerp(eased, 1.0, step(1.0, t));
}
""", "Math.Tau"),
        F("OutElastic", "float Ease.OutElastic(float t)", ElasticDocs("Overshoots and oscillates while settling."), """
float _Ease_OutElastic(float t)
{
    const float period = _Math_Tau / 3.0;
    float eased = exp2(-10.0 * t) * sin((10.0 * t - 0.75) * period) + 1.0;
    eased = lerp(eased, 0.0, step(t, 0.0));
    return lerp(eased, 1.0, step(1.0, t));
}
""", "Math.Tau"),
        F("InOutElastic", "float Ease.InOutElastic(float t)", ElasticDocs("Oscillates around both ends with an elastic transition."), """
float _Ease_InOutElastic(float t)
{
    const float period = _Math_Tau / 4.5;
    float centered = 2.0 * t - 1.0;
    float wave = 0.5 * exp2(-10.0 * abs(centered)) * sin((10.0 * centered - 1.125) * period);
    float eased = lerp(-wave, 1.0 + wave, step(0.0, centered));
    eased = lerp(eased, 0.0, step(t, 0.0));
    return lerp(eased, 1.0, step(1.0, t));
}
""", "Math.Tau"),
        F("OutBounce", "float Ease.OutBounce(float t)", BounceDocs("Falls through a sequence of diminishing bounces."), """
float _Ease_OutBounce(float t)
{
    const float n1 = 7.5625;
    const float d1 = 2.75;
    float secondSegment = step(1.0 / d1, t);
    float thirdSegment = step(2.0 / d1, t);
    float fourthSegment = step(2.5 / d1, t);
    float offset = (1.5 * secondSegment + 0.75 * thirdSegment + 0.375 * fourthSegment) / d1;
    float base = 0.75 * secondSegment + 0.1875 * thirdSegment + 0.046875 * fourthSegment;
    float shifted = t - offset;
    return n1 * shifted * shifted + base;
}
"""),
        F("InBounce", "float Ease.InBounce(float t)", BounceDocs("Reverses a bounce before accelerating forward."), """
float _Ease_InBounce(float t)
{
    return 1.0 - _Ease_OutBounce(1.0 - t);
}
""", "Ease.OutBounce"),
        F("InOutBounce", "float Ease.InOutBounce(float t)", BounceDocs("Combines inward and outward bounce motion."), """
float _Ease_InOutBounce(float t)
{
    float bounce = _Ease_OutBounce(abs(2.0 * t - 1.0));
    return lerp(0.5 - 0.5 * bounce, 0.5 + 0.5 * bounce, step(0.5, t));
}
""", "Ease.OutBounce")

    });
    static HlsxDocumentation D(string summary, string equivalent) => Docs.Function(summary, range: "0 to 1 when t is 0 to 1", equivalent: equivalent, warning: "t is not clamped; use saturate(t) when overshoot is unwanted.", example: "float eased = Ease.InOutCubic(saturate(progress));");
    static HlsxDocumentation BackDocs(string summary) => Docs.Function(summary, equivalent: "Robert Penner back easing", warning: "Back easing intentionally leaves the 0..1 range.", example: "float eased = Ease.OutBack(saturate(progress));", facts: [Docs.Info("Overshoot", "Intentional")]);
    static HlsxDocumentation ElasticDocs(string summary) => Docs.Function(summary, equivalent: "Robert Penner elastic easing", warning: "Elastic easing intentionally leaves the 0..1 range between its exact endpoints.", example: "float eased = Ease.OutElastic(saturate(progress));", facts: [Docs.Info("Oscillation", "Intentional")]);
    static HlsxDocumentation BounceDocs(string summary) => Docs.Function(summary, range: "0 to 1 when t is 0 to 1", equivalent: "Robert Penner bounce easing", warning: "t is not clamped; use saturate(t) when extrapolation is unwanted.", example: "float eased = Ease.OutBounce(saturate(progress));");
    static HlsxStandardLibrarySymbol F(string name, string signature, HlsxDocumentation documentation, string hlsl, params string[] dependencies) => new(Namespace, name, HlsxStandardLibrarySymbolKind.Function, [signature], documentation, hlsl, dependencies);
}
