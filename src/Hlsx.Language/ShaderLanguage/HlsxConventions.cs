using Hlsx.Language.AutoParams;
namespace Hlsx.Language.ShaderLanguage;
public static class HlsxConventions
{
    public static class Shader
    {
        public const string EntryPoint = "main";
        public const string PixelShaderProfile = "ps_5_0";
        public const string FullscreenShaderPassCacheName = "FullscreenShaderPass";
        public const string VertexShaderProfile = "vs_5_0";
    }
    public static class Vertex
    {
        public const string AuthorVertexType = "VertexData";
        public const string AuthorPixelType = "PixelData";
        public const string AuthorInstanceType = "InstanceData";
        public const string AuthorMeshVertexType = "MeshVertexData";
        public const string AuthorMeshPixelType = "MeshPixelData";
        public const string GeneratedEntryPoint = "Hlsx_VertexMain";
        public const string GeneratedRequirementsFunction = "Hlsx_VertexRequirements";
        public const string GeneratedCornerFunction = "Hlsx_VertexCorner";
    }
    public static class CBuffer
    {
        public const int UserRegister = 0;
        public const string DefaultUserName = "ShaderParams";
        public const string LayoutName = "LayoutParams";
        public const int GlobalRegister = 1;
        public const string GlobalName = "_Globals";
        public static int GlobalSizeInBytes => ShaderGlobalParamRegistry.Layout.SizeInBytes;
        public const int LayerRegister = 2;
        public const string LayerName = "_LayerParams";
        public const int DrawRegister = 3;
        public const string DrawName = "ShaderUIDrawGlobals";
        public const int DrawSizeInBytes = 192;
    }
    public static class Multipass
    {
        public const int HighestAssignableTextureSlot = 124;
        public const int DefaultAudioWaveformSlot = 125;
        public const int DynamicMetricCollectionSlot = 126;
        public const int DefaultAudioSpectrumSlot = 127;
    }
    public static class Types
    {
        public const string Bool = "bool";
        public const string Float = "float";
        public const string Int = "int";
        public const string UInt = "uint";
        public const string Float2 = "float2";
        public const string Float3 = "float3";
        public const string Float4 = "float4";
        public const string Int2 = "int2";
        public const string Int3 = "int3";
        public const string Int4 = "int4";
        public const string Half = "half";
        public const string Half2 = "half2";
        public const string Half3 = "half3";
        public const string Half4 = "half4";
        public const string String = "string";
    }
    public static class Annotation
    {
        public const string Bool = "Bool";
        public const string Color = "Color";
        public const string Range = "Range";
        public const string Step = "Step";
        public const string Enum = "Enum";
        public const string Group = "Group";
        public const string Tooltip = "Tooltip";
        public const string Hide = "Hide";
        public const string HideIf = "HideIf";
        public const string Log = "Log";
        public const string LogScale = "LogScale";
        public const string Labels = "Labels";
        public const string VectorLabel = "VectorLabel";
        public const string LayoutString = "LayoutString";
        public const string LayoutUnit = "LayoutUnit";
        public const string AuthoringResolution = "AuthoringResolution";
        public const string FontFamily = "FontFamily";
        public const string LetterSpacing = "LetterSpacing";
        public const string LineHeight = "LineHeight";
        public const string TextAlign = "TextAlign";
        public const string WrapWidth = "WrapWidth";
        public const string TextDirection = "TextDirection";
        public const string Media = "Media";
        public const string LiveAudio = "LiveAudio";
        public const string AudioTexture = "AudioTexture";
        public const string Sampler = "Sampler";
        public const string PassTexture = "PassTexture";
        public const string Pass = "Pass";
        public const string Vertex = "Vertex";
    }
    public static class Groups
    {
        public const string Layout = "Layout";
        public const string TextFont = "Text.Font";
    }
    public static class Fonts
    {
        public const string SegoeUi = "Segoe UI";
        public const string SegoeUiBlack = "Segoe UI Black";
    }
    public static class LayoutParam
    {
        public const string TitleFontSize = "titleFontSize";
        public const string TitleFontFamily = "titleFontFamily";
        public const string TitleFontWeight = "titleFontWeight";
        public const string TitleItalic = "titleItalic";
        public const string SubtitleFontSize = "subtitleFontSize";
        public const string SubtitleFontFamily = "subtitleFontFamily";
        public const string SubtitleFontWeight = "subtitleFontWeight";
        public const string SubtitleItalic = "subtitleItalic";
    }
    public static class AutoParam
    {
        public const string TimeHovered = "timeHovered";
        public const string TimeUnhovered = "timeUnhovered";
        public const string TimePressed = "timePressed";
        public const string TimeUnpressed = "timeUnpressed";
        public const string IsClicked = "isClicked";
        public const string TimeSinceClick = "timeSinceClick";
        public const string IsDragging = "isDragging";
        public const string DragStart = "dragStart";
        public const string DragDelta = "dragDelta";
        public const string ScrollDelta = "scrollDelta";
        public const string IsFocused = "isFocused";
        public const string IsDisabled = "isDisabled";
        public const string ZIndex = "zIndex";
        public const string ScrollOffset = "scrollOffset";
        public const string ViewportPos = "viewportPos";
        public const string ViewportSize = "viewportSize";
        public const string IsClipped = "isClipped";
        public const string BodyRectPx = "bodyRectPx";
        public static string[] RuntimeOnlyNames => ShaderRuntimeParamRegistry.RuntimeOnlyNames;
        public static bool IsRuntimeOnlyName(string name) => ShaderRuntimeParamRegistry.IsRuntimeOnlyName(name);
    }
    public static class DrawParam
    {
        public const string Resolution = "Size";
        public const string SurfacePos = "Position";
        public const string Aspect = "Aspect";
        public const string PixelSize = "PixelSize";
        public const string MousePosition = "mousePosition";
        public const string MouseUV = "mouseUV";
        public const string MouseDelta = "mouseDelta";
        public const string MouseDeltaUV = "mouseDeltaUV";
        public const string IsHovered = "widgetIsHovered";
        public const string IsPressed = "widgetIsPressed";
        public const string IsSelected = "widgetIsSelected";
        public const string RandomW = "randomW";
        public const string RasterTargetPosition = "rasterTargetPosition";
        public const string RasterTargetSize = "rasterTargetSize";
    }
    public static class GlobalParam
    {
        public const string Time = "time";
        public const string Dt = "dt";
        public const string Frame = "frame";
        public const string Fps = "fps";
        public const string DateYear = "dateYear";
        public const string DateMonth = "dateMonth";
        public const string DateDay = "dateDay";
        public const string DateDayOfWeek = "dateDayOfWeek";
        public const string DateDayOfYear = "dateDayOfYear";
        public const string DateHour = "dateHour";
        public const string DateMinute = "dateMinute";
        public const string DateSecond = "dateSecond";
        public const string DateMillisecond = "dateMillisecond";
        public const string DateDaysInMonth = "dateDaysInMonth";
        public const string DateIsLeapYear = "dateIsLeapYear";
        public const string DateMinuteProgress = "dateMinuteProgress";
        public const string DateHourProgress = "dateHourProgress";
        public const string DateDayProgress = "dateDayProgress";
        public const string DateWeekProgress = "dateWeekProgress";
        public const string DateMonthProgress = "dateMonthProgress";
        public const string DateYearProgress = "dateYearProgress";
        public const string HostPosition = "hostPosition";
        public const string HostSize = "hostSize";
        public const string HostAspect = "hostAspect";
        public const string HostPixelSize = "hostPixelSize";
        public const string MonitorPosition = "monitorPosition";
        public const string MonitorSize = "monitorSize";
        public const string MonitorAspect = "monitorAspect";
        public const string MonitorPixelSize = "monitorPixelSize";
        public const string MouseHostPosition = "mouseHostPosition";
        public const string MouseHostUV = "mouseHostUV";
        public const string MouseMonitorPosition = "mouseMonitorPosition";
        public const string MouseMonitorUV = "mouseMonitorUV";
        public const string RandomG = "randomG";
        public const string Cpu = "cpu";
        public const string Gpu = "gpu";
        public const string Ram = "ram";
        public const string Vram = "vram";
        public const string CpuSelf = "cpuSelf";
        public const string GpuSelf = "gpuSelf";
        public const string RamSelf = "ramSelf";
        public const string VramSelf = "vramSelf";
        public const string VramShared = "vramShared";
        public const string VramSelfShared = "vramSelfShared";
        public const string GpuGraphics = "gpuGraphics";
        public const string GpuCompute = "gpuCompute";
        public const string GpuCopy = "gpuCopy";
        public const string GpuVideoDecode = "gpuVideoDecode";
        public const string GpuVideoEncode = "gpuVideoEncode";
        public const string GpuVideoProcessing = "gpuVideoProcessing";
        public const string RamCommit = "ramCommit";
        public const string RamCommitPeak = "ramCommitPeak";
        public const string Metrics = "metrics";
        public const string Battery = "battery";
        public const string Charging = "charging";
        public const string NetUp = "netUp";
        public const string NetDown = "netDown";
        public const string HasCpu = "hasCpu";
        public const string HasGpu = "hasGpu";
        public const string HasRam = "hasRam";
        public const string HasVram = "hasVram";
        public const string HasBattery = "hasBattery";
        public const string HasNet = "hasNet";
    }
}

