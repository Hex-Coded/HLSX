using System.Numerics;
namespace Hlsx.Language.AutoParams;
public sealed class HlsxFrameGlobalSnapshot
{
    public float Time { get; set; }
    public float Dt { get; set; }
    public uint Frame { get; set; }
    public float Fps { get; set; }
    public Vector2 HostPosition { get; set; }
    public Vector2 HostSize { get; set; }
    public Vector2 MonitorPosition { get; set; }
    public Vector2 MonitorSize { get; set; }
    public Vector2 MouseHostPosition { get; set; }
    public float RandomG { get; set; }
    public DateTime? LocalDateTime { get; set; }
    public static HlsxFrameGlobalSnapshot Create(float time, float dt, uint frame, float fps, Vector2 hostPosition, Vector2 hostSize, Vector2 monitorPosition, Vector2 monitorSize, Vector2 mouseHostPosition, float randomG, DateTime? localDateTime = null) => new()
    {
        Time = time,
        Dt = dt,
        Frame = frame,
        Fps = fps,
        HostPosition = hostPosition,
        HostSize = hostSize,
        MonitorPosition = monitorPosition,
        MonitorSize = monitorSize,
        MouseHostPosition = mouseHostPosition,
        RandomG = randomG,
        LocalDateTime = localDateTime
    };
    public void ApplyTo(HlsxGlobalValueSet values)
    {
        if(values == null)
            return;
        Vector2 hostSize = HostSize;
        Vector2 monitorSize = MonitorSize;
        if(monitorSize.X <= 0f || monitorSize.Y <= 0f)
            monitorSize = hostSize;
        Vector2 hostPixelSize = HlsxScreenSpaceMath.SafeInverse(hostSize);
        Vector2 monitorPixelSize = HlsxScreenSpaceMath.SafeInverse(monitorSize);
        Vector2 mouseHostUV = HlsxScreenSpaceMath.SafeDivide(MouseHostPosition, hostSize);
        Vector2 mouseDesktopPosition = HostPosition + MouseHostPosition;
        Vector2 mouseMonitorPosition = mouseDesktopPosition - MonitorPosition;
        Vector2 mouseMonitorUV = HlsxScreenSpaceMath.SafeDivide(mouseMonitorPosition, monitorSize);
        values.Set(HlsxGlobalKeys.Time, Time);
        values.Set(HlsxGlobalKeys.Dt, Dt);
        values.Set(HlsxGlobalKeys.Frame, Frame);
        values.Set(HlsxGlobalKeys.Fps, Fps);
        HlsxDateSnapshot.FromLocal(LocalDateTime ?? DateTime.Now).ApplyTo(values);
        values.Set(HlsxGlobalKeys.HostPosition, HostPosition);
        values.Set(HlsxGlobalKeys.HostSize, hostSize);
        values.Set(HlsxGlobalKeys.HostAspect, HlsxScreenSpaceMath.SafeAspect(hostSize));
        values.Set(HlsxGlobalKeys.HostPixelSize, hostPixelSize);
        values.Set(HlsxGlobalKeys.MonitorPosition, MonitorPosition);
        values.Set(HlsxGlobalKeys.MonitorSize, monitorSize);
        values.Set(HlsxGlobalKeys.MonitorAspect, HlsxScreenSpaceMath.SafeAspect(monitorSize));
        values.Set(HlsxGlobalKeys.MonitorPixelSize, monitorPixelSize);
        values.Set(HlsxGlobalKeys.MouseHostPosition, MouseHostPosition);
        values.Set(HlsxGlobalKeys.MouseHostUV, mouseHostUV);
        values.Set(HlsxGlobalKeys.MouseMonitorPosition, mouseMonitorPosition);
        values.Set(HlsxGlobalKeys.MouseMonitorUV, mouseMonitorUV);
        values.Set(HlsxGlobalKeys.RandomG, RandomG);
    }
    public static HlsxFrameGlobalSnapshot Empty() => new();
}
