using System.Numerics;
namespace Hlsx.Language.AutoParams;
public static class ShaderPreviewParamValueProvider
{
    public static bool TryGetEditorPreviewValue(string name, float time, uint frame, Vector2 size, Vector2 mousePosition, out object? value)
    {
        value = null;
        if(string.IsNullOrWhiteSpace(name))
            return false;
        if(TryResolveGlobal(name, out GlobalParamSpec globalSpec))
        {
            value = GetGlobalPreviewValue(globalSpec.Id, time, frame, size, mousePosition);
            return value != null;
        }
        if(TryResolveDraw(name, out DrawParamSpec drawSpec))
        {
            value = GetDrawPreviewValue(drawSpec.Id, size, mousePosition);
            return value != null;
        }
        return false;
    }
    static object? GetGlobalPreviewValue(GlobalParamId id, float time, uint frame, Vector2 size, Vector2 mousePosition)
    {
        if(HlsxDateSnapshot.IsDateParam(id))
            return HlsxDateSnapshot.Now().GetValue(id);
        return id switch
        {
        GlobalParamId.Time => time,
        GlobalParamId.Dt => 1f / 60f,
        GlobalParamId.Frame => frame,
        GlobalParamId.Fps => 60f,
        GlobalParamId.HostPosition => Vector2.Zero,
        GlobalParamId.HostSize => size,
        GlobalParamId.HostAspect => HlsxScreenSpaceMath.SafeAspect(size),
        GlobalParamId.HostPixelSize => HlsxScreenSpaceMath.SafeInverse(size),
        GlobalParamId.MonitorPosition => Vector2.Zero,
        GlobalParamId.MonitorSize => size,
        GlobalParamId.MonitorAspect => HlsxScreenSpaceMath.SafeAspect(size),
        GlobalParamId.MonitorPixelSize => HlsxScreenSpaceMath.SafeInverse(size),
        GlobalParamId.MouseHostPosition => mousePosition,
        GlobalParamId.MouseHostUV => HlsxScreenSpaceMath.SafeDivide(mousePosition, size),
        GlobalParamId.MouseMonitorPosition => mousePosition,
        GlobalParamId.MouseMonitorUV => HlsxScreenSpaceMath.SafeDivide(mousePosition, size),
        GlobalParamId.RandomG => 0f,
        GlobalParamId.AudioAvailable => 0u,
        GlobalParamId.AudioVolume => 0f,
        GlobalParamId.AudioMaxVolume => 0f,
        GlobalParamId.AudioMuted => 0u,
        GlobalParamId.AudioRms => 0f,
        GlobalParamId.AudioPeak => 0f,
        GlobalParamId.AudioBass => 0f,
        GlobalParamId.AudioMid => 0f,
        GlobalParamId.AudioTreble => 0f,
        GlobalParamId.AudioSpectralCentroid => 0f,
        GlobalParamId.AudioSpectralCentroidHz => 0f,
        GlobalParamId.AudioFlux => 0f,
        GlobalParamId.AudioSampleRate => 0u,
        GlobalParamId.AudioBinCount => 0u,
        GlobalParamId.AudioNyquist => 0f,
        GlobalParamId.AudioOnset => 0f,
        GlobalParamId.AudioBeat => 0f,
        GlobalParamId.AudioBeatPhase => 0f,
        GlobalParamId.AudioBpm => 0f,
        GlobalParamId.AudioBeatConfidence => 0f,
        GlobalParamId.AudioLeftRms => 0f,
        GlobalParamId.AudioRightRms => 0f,
        GlobalParamId.AudioLeftPeak => 0f,
        GlobalParamId.AudioRightPeak => 0f,
        GlobalParamId.AudioBalance => 0f,
        GlobalParamId.AudioChannelCount => 0u,
        GlobalParamId.AudioVisualGain => 0f,
        _ => null
        };
    }
    static object? GetDrawPreviewValue(DrawParamId id, Vector2 size, Vector2 mousePosition) => id switch
    {
        DrawParamId.Resolution => size,
        DrawParamId.SurfacePos => Vector2.Zero,
        DrawParamId.Aspect => HlsxScreenSpaceMath.SafeAspect(size),
        DrawParamId.PixelSize => HlsxScreenSpaceMath.SafeInverse(size),
        DrawParamId.MousePosition => mousePosition,
        DrawParamId.MouseUV => HlsxScreenSpaceMath.SafeDivide(mousePosition, size),
        DrawParamId.MouseDelta => Vector2.Zero,
        DrawParamId.MouseDeltaUV => Vector2.Zero,
        DrawParamId.IsHovered => 0f,
        DrawParamId.IsPressed => 0f,
        DrawParamId.IsSelected => 0f,
        DrawParamId.TimeHovered => 0f,
        DrawParamId.TimeUnhovered => -1f,
        DrawParamId.TimePressed => 0f,
        DrawParamId.TimeUnpressed => -1f,
        DrawParamId.IsClicked => 0f,
        DrawParamId.TimeSinceClick => -1f,
        DrawParamId.IsDragging => 0f,
        DrawParamId.DragStart => Vector2.Zero,
        DrawParamId.DragDelta => Vector2.Zero,
        DrawParamId.ScrollDelta => 0f,
        DrawParamId.IsFocused => 0f,
        DrawParamId.IsDisabled => 0f,
        DrawParamId.ZIndex => 0f,
        DrawParamId.ScrollOffset => Vector2.Zero,
        DrawParamId.ViewportPos => Vector2.Zero,
        DrawParamId.ViewportSize => size,
        DrawParamId.IsClipped => 0f,
        DrawParamId.RandomW => 0f,
        _ => null
    };
    static bool TryResolveGlobal(string name, out GlobalParamSpec spec) => ShaderGlobalParamRegistry.TryGetStorageSpec(name, out spec) || ShaderGlobalParamRegistry.TryGetShaderSpec(name, out spec);
    static bool TryResolveDraw(string name, out DrawParamSpec spec) => ShaderDrawParamRegistry.TryGetStorageSpec(name, out spec) || ShaderDrawParamRegistry.TryGetShaderSpec(name, out spec);
}
