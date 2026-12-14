using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;
namespace Hlsx.Language.AutoParams;
public sealed class HlsxRuntimeAudioFunctionSpec
{
    public string Path { get; }
    public string Name { get; }
    public string Signature { get; }
    public string ReturnType { get; }
    public IReadOnlyList<string> Parameters { get; }
    public string HelperName { get; }
    public HlsxDocumentation Documentation { get; }
    public HlsxRuntimeAudioFunctionSpec(string path, string name, string signature, string returnType, IReadOnlyList<string> parameters, string helperName, HlsxDocumentation documentation)
    {
        Path = path ?? "";
        Name = name ?? "";
        Signature = signature ?? "";
        ReturnType = returnType ?? "";
        Parameters = HlsxCollectionSnapshot.Freeze(parameters);
        HelperName = helperName ?? "";
        Documentation = documentation ?? HlsxDocumentation.Empty;
    }
}
public static class HlsxRuntimeAudioFunctionRegistry
{
    public const int WaveformTextureSlot = 125;
    public const int SpectrumTextureSlot = 127;
    public const int SpectrumSamplerSlot = 15;
    public static HlsxRuntimeAudioFunctionSpec Sample { get; } = Define("Sample", new HlsxDocumentation("Samples the live spectrum at a normalized linear frequency position.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 to 1", example: "float amplitude = Audio.Sample(0.25);"), "float t");
    public static HlsxRuntimeAudioFunctionSpec SampleHz { get; } = Define("SampleHz", new HlsxDocumentation("Samples the live spectrum at a frequency in hertz.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 to 1", example: "float kick = Audio.SampleHz(60.0);"), "float hz");
    public static HlsxRuntimeAudioFunctionSpec SampleBand { get; } = Define("SampleBand", new HlsxDocumentation("Returns average live-spectrum energy across a logarithmically sampled frequency range.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 to 1", example: "float lowMids = Audio.SampleBand(200.0, 1200.0);"), "float hzMin", "float hzMax");
    public static HlsxRuntimeAudioFunctionSpec SampleBandCustom { get; } = Define("SampleBand", new HlsxDocumentation("Returns average live-spectrum energy across a frequency range using a requested tap count.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 to 1; sampleCount is clamped to 1 through 16", example: "float vocals = Audio.SampleBand(300.0, 3400.0, 12u);"), "float hzMin", "float hzMax", "uint sampleCount");
    public static HlsxRuntimeAudioFunctionSpec Bar { get; } = Define("Bar", new HlsxDocumentation("Returns one perceptually spaced linear spectrum bar from 20 Hz through the available high-frequency range.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 to 1; deterministic and non-adaptive; returns 0 for an invalid bar", example: "float amplitude = Audio.Bar(barIndex, barCount);"), "uint index", "uint count");
    public static HlsxRuntimeAudioFunctionSpec BarDb { get; } = Define("BarDb", new HlsxDocumentation("Maps Audio.Bar through a deterministic decibel display range.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 to 1; default range is -72 dB to -6 dB", facts: [new("Adaptive gain", "None", HlsxDocumentationTone.Info)], example: "float display = Audio.BarDb(barIndex, barCount);"), "uint index", "uint count");
    public static HlsxRuntimeAudioFunctionSpec BarDbCustom { get; } = Define("BarDb", new HlsxDocumentation("Maps Audio.Bar through a caller-selected decibel display range.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 to 1; reversed limits are ordered and equal limits use a safe minimum span", facts: [new("Adaptive gain", "None", HlsxDocumentationTone.Info)], example: "float display = Audio.BarDb(barIndex, barCount, -80.0, -3.0);"), "uint index", "uint count", "float floorDb", "float ceilingDb");
    public static HlsxRuntimeAudioFunctionSpec VisualBar { get; } = Define("VisualBar", new HlsxDocumentation("Returns an opinionated visualizer bar with decibel mapping, a fixed documented frequency tilt, shared slow adaptive gain, and soft limiting.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 to 1; presentation-oriented rather than analytical", facts: [new("Gain ownership", "One shared adaptive gain value per audio source", HlsxDocumentationTone.Info), new("Frequency tilt", "Fixed from 0.72x at 20 Hz to 1.55x at 20 kHz", HlsxDocumentationTone.Info)], example: "float height = Audio.VisualBar(barIndex, barCount);"), "uint index", "uint count");
    public static HlsxRuntimeAudioFunctionSpec Wave { get; } = Define("Wave", new HlsxDocumentation("Returns one signed sample from the current shared time-domain presentation window.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "-1 to 1; index 0 is oldest and index count-1 is newest; no smoothing, decibel mapping, or adaptive gain", facts: [new("Channel", "Mono mix", HlsxDocumentationTone.Info), new("Presentation", "Advances at render cadence behind a small capture-safety margin", HlsxDocumentationTone.Info), new("Silence", "Exactly 0", HlsxDocumentationTone.Info)], example: "float sample = Audio.Wave(sampleIndex, sampleCount);"), "uint index", "uint count");
    public static IReadOnlyList<HlsxRuntimeAudioFunctionSpec> All { get; } = HlsxCollectionSnapshot.Freeze(new[] { Sample, SampleHz, SampleBand, SampleBandCustom, Bar, BarDb, BarDbCustom, VisualBar, Wave });
    public static IReadOnlyList<GlobalParamId> RuntimeRequiredGlobalIds { get; } = HlsxCollectionSnapshot.Freeze(new[]
    {
        GlobalParamId.AudioAvailable,
        GlobalParamId.AudioMaxVolume,
        GlobalParamId.AudioMuted,
        GlobalParamId.AudioBinCount,
        GlobalParamId.AudioNyquist,
        GlobalParamId.AudioVisualGain
    });
    static HlsxRuntimeAudioFunctionSpec Define(string name, HlsxDocumentation documentation, params string[] parameters)
    {
        const string returnType = "float";
        string path = "Audio." + name;
        string signature = returnType + " " + path + "(" + string.Join(", ", parameters) + ")";
        return new HlsxRuntimeAudioFunctionSpec(path, name, signature, returnType, parameters, "Hlsx_Audio_" + name, documentation);
    }
    public static bool TryResolve(string qualifiedOrSimpleName, out HlsxRuntimeAudioFunctionSpec spec)
    {
        if(string.IsNullOrWhiteSpace(qualifiedOrSimpleName)) { spec = null!; return false; }
        HlsxRuntimeAudioFunctionSpec? match = null;
        for(int i = 0; i < All.Count; i++)
        {
            HlsxRuntimeAudioFunctionSpec candidate = All[i];
            if(!string.Equals(candidate.Path, qualifiedOrSimpleName, StringComparison.Ordinal) && !string.Equals(candidate.Name, qualifiedOrSimpleName, StringComparison.Ordinal))
                continue;
            if(match != null && !string.Equals(match.Path, candidate.Path, StringComparison.Ordinal)) { spec = null!; return false; }
            match ??= candidate;
        }
        if(match != null) { spec = match; return true; }
        spec = null!;
        return false;
    }
    internal static bool UsesWaveform(HashSet<string> usedPaths) => usedPaths.Contains(Wave.Path);
    internal static bool UsesSpectrum(HashSet<string> usedPaths)
    {
        foreach(string path in usedPaths)
            if(!string.Equals(path, Wave.Path, StringComparison.Ordinal))
                return true;
        return false;
    }
    internal static string BuildRuntimeHlsl(HashSet<string> usedPaths)
    {
        bool usesSpectrum = UsesSpectrum(usedPaths);
        bool usesWaveform = UsesWaveform(usedPaths);
        if(!usesSpectrum && !usesWaveform)
            return "";
        string result = SamplerHlsl;
        if(usesSpectrum)
            result += Environment.NewLine + SpectrumRuntimeHlsl;
        if(usesWaveform)
            result += Environment.NewLine + WaveformRuntimeHlsl;
        return result;
    }
    public static string RuntimeHlsl => SamplerHlsl + Environment.NewLine + SpectrumRuntimeHlsl + Environment.NewLine + WaveformRuntimeHlsl;
    static string SamplerHlsl => $$"""
SamplerState Hlsx_AudioSpectrumSampler : register(s{{SpectrumSamplerSlot}});
""";
    static string SpectrumRuntimeHlsl => $$"""
Texture2D<float> Hlsx_AudioSpectrumTexture : register(t{{SpectrumTextureSlot}});
float Hlsx_Audio_Sample(float t)
{
    if(_audioAvailable == 0u || _audioBinCount == 0u)
        return 0.0;
    float maximumT = (float(_audioBinCount) - 0.5) / max(1.0, float(_audioBinCount));
    float sampleT = clamp(t, 0.5 / max(1.0, float(_audioBinCount)), maximumT);
    float endpointScale = _audioMuted != 0u ? 0.0 : saturate(_audioMaxVolume);
    return saturate(Hlsx_AudioSpectrumTexture.SampleLevel(Hlsx_AudioSpectrumSampler, float2(sampleT, 0.5), 0.0).r * endpointScale);
}
float Hlsx_Audio_SampleHz(float hz)
{
    if(_audioNyquist <= 0.0)
        return 0.0;
    return Hlsx_Audio_Sample(saturate(hz / _audioNyquist));
}
float Hlsx_Audio_SampleBand(float hzMin, float hzMax, uint sampleCount)
{
    if(_audioAvailable == 0u || _audioNyquist <= 0.0)
        return 0.0;
    float minimumHz = clamp(min(hzMin, hzMax), 1.0, _audioNyquist);
    float maximumHz = clamp(max(hzMin, hzMax), minimumHz, _audioNyquist);
    uint taps = clamp(sampleCount, 1u, 16u);
    float ratio = maximumHz / max(1.0, minimumHz);
    float total = 0.0;
    [loop]
    for(uint tapIndex = 0u; tapIndex < taps; tapIndex++)
    {
        float tapT = (float(tapIndex) + 0.5) / float(taps);
        float frequencyHz = minimumHz * pow(ratio, tapT);
        total += Hlsx_Audio_SampleHz(frequencyHz);
    }
    return saturate(total / float(taps));
}
float Hlsx_Audio_SampleBand(float hzMin, float hzMax)
{
    return Hlsx_Audio_SampleBand(hzMin, hzMax, 8u);
}
float Hlsx_Audio_Bar(uint index, uint count)
{
    if(count == 0u || index >= count || _audioNyquist <= 20.0)
        return 0.0;
    float highHz = min(20000.0, _audioNyquist);
    float lowT = float(index) / float(count);
    float highT = float(index + 1u) / float(count);
    float frequencyRatio = highHz / 20.0;
    float lowHz = 20.0 * pow(frequencyRatio, lowT);
    float upperHz = 20.0 * pow(frequencyRatio, highT);
    return Hlsx_Audio_SampleBand(lowHz, upperHz, 4u);
}
float Hlsx_Audio_AmplitudeToDbNormalized(float amplitude, float floorDb, float ceilingDb)
{
    float minimumDb = min(floorDb, ceilingDb);
    float maximumDb = max(floorDb, ceilingDb);
    float safeAmplitude = max(amplitude, 0.0000001);
    float valueDb = 20.0 * log10(safeAmplitude);
    return max(0.0, (valueDb - minimumDb) / max(0.001, maximumDb - minimumDb));
}
float Hlsx_Audio_AmplitudeToDb01(float amplitude, float floorDb, float ceilingDb)
{
    return saturate(Hlsx_Audio_AmplitudeToDbNormalized(amplitude, floorDb, ceilingDb));
}
float Hlsx_Audio_BarDb(uint index, uint count, float floorDb, float ceilingDb)
{
    return Hlsx_Audio_AmplitudeToDb01(Hlsx_Audio_Bar(index, count), floorDb, ceilingDb);
}
float Hlsx_Audio_BarDb(uint index, uint count)
{
    return Hlsx_Audio_BarDb(index, count, -72.0, -6.0);
}
float Hlsx_Audio_BarCenterHz(uint index, uint count)
{
    float safeCount = max(1.0, float(count));
    float safeIndex = min(float(index) + 0.5, safeCount - 0.5);
    float highHz = max(20.0, min(20000.0, _audioNyquist));
    return 20.0 * pow(highHz / 20.0, safeIndex / safeCount);
}
float Hlsx_Audio_FrequencyCompensation(float centerHz)
{
    float normalized = saturate(log2(max(centerHz, 20.0) / 20.0) / log2(1000.0));
    return lerp(0.72, 1.55, normalized);
}
float Hlsx_Audio_SoftLimit01(float value)
{
    float nonNegative = max(value, 0.0);
    float knee = 0.90;
    float excess = max(nonNegative - knee, 0.0);
    float compressed = knee + (1.0 - knee) * excess / max(0.000001, excess + (1.0 - knee));
    return lerp(nonNegative, compressed, step(knee, nonNegative));
}
float Hlsx_Audio_VisualBar(uint index, uint count)
{
    float raw = Hlsx_Audio_Bar(index, count);
    float compensation = Hlsx_Audio_FrequencyCompensation(Hlsx_Audio_BarCenterHz(index, count));
    float visualGain = lerp(1.0, max(_audioVisualGain, 0.0), step(0.000001, _audioVisualGain));
    float mapped = Hlsx_Audio_AmplitudeToDbNormalized(raw * compensation * visualGain, -72.0, -6.0);
    return Hlsx_Audio_SoftLimit01(mapped);
}
""";
    static string WaveformRuntimeHlsl => $$"""
Texture2D<float> Hlsx_AudioWaveformTexture : register(t{{WaveformTextureSlot}});
float Hlsx_Audio_Wave(uint index, uint count)
{
    if(_audioAvailable == 0u || count == 0u || index >= count)
        return 0.0;
    uint waveformWidth;
    uint waveformHeight;
    Hlsx_AudioWaveformTexture.GetDimensions(waveformWidth, waveformHeight);
    if(waveformWidth == 0u)
        return 0.0;
    float position = count <= 1u ? 1.0 : float(index) / float(count - 1u);
    float firstT = 0.5 / float(waveformWidth);
    float lastT = (float(waveformWidth) - 0.5) / float(waveformWidth);
    float sampleT = lerp(firstT, lastT, saturate(position));
    float endpointScale = _audioMuted != 0u ? 0.0 : saturate(_audioMaxVolume);
    float sample = Hlsx_AudioWaveformTexture.SampleLevel(Hlsx_AudioSpectrumSampler, float2(sampleT, 0.5), 0.0).r;
    return clamp(sample * endpointScale, -1.0, 1.0);
}
""";
}
