using Hlsx.Language.AutoParams;
using Hlsx.Language.Materials;
using Hlsx.Language.Multipass;
using Hlsx.Language.Vertex;
namespace Hlsx.Language.Analysis;
public sealed class HlsxDocumentFeatures
{
    public static HlsxDocumentFeatures Empty { get; } = new(new Builder());
    public bool UsesTime { get; }
    public bool UsesDt { get; }
    public bool UsesFrame { get; }
    public bool UsesFps { get; }
    public bool UsesResolution { get; }
    public bool UsesMouse { get; }
    public bool UsesMouseHost { get; }
    public bool UsesMouseDelta { get; }
    public bool UsesWidgetState { get; }
    public bool UsesScreenState { get; }
    public bool UsesScrollState { get; }
    public bool UsesMediaTextures { get; }
    public bool UsesLiveAudioTexture { get; }
    public bool UsesGenericTextures { get; }
    public bool UsesDefaultAssetPaths { get; }
    public bool UsesAudioFileTexture { get; }
    public bool HasHiddenParameters { get; }
    public bool HasConditionalParameters { get; }
    public bool HasHiddenResources { get; }
    public bool HasConditionalResources { get; }
    public bool UsesMultipass { get; }
    public bool UsesPersistentPassTextures { get; }
    public bool UsesCustomVertexStage { get; }
    public bool UsesVertexGrid { get; }
    public bool UsesVertexRibbon { get; }
    public bool UsesVertexInstancing { get; }
    public bool RequiresTextureRuntime => UsesMediaTextures || UsesLiveAudioTexture || UsesAudioFileTexture || UsesGenericTextures || UsesDefaultAssetPaths || UsesMultipass;
    public bool RequiresAudioRuntime => UsesLiveAudioTexture || UsesAudioFileTexture || (RuntimeMetrics & HlsxRuntimeMetricMask.Audio) != 0;
    public bool RequiresMultipassRuntime => UsesMultipass;
    public bool RequiresVertexRuntime => UsesCustomVertexStage;
    public bool RequiresMouseRuntime => UsesMouse || UsesMouseHost || UsesMouseDelta;
    public bool RequiresRuntimeMetrics => RuntimeMetrics != HlsxRuntimeMetricMask.None;
    public bool HasDynamicVisibility => HasHiddenParameters || HasConditionalParameters || HasHiddenResources || HasConditionalResources;
    public HlsxRuntimeMetricMask RuntimeMetrics { get; }
    HlsxDocumentFeatures(Builder builder)
    {
        UsesTime = builder.UsesTime;
        UsesDt = builder.UsesDt;
        UsesFrame = builder.UsesFrame;
        UsesFps = builder.UsesFps;
        UsesResolution = builder.UsesResolution;
        UsesMouse = builder.UsesMouse;
        UsesMouseHost = builder.UsesMouseHost;
        UsesMouseDelta = builder.UsesMouseDelta;
        UsesWidgetState = builder.UsesWidgetState;
        UsesScreenState = builder.UsesScreenState;
        UsesScrollState = builder.UsesScrollState;
        UsesMediaTextures = builder.UsesMediaTextures;
        UsesLiveAudioTexture = builder.UsesLiveAudioTexture;
        UsesGenericTextures = builder.UsesGenericTextures;
        UsesDefaultAssetPaths = builder.UsesDefaultAssetPaths;
        UsesAudioFileTexture = builder.UsesAudioFileTexture;
        HasHiddenParameters = builder.HasHiddenParameters;
        HasConditionalParameters = builder.HasConditionalParameters;
        HasHiddenResources = builder.HasHiddenResources;
        HasConditionalResources = builder.HasConditionalResources;
        UsesMultipass = builder.UsesMultipass;
        UsesPersistentPassTextures = builder.UsesPersistentPassTextures;
        UsesCustomVertexStage = builder.UsesCustomVertexStage;
        UsesVertexGrid = builder.UsesVertexGrid;
        UsesVertexRibbon = builder.UsesVertexRibbon;
        UsesVertexInstancing = builder.UsesVertexInstancing;
        RuntimeMetrics = builder.RuntimeMetrics;
    }
    public static HlsxDocumentFeatures FromDocument(IReadOnlyList<ShaderParameter>? parameters, IReadOnlyList<ShaderResourceDeclaration>? resources) => FromDocument(HlsxSourceUsageIndex.Empty, parameters, resources, HlsxPassGraph.Empty, null);
    public static HlsxDocumentFeatures FromDocument(string? source, IReadOnlyList<ShaderParameter>? parameters, IReadOnlyList<ShaderResourceDeclaration>? resources)
    {
        string hlsl = source ?? "";
        return FromDocument(HlsxSourceUsageIndex.Build(hlsl), parameters, resources, HlsxPassGraphParser.Parse(hlsl), HlsxVertexDeclarationParser.Parse(hlsl));
    }
    public static HlsxDocumentFeatures FromDocument(HlsxSourceUsageIndex? usage, IReadOnlyList<ShaderParameter>? parameters, IReadOnlyList<ShaderResourceDeclaration>? resources, HlsxPassGraph? passGraph = null, HlsxVertexDeclaration? vertexStage = null)
    {
        Builder builder = CreateBuilder(usage, passGraph ?? HlsxPassGraph.Empty, vertexStage);
        if(parameters != null)
            for(int i = 0; i < parameters.Count; i++)
                ApplyParameter(builder, parameters[i]);
        if(resources != null)
            for(int i = 0; i < resources.Count; i++)
                ApplyResource(builder, resources[i]);
        return new HlsxDocumentFeatures(builder);
    }
    internal static HlsxDocumentFeatures FromSnapshots(HlsxSourceUsageIndex? usage, IReadOnlyList<HlsxParameterSnapshot>? parameters, IReadOnlyList<HlsxResourceSnapshot>? resources, HlsxPassGraph? passGraph = null, HlsxVertexDeclaration? vertexStage = null)
    {
        Builder builder = CreateBuilder(usage, passGraph ?? HlsxPassGraph.Empty, vertexStage);
        if(parameters != null)
            for(int i = 0; i < parameters.Count; i++)
                ApplyParameter(builder, parameters[i]);
        if(resources != null)
            for(int i = 0; i < resources.Count; i++)
                ApplyResource(builder, resources[i]);
        return new HlsxDocumentFeatures(builder);
    }
    static Builder CreateBuilder(HlsxSourceUsageIndex? usage, HlsxPassGraph passGraph, HlsxVertexDeclaration? vertexStage)
    {
        Builder builder = new();
        ApplySourceUsage(builder, usage ?? HlsxSourceUsageIndex.Empty);
        builder.UsesMultipass = passGraph.HasPasses;
        builder.UsesPersistentPassTextures = passGraph.HasPersistentTextures;
        builder.UsesCustomVertexStage = vertexStage != null;
        builder.UsesVertexGrid = vertexStage?.UsesGrid == true;
        builder.UsesVertexRibbon = vertexStage?.UsesRibbon == true;
        builder.UsesVertexInstancing = vertexStage?.UsesInstancing == true;
        return builder;
    }
    static void ApplySourceUsage(Builder builder, HlsxSourceUsageIndex usage)
    {
        builder.RuntimeMetrics |= usage.RuntimeMetrics;
        foreach(DrawParamId id in usage.ReferencedDrawIds)
            ApplyDrawId(builder, id);
        foreach(GlobalParamId id in usage.ReferencedGlobalIds)
            ApplyGlobalId(builder, id);
    }
    static void ApplyParameter(Builder builder, ShaderParameter? parameter)
    {
        if(parameter == null)
            return;
        ApplyParameter(builder, parameter.Name, parameter.Role, parameter.Hidden, parameter.HideIf != null);
    }
    static void ApplyParameter(Builder builder, HlsxParameterSnapshot? parameter)
    {
        if(parameter == null)
            return;
        ApplyParameter(builder, parameter.Name, parameter.Role, parameter.Hidden, parameter.HideIf != null);
    }
    static void ApplyParameter(Builder builder, string name, ShaderParamRole role, bool hidden, bool hasConditionalVisibility)
    {
        if(hidden)
            builder.HasHiddenParameters = true;
        if(hasConditionalVisibility)
            builder.HasConditionalParameters = true;
        if(string.IsNullOrWhiteSpace(name))
            return;
        if(role == ShaderParamRole.Draw)
        {
            ApplyDrawId(builder, ShaderDrawParamRegistry.ResolveStorageName(name));
            return;
        }
        if(role == ShaderParamRole.Global)
            ApplyGlobalParameter(builder, name);
    }
    static void ApplyResource(Builder builder, ShaderResourceDeclaration? resource)
    {
        if(resource == null)
            return;
        ApplyResource(builder, resource.Kind, resource.Hidden, resource.HideIf != null, resource.HasDefaultAssetPath);
    }
    static void ApplyResource(Builder builder, HlsxResourceSnapshot? resource)
    {
        if(resource == null)
            return;
        ApplyResource(builder, resource.Kind, resource.Hidden, resource.HideIf != null, resource.HasDefaultAssetPath);
    }
    static void ApplyResource(Builder builder, ShaderResourceKind kind, bool hidden, bool hasConditionalVisibility, bool hasDefaultAssetPath)
    {
        if(hidden)
            builder.HasHiddenResources = true;
        if(hasConditionalVisibility)
            builder.HasConditionalResources = true;
        if(hasDefaultAssetPath)
            builder.UsesDefaultAssetPaths = true;
        switch(kind)
        {
            case ShaderResourceKind.MediaFile:
                builder.UsesMediaTextures = true;
                break;
            case ShaderResourceKind.LiveAudio:
                builder.UsesLiveAudioTexture = true;
                break;
            case ShaderResourceKind.AudioFile:
                builder.UsesAudioFileTexture = true;
                break;
            case ShaderResourceKind.Unknown:
                builder.UsesGenericTextures = true;
                break;
        }
    }
    static void ApplyDrawId(Builder builder, DrawParamId id)
    {
        switch(id)
        {
            case DrawParamId.Resolution:
                builder.UsesResolution = true;
                break;
            case DrawParamId.MousePosition:
            case DrawParamId.MouseUV:
                builder.UsesMouse = true;
                break;
            case DrawParamId.MouseDelta:
            case DrawParamId.MouseDeltaUV:
                builder.UsesMouse = true;
                builder.UsesMouseDelta = true;
                break;
            case DrawParamId.SurfacePos:
            case DrawParamId.Aspect:
            case DrawParamId.PixelSize:
                builder.UsesScreenState = true;
                break;
            case DrawParamId.ScrollDelta:
            case DrawParamId.ScrollOffset:
                builder.UsesWidgetState = true;
                builder.UsesScrollState = true;
                break;
            case DrawParamId.ViewportPos:
            case DrawParamId.ViewportSize:
            case DrawParamId.IsClipped:
                builder.UsesWidgetState = true;
                builder.UsesScreenState = true;
                break;
            case DrawParamId.IsHovered:
            case DrawParamId.IsPressed:
            case DrawParamId.IsSelected:
            case DrawParamId.TimeHovered:
            case DrawParamId.TimeUnhovered:
            case DrawParamId.TimePressed:
            case DrawParamId.TimeUnpressed:
            case DrawParamId.IsClicked:
            case DrawParamId.TimeSinceClick:
            case DrawParamId.IsDragging:
            case DrawParamId.DragStart:
            case DrawParamId.DragDelta:
            case DrawParamId.IsFocused:
            case DrawParamId.IsDisabled:
            case DrawParamId.ZIndex:
            case DrawParamId.RandomW:
                builder.UsesWidgetState = true;
                break;
        }
    }
    static void ApplyGlobalParameter(Builder builder, string name)
    {
        if(ShaderGlobalParamRegistry.TryGetShaderSpec(name, out GlobalParamSpec shaderPathSpec))
        {
            ApplyGlobalId(builder, shaderPathSpec.Id);
            return;
        }
        if(ShaderGlobalParamRegistry.TryGetStorageSpec(name, out GlobalParamSpec storageSpec))
            ApplyGlobalId(builder, storageSpec.Id);
    }
    static void ApplyGlobalId(Builder builder, GlobalParamId id)
    {
        switch(id)
        {
            case GlobalParamId.Time:
                builder.UsesTime = true;
                break;
            case GlobalParamId.Dt:
                builder.UsesDt = true;
                break;
            case GlobalParamId.Frame:
                builder.UsesFrame = true;
                break;
            case GlobalParamId.Fps:
                builder.UsesFps = true;
                break;
            case GlobalParamId.HostPosition:
            case GlobalParamId.HostSize:
            case GlobalParamId.HostAspect:
            case GlobalParamId.HostPixelSize:
            case GlobalParamId.MonitorPosition:
            case GlobalParamId.MonitorSize:
            case GlobalParamId.MonitorAspect:
            case GlobalParamId.MonitorPixelSize:
                builder.UsesScreenState = true;
                break;
            case GlobalParamId.MouseHostPosition:
            case GlobalParamId.MouseHostUV:
                builder.UsesMouse = true;
                builder.UsesMouseHost = true;
                break;
            case GlobalParamId.MouseMonitorPosition:
            case GlobalParamId.MouseMonitorUV:
                builder.UsesMouse = true;
                break;
        }
    }
    public HlsxDocumentFeatures DeepClone()
    {
        return this;
    }
    sealed class Builder
    {
        public bool UsesTime;
        public bool UsesDt;
        public bool UsesFrame;
        public bool UsesFps;
        public bool UsesResolution;
        public bool UsesMouse;
        public bool UsesMouseHost;
        public bool UsesMouseDelta;
        public bool UsesWidgetState;
        public bool UsesScreenState;
        public bool UsesScrollState;
        public bool UsesMediaTextures;
        public bool UsesLiveAudioTexture;
        public bool UsesGenericTextures;
        public bool UsesDefaultAssetPaths;
        public bool UsesAudioFileTexture;
        public bool HasHiddenParameters;
        public bool HasConditionalParameters;
        public bool HasHiddenResources;
        public bool HasConditionalResources;
        public bool UsesMultipass;
        public bool UsesPersistentPassTextures;
        public bool UsesCustomVertexStage;
        public bool UsesVertexGrid;
        public bool UsesVertexRibbon;
        public bool UsesVertexInstancing;
        public HlsxRuntimeMetricMask RuntimeMetrics;
    }
}

