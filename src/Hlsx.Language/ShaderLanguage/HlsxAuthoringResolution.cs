using System.Globalization;
using Hlsx.Language.Materials;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;

namespace Hlsx.Language.ShaderLanguage;

public readonly record struct HlsxAuthoringResolution(float Width, float Height)
{
    public static HlsxAuthoringResolution Default { get; } = new(1920f, 1080f);
    public bool IsValid => float.IsFinite(Width) && Width > 0f && float.IsFinite(Height) && Height > 0f;
    public float Uniform => MathF.Min(Width, Height);
}

public readonly record struct HlsxAuthoringResolutionInfo(HlsxAuthoringResolution Resolution, bool IsExplicit)
{
    public static HlsxAuthoringResolutionInfo ImplicitDefault { get; } = new(HlsxAuthoringResolution.Default, false);
}

public static class HlsxAuthoringResolutionParser
{
    public static HlsxAuthoringResolutionInfo Parse(string? source)
    {
        if(TryParseExplicit(source, out HlsxAuthoringResolution resolution))
            return new HlsxAuthoringResolutionInfo(resolution, true);

        return HlsxAuthoringResolutionInfo.ImplicitDefault;
    }

    public static bool TryParseExplicit(string? source, out HlsxAuthoringResolution resolution)
    {
        resolution = HlsxAuthoringResolution.Default;

        if(string.IsNullOrWhiteSpace(source) || !HlsxAnnotationReader.TryGetFirstTwoArgs(source, C.Annotation.AuthoringResolution, out string widthRaw, out string heightRaw))
            return false;

        if(!TryParseDimension(widthRaw, out float width) || !TryParseDimension(heightRaw, out float height))
            return false;

        resolution = new HlsxAuthoringResolution(width, height);
        return resolution.IsValid;
    }

    public static bool TryResolveForCanonicalization(string? source, out HlsxAuthoringResolution resolution)
    {
        if(TryParseExplicit(source, out resolution))
            return true;

        resolution = HlsxAuthoringResolution.Default;
        return true;
    }

    public static string EnsureExplicitDefaultHeader(string? source)
    {
        string text = source ?? "";
        if(TryParseExplicit(text, out _))
            return text;

        string newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        return FormatHeader(HlsxAuthoringResolution.Default) + newline + text;
    }

    public static string FormatHeader(HlsxAuthoringResolution resolution)
    {
        HlsxAuthoringResolution safe = resolution.IsValid ? resolution : HlsxAuthoringResolution.Default;
        return $"// [{C.Annotation.AuthoringResolution}({FormatDimension(safe.Width)}, {FormatDimension(safe.Height)})]";
    }

    static bool TryParseDimension(string raw, out float value)
    {
        string normalized = HlsxAnnotationReader.TrimOptionalQuotes(raw).Trim();
        return float.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && float.IsFinite(value) && value > 0f;
    }

    static string FormatDimension(float value)
    {
        float rounded = MathF.Round(value);
        return MathF.Abs(value - rounded) < 0.0001f ? ((int)rounded).ToString(CultureInfo.InvariantCulture) : value.ToString("0.####", CultureInfo.InvariantCulture);
    }
}

public static class HlsxAuthoringParameterConverter
{
    public static void ToCanonical(ShaderParameter parameter, HlsxAuthoringResolution resolution)
    {
        if(parameter == null)
            throw new ArgumentNullException();

        if(parameter.Unit == ShaderParameterUnit.None || !resolution.IsValid)
            return;

        parameter.Value = ShaderParameterUnitConverter.ToCanonical(parameter.Value, parameter.Unit, resolution.Width, resolution.Height);

        if(parameter.HasExplicitRangeHint)
        {
            parameter.MinValue = ShaderParameterUnitConverter.ToCanonical(parameter.MinValue, parameter.Unit, resolution.Width, resolution.Height);
            parameter.MaxValue = ShaderParameterUnitConverter.ToCanonical(parameter.MaxValue, parameter.Unit, resolution.Width, resolution.Height);
        }

        if(parameter.Step != 0f)
            parameter.Step = ShaderParameterUnitConverter.ToCanonical(parameter.Step, parameter.Unit, resolution.Width, resolution.Height);
    }

    public static float ToAuthored(float canonicalValue, ShaderParameterUnit unit, HlsxAuthoringResolution resolution) => ShaderParameterUnitConverter.ToAuthored(canonicalValue, unit, resolution.Width, resolution.Height);
}
