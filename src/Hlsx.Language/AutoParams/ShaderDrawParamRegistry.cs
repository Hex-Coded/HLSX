using Hlsx.Language.Collections;
using Hlsx.Language.ShaderLanguage;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;

namespace Hlsx.Language.AutoParams;

public static class ShaderDrawParamRegistry
{
    static DrawParamSpec D(DrawParamId id, string storageName, string shaderPath, string hlslType, bool isLive = false) => new(id, "_" + storageName, shaderPath, hlslType, isLive);
    static DrawParamSpec W(DrawParamId id, string memberName, string hlslType, bool isLive = false) => D(id, "widget" + memberName, "Widget." + memberName, hlslType, isLive);
    static DrawParamSpec S(DrawParamId id, string storageName, string hlslType) => new(id, "_" + storageName, "", hlslType);
    static readonly DrawParamSpec[] Specs =
    [
        D(DrawParamId.Resolution, "Size", "Size", C.Types.Float2),
        D(DrawParamId.SurfacePos, "Position", "Position", C.Types.Float2),
        D(DrawParamId.Aspect, "Aspect", "Aspect", C.Types.Float),
        D(DrawParamId.PixelSize, "PixelSize", "PixelSize", C.Types.Float2),
        D(DrawParamId.MousePosition, C.DrawParam.MousePosition, "Mouse.Position", C.Types.Float2, true),
        D(DrawParamId.MouseUV, C.DrawParam.MouseUV, "Mouse.UV", C.Types.Float2, true),
        D(DrawParamId.MouseDelta, C.DrawParam.MouseDelta, "Mouse.Delta", C.Types.Float2, true),
        D(DrawParamId.MouseDeltaUV, C.DrawParam.MouseDeltaUV, "Mouse.DeltaUV", C.Types.Float2, true),
        W(DrawParamId.IsHovered, "IsHovered", C.Types.Float),
        W(DrawParamId.IsPressed, "IsPressed", C.Types.Float),
        W(DrawParamId.IsSelected, "IsSelected", C.Types.Float),
        W(DrawParamId.TimeHovered, "TimeHovered", C.Types.Float, true),
        W(DrawParamId.TimeUnhovered, "TimeUnhovered", C.Types.Float, true),
        W(DrawParamId.TimePressed, "TimePressed", C.Types.Float, true),
        W(DrawParamId.TimeUnpressed, "TimeUnpressed", C.Types.Float, true),
        W(DrawParamId.IsClicked, "IsClicked", C.Types.Float, true),
        W(DrawParamId.TimeSinceClick, "TimeSinceClick", C.Types.Float, true),
        W(DrawParamId.IsDragging, "IsDragging", C.Types.Float, true),
        W(DrawParamId.DragStart, "DragStart", C.Types.Float2, true),
        W(DrawParamId.DragDelta, "DragDelta", C.Types.Float2, true),
        W(DrawParamId.ScrollDelta, "ScrollDelta", C.Types.Float, true),
        W(DrawParamId.IsFocused, "IsFocused", C.Types.Float),
        W(DrawParamId.IsDisabled, "IsDisabled", C.Types.Float),
        W(DrawParamId.ZIndex, "ZIndex", C.Types.Float),
        W(DrawParamId.ScrollOffset, "ScrollOffset", C.Types.Float2),
        W(DrawParamId.ViewportPos, "ViewportPosition", C.Types.Float2),
        W(DrawParamId.ViewportSize, "ViewportSize", C.Types.Float2),
        W(DrawParamId.IsClipped, "IsClipped", C.Types.Float),
        D(DrawParamId.RandomW, C.DrawParam.RandomW, "Rand.Widget", C.Types.Float),
        S(DrawParamId.RasterTargetPosition, C.DrawParam.RasterTargetPosition, C.Types.Float2),
        S(DrawParamId.RasterTargetSize, C.DrawParam.RasterTargetSize, C.Types.Float2),
    ];

    static readonly DrawParamSpec[] ShaderFacingSpecs = ParamSpecs.ShaderFacing(Specs, static spec => spec.ShaderPath);
    static readonly Dictionary<string, DrawParamSpec> SpecByName = ParamSpecs.UniqueByName(Specs, static spec => spec.Name, "Draw");
    static readonly Dictionary<string, DrawParamSpec> SpecByShaderPath = ParamSpecs.UniqueByShaderPath(ShaderFacingSpecs, static spec => spec.ShaderPath, "Draw");
    static readonly Dictionary<DrawParamId, DrawParamSpec> SpecById = ParamSpecs.ById(Specs, static spec => spec.Id);
    static readonly string[] StorageNameList = ParamSpecs.Names(Specs, static spec => spec.Name);
    static readonly string[] ShaderPathList = ParamSpecs.Names(ShaderFacingSpecs, static spec => spec.ShaderPath);
    static readonly IReadOnlyList<DrawParamSpec> ReadOnlyStorageSpecs = HlsxCollectionSnapshot.Freeze(Specs);
    static readonly IReadOnlyList<DrawParamSpec> ReadOnlyShaderSpecs = HlsxCollectionSnapshot.Freeze(ShaderFacingSpecs);

    public static string[] StorageNames => HlsxCollectionSnapshot.Clone(StorageNameList);
    public static string[] ShaderPaths => HlsxCollectionSnapshot.Clone(ShaderPathList);
    public static IReadOnlyList<DrawParamSpec> StorageSpecs => ReadOnlyStorageSpecs;
    public static IReadOnlyList<DrawParamSpec> ShaderSpecs => ReadOnlyShaderSpecs;
    public static readonly CBufferLayout Layout = ParamSpecs.BuildLayout(Specs, static spec => spec.Name, static spec => spec.HlslType);
    public static string DrawCBufferHlsl => Layout.ToHlsl(C.CBuffer.DrawName, C.CBuffer.DrawRegister, "_d_pad");

    static ShaderDrawParamRegistry()
    {
        if(Layout.SizeInBytes != C.CBuffer.DrawSizeInBytes)
            throw new InvalidOperationException($"Draw constant-buffer convention is {C.CBuffer.DrawSizeInBytes} bytes, but the canonical registry layout is {Layout.SizeInBytes} bytes.");
    }

    public static bool IsStorageName(string storageName) => TryGetStorageSpec(storageName, out _);
    internal static bool IsLive(DrawParamId id) => TryGetSpec(id, out DrawParamSpec spec) && spec.IsLive;
    internal static DrawParamId ResolveStorageName(string storageName) => TryGetStorageSpec(storageName, out DrawParamSpec spec) ? spec.Id : DrawParamId.None;
    internal static string StorageName(DrawParamId id) => TryGetSpec(id, out DrawParamSpec spec) ? spec.Name : "";

    public static bool TryGetStorageSpec(string storageName, out DrawParamSpec spec)
    {
        if(!string.IsNullOrWhiteSpace(storageName) && SpecByName.TryGetValue(storageName, out spec))
            return true;
        spec = default;
        return false;
    }

    public static bool TryGetShaderSpec(string shaderPath, out DrawParamSpec spec)
    {
        if(!string.IsNullOrWhiteSpace(shaderPath) && SpecByShaderPath.TryGetValue(shaderPath, out spec))
            return true;
        spec = default;
        return false;
    }

    public static bool TryGetSpec(DrawParamId id, out DrawParamSpec spec)
    {
        if(SpecById.TryGetValue(id, out spec))
            return true;
        spec = default;
        return false;
    }

}
