using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;
using Hlsx.Language.StandardLibrary;
using Docs = Hlsx.Language.StandardLibrary.HlsxStandardLibraryDocumentation;

namespace Hlsx.Language.StandardLibrary.Raymarch3D;

public static class HlsxRaymarch3DLibrary
{
    const string Namespace = "Raymarch3D";

    public static IReadOnlyList<HlsxStandardLibrarySymbol> Symbols { get; } = HlsxCollectionSnapshot.Freeze(new HlsxStandardLibrarySymbol[]
    {
        Type("Raymarch3DTraceStatus", "enum Raymarch3DTraceStatus", Docs.Function("Termination reason for a distance-field ray traversal.", example: "if(hit.Status == Raymarch3DTraceStatus.StepLimit) { /* diagnostics */ }"), """
enum Raymarch3DTraceStatus
{
    Hit = 0,
    DistanceLimit = 1,
    StepLimit = 2,
    InvalidInput = 3,
    InvalidSample = 4
};
"""),
        Type("Raymarch3DSettings", "struct Raymarch3DSettings", Docs.Function("Numerical parameters for primary rays and shadow queries. Construct with Raymarch3D.DefaultSettings before customization.", example: "Raymarch3DSettings settings = Raymarch3D.DefaultSettings();"), """
struct Raymarch3DSettings
{
    int MaxSteps;
    float MaxDistance;
    float HitEpsilon;
    float StepScale;
    float MinStep;
};
"""),
        Type("Raymarch3DTraceResult", "struct Raymarch3DTraceResult", Docs.Function("Ray traversal result. Hit is the common success check; Status explains misses and numerical failures.", example: "if(hit.Hit) { float3 position = hit.Position; }"), """
struct Raymarch3DTraceResult
{
    bool Hit;
    float3 Position;
    float TravelDistance;
    float LastDistance;
    int Steps;
    Raymarch3DTraceStatus Status;
};
""", "Raymarch3D.Raymarch3DTraceStatus"),
        Function("DefaultSettings", ["Raymarch3DSettings Raymarch3D.DefaultSettings()"], Docs.Function("Returns conservative defaults for SDF raymarching and shadow traversal.", equivalent: "120 steps; 40 world units; 0.0015 hit tolerance; 0.7 step scaling; 0.00075 minimum step.", warning: "A step scale at or below one is not enough to guarantee convergence for arbitrarily inaccurate distance estimators.", example: "Raymarch3DSettings settings = Raymarch3D.DefaultSettings();"), """
Raymarch3DSettings _Raymarch3D_DefaultSettings()
{
    Raymarch3DSettings settings;
    settings.MaxSteps = 120;
    settings.MaxDistance = 40.0;
    settings.HitEpsilon = 0.0015;
    settings.StepScale = 0.7;
    settings.MinStep = 0.00075;
    return settings;
}
""", "Raymarch3D.Raymarch3DSettings"),
        Function("Trace", [
            "Raymarch3DTraceResult Raymarch3D.Trace(functype(float3) -> float scene, float3 origin, float3 direction)",
            "Raymarch3DTraceResult Raymarch3D.Trace(functype(float3) -> float scene, float3 origin, float3 direction, Raymarch3DSettings settings)",
            "Raymarch3DTraceResult Raymarch3D.Trace(IFunc<float, float3> scene, float3 origin, float3 direction)",
            "Raymarch3DTraceResult Raymarch3D.Trace(IFunc<float, float3> scene, float3 origin, float3 direction, Raymarch3DSettings settings)"
        ], Docs.Function("Sphere-traces a user-supplied signed-distance field along a normalized ray, with explicit hit and termination information.", equivalent: "Distance-guided marching with a conservative step factor and a termination budget.", warning: "Rays starting inside solids use absolute signed distance to seek the boundary; a nearly zero value counts as a surface hit. Incorrect or overestimating fields can still skip surfaces. Inputs and nonfinite samples are reported by Status. MinStep can skip exceptionally thin features.", example: "Raymarch3DTraceResult hit = Raymarch3D.Trace(SceneDistance, origin, direction);"), ExpandCallableOverloads("""
Raymarch3DTraceResult _Raymarch3D_Trace(EVALUATOR_TYPE scene, float3 origin, float3 direction, Raymarch3DSettings settings)
{
    Raymarch3DTraceResult result;
    result.Hit = false;
    result.Position = origin;
    result.TravelDistance = 0.0;
    result.LastDistance = 0.0;
    result.Steps = 0;
    result.Status = Raymarch3DTraceStatus.InvalidInput;
    if(!all(isfinite(origin)) || !all(isfinite(direction)) || !isfinite(settings.MaxDistance) || !isfinite(settings.HitEpsilon) || !isfinite(settings.StepScale) || !isfinite(settings.MinStep))
        return result;
    float directionLength = length(direction);
    if(directionLength <= 0.0 || !isfinite(directionLength) || settings.MaxSteps <= 0 || settings.MaxDistance <= 0.0 || settings.HitEpsilon <= 0.0 || settings.StepScale <= 0.0 || settings.StepScale > 1.0 || settings.MinStep <= 0.0)
        return result;
    float3 unitDirection = direction / directionLength;
    float travel = 0.0;
    for(int stepIndex = 0; stepIndex < settings.MaxSteps; stepIndex++)
    {
        float3 samplePosition = origin + unitDirection * travel;
        float sampleDistance = scene(samplePosition);
        result.Position = samplePosition;
        result.TravelDistance = travel;
        result.LastDistance = sampleDistance;
        result.Steps = stepIndex + 1;
        if(!isfinite(sampleDistance))
        {
            result.Status = Raymarch3DTraceStatus.InvalidSample;
            return result;
        }
        if(abs(sampleDistance) <= settings.HitEpsilon)
        {
            result.Hit = true;
            result.Status = Raymarch3DTraceStatus.Hit;
            return result;
        }
        travel += max(abs(sampleDistance) * settings.StepScale, settings.MinStep);
        if(!isfinite(travel))
        {
            result.Status = Raymarch3DTraceStatus.InvalidSample;
            return result;
        }
        if(travel > settings.MaxDistance)
        {
            result.TravelDistance = settings.MaxDistance;
            result.Position = origin + unitDirection * settings.MaxDistance;
            result.Status = Raymarch3DTraceStatus.DistanceLimit;
            return result;
        }
    }
    result.Status = Raymarch3DTraceStatus.StepLimit;
    return result;
}

Raymarch3DTraceResult _Raymarch3D_Trace(EVALUATOR_TYPE scene, float3 origin, float3 direction)
{
    return _Raymarch3D_Trace(scene, origin, direction, _Raymarch3D_DefaultSettings());
}
"""), "Raymarch3D.Raymarch3DTraceResult", "Raymarch3D.Raymarch3DSettings", "Raymarch3D.DefaultSettings"),
        Function("EstimateNormal", [
            "float3 Raymarch3D.EstimateNormal(functype(float3) -> float scene, float3 position)",
            "float3 Raymarch3D.EstimateNormal(functype(float3) -> float scene, float3 position, float epsilon)",
            "float3 Raymarch3D.EstimateNormal(IFunc<float, float3> scene, float3 position)",
            "float3 Raymarch3D.EstimateNormal(IFunc<float, float3> scene, float3 position, float epsilon)"
        ], Docs.Function("Estimates the gradient of a signed-distance field by symmetric finite differences.", equivalent: "Normalize the central-difference field gradient along three axes.", warning: "epsilon is treated as an absolute offset and clamped to at least 0.000001; invalid/nonfinite positions or epsilon and near-zero/invalid gradients fall back to +Y. Use a scene-space tolerance compatible with the tracing hit threshold.", example: "float3 normal = Raymarch3D.EstimateNormal(SceneDistance, hit.Position);"), ExpandCallableOverloads("""
float3 _Raymarch3D_EstimateNormal(EVALUATOR_TYPE scene, float3 position, float epsilon)
{
    if(!all(isfinite(position)) || !isfinite(epsilon))
        return float3(0.0, 1.0, 0.0);
    float offset = max(abs(epsilon), 0.000001);
    float3 dx = float3(offset, 0.0, 0.0);
    float3 dy = float3(0.0, offset, 0.0);
    float3 dz = float3(0.0, 0.0, offset);
    float3 gradient = float3(scene(position + dx) - scene(position - dx), scene(position + dy) - scene(position - dy), scene(position + dz) - scene(position - dz));
    float magnitude = length(gradient);
    return magnitude > 0.000001 && isfinite(magnitude) ? gradient / magnitude : float3(0.0, 1.0, 0.0);
}

float3 _Raymarch3D_EstimateNormal(EVALUATOR_TYPE scene, float3 position)
{
    return _Raymarch3D_EstimateNormal(scene, position, 0.002);
}
""")),
        Function("SoftShadow", [
            "float Raymarch3D.SoftShadow(functype(float3) -> float scene, float3 position, float3 normal, float3 lightDirection)",
            "float Raymarch3D.SoftShadow(functype(float3) -> float scene, float3 position, float3 normal, float3 lightDirection, float softness)",
            "float Raymarch3D.SoftShadow(functype(float3) -> float scene, float3 position, float3 normal, float3 lightDirection, float softness, Raymarch3DSettings settings)",
            "float Raymarch3D.SoftShadow(IFunc<float, float3> scene, float3 position, float3 normal, float3 lightDirection)",
            "float Raymarch3D.SoftShadow(IFunc<float, float3> scene, float3 position, float3 normal, float3 lightDirection, float softness)",
            "float Raymarch3D.SoftShadow(IFunc<float, float3> scene, float3 position, float3 normal, float3 lightDirection, float softness, Raymarch3DSettings settings)"
        ], Docs.Function("Estimates distance-field visibility toward a directional light using secondary marching.", equivalent: "Soft visibility from minimum distance-to-travel ratio along a secondary ray.", warning: "lightDirection points toward the light. A zero or negative softness produces hard shadows (one until blocked), not a fully dark surface. Invalid inputs or settings return unshadowed visibility one. Keep scene distances conservative for meaningful soft shadows.", example: "float shadow = Raymarch3D.SoftShadow(SceneDistance, hit.Position, normal, lightDirection);"), ExpandCallableOverloads("""
float _Raymarch3D_SoftShadow(EVALUATOR_TYPE scene, float3 position, float3 normal, float3 lightDirection, float softness, Raymarch3DSettings settings)
{
    if(!all(isfinite(position)) || !all(isfinite(normal)) || !all(isfinite(lightDirection)) || !isfinite(softness) || !isfinite(settings.MaxDistance) || !isfinite(settings.HitEpsilon) || !isfinite(settings.StepScale) || !isfinite(settings.MinStep))
        return 1.0;
    float normalLength = length(normal);
    float lightLength = length(lightDirection);
    if(normalLength <= 0.0 || lightLength <= 0.0 || !isfinite(normalLength) || !isfinite(lightLength) || settings.MaxDistance <= 0.0 || settings.MaxSteps <= 0 || settings.HitEpsilon <= 0.0 || settings.MinStep <= 0.0 || settings.StepScale <= 0.0 || settings.StepScale > 1.0)
        return 1.0;
    float3 unitNormal = normal / normalLength;
    float3 unitLight = lightDirection / lightLength;
    float bias = max(settings.HitEpsilon * 6.0, settings.MinStep * 3.0);
    float3 start = position + unitNormal * bias;
    float travel = max(bias * 2.0, settings.MinStep);
    float visibility = 1.0;
    for(int stepIndex = 0; stepIndex < settings.MaxSteps; stepIndex++)
    {
        if(travel >= settings.MaxDistance)
            break;
        float distanceValue = scene(start + unitLight * travel);
        if(!isfinite(distanceValue))
            return 1.0;
        if(distanceValue <= settings.HitEpsilon)
            return 0.0;
        if(softness > 0.0)
            visibility = min(visibility, softness * distanceValue / max(travel, settings.MinStep));
        travel += max(distanceValue * settings.StepScale, settings.MinStep);
    }
    return saturate(visibility);
}

float _Raymarch3D_SoftShadow(EVALUATOR_TYPE scene, float3 position, float3 normal, float3 lightDirection, float softness)
{
    return _Raymarch3D_SoftShadow(scene, position, normal, lightDirection, softness, _Raymarch3D_DefaultSettings());
}

float _Raymarch3D_SoftShadow(EVALUATOR_TYPE scene, float3 position, float3 normal, float3 lightDirection)
{
    return _Raymarch3D_SoftShadow(scene, position, normal, lightDirection, 12.0, _Raymarch3D_DefaultSettings());
}
"""), "Raymarch3D.Raymarch3DSettings", "Raymarch3D.DefaultSettings"),
        Function("AmbientOcclusion", [
            "float Raymarch3D.AmbientOcclusion(functype(float3) -> float scene, float3 position, float3 normal)",
            "float Raymarch3D.AmbientOcclusion(functype(float3) -> float scene, float3 position, float3 normal, float radius, int sampleCount)",
            "float Raymarch3D.AmbientOcclusion(IFunc<float, float3> scene, float3 position, float3 normal)",
            "float Raymarch3D.AmbientOcclusion(IFunc<float, float3> scene, float3 position, float3 normal, float radius, int sampleCount)"
        ], Docs.Function("Approximates signed-distance-field ambient occlusion with weighted samples along a surface normal.", equivalent: "Weighted positive difference between probe height and distance-field clearance.", warning: "Radius is measured in world units. sampleCount is limited to 1–16 to bound GPU work. Returns one for invalid normal or radius.", example: "float ao = Raymarch3D.AmbientOcclusion(SceneDistance, hit.Position, normal);"), ExpandCallableOverloads("""
float _Raymarch3D_AmbientOcclusion(EVALUATOR_TYPE scene, float3 position, float3 normal, float radius, int sampleCount)
{
    float normalLength = length(normal);
    if(!all(isfinite(position)) || !all(isfinite(normal)) || !isfinite(radius) || normalLength <= 0.0 || !isfinite(normalLength) || radius <= 0.0)
        return 1.0;
    const int maximumSamples = 16;
    int count = clamp(sampleCount, 1, maximumSamples);
    float3 unitNormal = normal / normalLength;
    float occlusion = 0.0;
    float weight = 1.0;
    for(int sampleIndex = 1; sampleIndex <= maximumSamples; sampleIndex++)
    {
        if(sampleIndex > count)
            break;
        float height = radius * float(sampleIndex) / float(count);
        float availableDistance = scene(position + unitNormal * height);
        if(!isfinite(availableDistance))
            return 1.0;
        occlusion += max(height - availableDistance, 0.0) * weight;
        weight *= 0.62;
    }
    return saturate(1.0 - occlusion * (1.6 / radius));
}

float _Raymarch3D_AmbientOcclusion(EVALUATOR_TYPE scene, float3 position, float3 normal)
{
    return _Raymarch3D_AmbientOcclusion(scene, position, normal, 0.65, 5);
}
"""))
    });

    static HlsxStandardLibrarySymbol Function(string name, IReadOnlyList<string> signatures, HlsxDocumentation documentation, string hlsl, params string[] dependencies) => new(Namespace, name, HlsxStandardLibrarySymbolKind.Function, signatures, documentation, hlsl, dependencies);

    static HlsxStandardLibrarySymbol Type(string name, string signature, HlsxDocumentation documentation, string hlsl, params string[] dependencies) => new(Namespace, name, HlsxStandardLibrarySymbolKind.Type, [signature], documentation, hlsl, dependencies);

    static string ExpandCallableOverloads(string source) => source.Replace("EVALUATOR_TYPE", "functype(float3) -> float", StringComparison.Ordinal) + "\n" + source.Replace("EVALUATOR_TYPE", "IFunc<float, float3>", StringComparison.Ordinal);
}
