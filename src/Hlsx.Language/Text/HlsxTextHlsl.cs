using C = Hlsx.Language.Text.HlsxTextAtlasLayout;

namespace Hlsx.Language.Text;

internal static class HlsxTextHlsl
{
    internal static string Inject(HlsxTextPlan plan, string source)
    {
        if(!plan.RequiresTexture)
            return source;
        // No sampler is necessary: explicit texel loads also work on ES 3.00
        // without allocating paired sampler bindings or depending on user state.
        return $$"""
Texture2D<float4> {{HlsxTextPlan.TextureName}} : register(t{{HlsxTextPlan.TextureSlot}});

uint HlsxTextWord(uint row, uint word)
{
    float2 encoded = {{HlsxTextPlan.TextureName}}.Load(int3(int(word), int(row), 0)).rg;
    uint2 bytes = (uint2)round(saturate(encoded) * 255.0);
    return bytes.x + bytes.y * 256u;
}

bool HlsxTextReady(uint row)
{
    // GLSL ES textureSize returns signed integers; keep the query signed.
    int w, h;
    {{HlsxTextPlan.TextureName}}.GetDimensions(w, h);
    return w >= {{C.MetadataWidth}} && row < uint(h) && HlsxTextWord(row, 0u) == {{C.ReadyMarker}}u;
}

struct HlsxTextRun
{
    int2 start;
    int2 extent;
    float2 origin;
    float2 measure;
};

HlsxTextRun HlsxTextRead(uint row, uint cell)
{
    uint word = {{C.HeaderWords}}u + cell * {{C.WordsPerCell}}u;
    HlsxTextRun run;
    run.start = int2(HlsxTextWord(row, word), HlsxTextWord(row, word + 1u));
    run.extent = int2(HlsxTextWord(row, word + 2u), HlsxTextWord(row, word + 3u));
    run.origin = float2(HlsxTextWord(row, word + 4u), HlsxTextWord(row, word + 5u)) - {{C.OriginBias}}.0;
    run.measure = float2(HlsxTextWord(row, word + 6u), HlsxTextWord(row, word + 7u));
    return run;
}

float HlsxTextSample(HlsxTextRun run, float2 position)
{
    float2 p = position - run.origin - 0.5;
    if(any(run.extent <= 0) || any(p < -1.0) || any(p >= float2(run.extent)))
        return {{C.Spread}}.0;
    int2 low = int2(floor(p));
    int2 high = low + 1;
    int2 limit = run.extent - 1;
    int2 a = clamp(low, int2(0, 0), limit);
    int2 b = clamp(high, int2(0, 0), limit);
    float2 f = frac(p);
    float s00 = {{HlsxTextPlan.TextureName}}.Load(int3(run.start + a, 0)).r;
    float s10 = {{HlsxTextPlan.TextureName}}.Load(int3(run.start + int2(b.x, a.y), 0)).r;
    float s01 = {{HlsxTextPlan.TextureName}}.Load(int3(run.start + int2(a.x, b.y), 0)).r;
    float s11 = {{HlsxTextPlan.TextureName}}.Load(int3(run.start + b, 0)).r;
    float sdf = lerp(lerp(s00, s10, f.x), lerp(s01, s11, f.x), f.y);
    return (0.5 - sdf) * {{C.Spread * 2}}.0;
}

float2 HlsxTextMeasure(uint row, float size)
{
    if(!(size > 0.0) || !HlsxTextReady(row))
        return float2(0.0, 0.0);
    return HlsxTextRead(row, 0u).measure * (size / {{C.RasterSize}}.0);
}

float HlsxTextDistance(uint row, float2 position, float size)
{
    if(!(size > 0.0) || !HlsxTextReady(row))
        return 1e6;
    return HlsxTextSample(HlsxTextRead(row, 0u), position * ({{C.RasterSize}}.0 / size)) * (size / {{C.RasterSize}}.0);
}

float HlsxTextMask(uint row, float2 position, float size)
{
    if(!(size > 0.0)) return 0.0;
    float edge = min(0.5, size * ({{C.Spread}}.0 / {{C.RasterSize}}.0));
    return 1.0 - smoothstep(-edge, edge, HlsxTextDistance(row, position, size));
}

void HlsxTextRunNumber(uint row, uint cell, float2 position, inout float advance, inout float distance)
{
    HlsxTextRun run = HlsxTextRead(row, cell);
    distance = min(distance, HlsxTextSample(run, position - float2(advance, 0.0)));
    advance += run.measure.x;
}

float HlsxTextNumberMask(uint row, float2 position, float value, float size)
{
    if(!(size > 0.0) || !HlsxTextReady(row))
        return 0.0;
    float2 p = position * ({{C.RasterSize}}.0 / size);
    float2 lower = float2(HlsxTextWord(row, {{C.NumberBoundsLeftWord}}u), HlsxTextWord(row, {{C.NumberBoundsTopWord}}u)) - {{C.OriginBias}}.0;
    float2 upper = float2(HlsxTextWord(row, {{C.NumberBoundsRightWord}}u), HlsxTextWord(row, {{C.NumberBoundsBottomWord}}u)) - {{C.OriginBias}}.0;
    if(all(upper > lower) && (any(p < lower) || any(p > upper)))
        return 0.0;

    uint minimum = HlsxTextWord(row, 1u);
    uint fraction = HlsxTextWord(row, 2u);
    uint scale = HlsxTextWord(row, 3u);
    if(minimum == 0u || minimum > {{HlsxTextNumberFormat.MaximumIntegerDigits}}u || fraction > {{HlsxTextNumberFormat.MaximumFractionDigits}}u || scale == 0u)
        return 0.0;
    float scaled = abs(value) * float(scale);
    float distance = {{C.Spread}}.0;
    float advance = 0.0;
    if(!(scaled <= {{HlsxTextNumberFormat.MaximumScaledMagnitude}}.0))
    {
        HlsxTextRunNumber(row, {{C.InvalidCell}}u, p, advance, distance);
    }
    else
    {
        uint magnitude = (uint)floor(scaled);
        if(scaled - float(magnitude) >= 0.5)
            magnitude++;
        uint integerPart = magnitude / scale;
        uint digits = 1u;
        uint divisor = 1u;
        [loop] for(uint count = 1u; count < {{HlsxTextNumberFormat.MaximumIntegerDigits}}u; count++)
        {
            if(integerPart / divisor < 10u && digits >= minimum)
                break;
            divisor *= 10u;
            digits++;
        }
        HlsxTextRunNumber(row, {{C.PrefixCell}}u, p, advance, distance);
        if(value < 0.0 && magnitude != 0u)
            HlsxTextRunNumber(row, {{C.MinusCell}}u, p, advance, distance);
        [loop] for(uint i = 0u; i < {{HlsxTextNumberFormat.MaximumIntegerDigits}}u; i++)
        {
            if(i >= digits) break;
            uint digit = (integerPart / divisor) % 10u;
            HlsxTextRunNumber(row, {{C.FirstDigitCell}}u + digit, p, advance, distance);
            divisor = max(1u, divisor / 10u);
        }
        if(fraction > 0u)
        {
            HlsxTextRunNumber(row, {{C.DotCell}}u, p, advance, distance);
            uint fractionPart = magnitude % scale;
            uint fractionDivisor = max(1u, scale / 10u);
            [loop] for(uint j = 0u; j < {{HlsxTextNumberFormat.MaximumFractionDigits}}u; j++)
            {
                if(j >= fraction) break;
                HlsxTextRunNumber(row, {{C.FirstDigitCell}}u + (fractionPart / fractionDivisor) % 10u, p, advance, distance);
                fractionDivisor = max(1u, fractionDivisor / 10u);
            }
        }
        HlsxTextRunNumber(row, {{C.SuffixCell}}u, p, advance, distance);
    }
    float edge = min(0.5, size * ({{C.Spread}}.0 / {{C.RasterSize}}.0));
    return 1.0 - smoothstep(-edge, edge, distance * (size / {{C.RasterSize}}.0));
}

""" + "\n" + source;
    }
}
