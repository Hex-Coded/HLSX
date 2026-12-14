using Hlsx.Interop;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using Hlsx.Slang;
namespace ShaderUI.Core.Compilation.Slang;
public sealed class SlangNativeRuntime
{
    const int SpirvHeaderSize = 5 * sizeof(uint);
    const uint SpirvMagic = 0x07230203u;
    const int MinRuntimeLaneCount = 1;
    const int MaxRuntimeLaneCount = 4;
    const int ProcessorsPerRuntimeLane = 2;
    static readonly int RuntimeLaneCount = Math.Clamp(Environment.ProcessorCount / ProcessorsPerRuntimeLane, MinRuntimeLaneCount, MaxRuntimeLaneCount);
    static readonly object HostsGate = new();
    static readonly Dictionary<string, SlangNativeRuntime> Hosts = new(StringComparer.OrdinalIgnoreCase);
    readonly SemaphoreSlim _compileGate;
    readonly ConcurrentQueue<nint> _availableGlobalSessions = new();
    readonly object _globalSessionCreationGate = new();
    readonly nint _libraryHandle;
    readonly Lazy<SlangResourceLayoutReader> resourceLayoutReader;
    readonly Lazy<SlangProgramLayoutReader> programLayoutReader;
    readonly SlangNativeApi.CreateGlobalSessionDelegate _createGlobalSession;
    readonly SlangNativeApi.LoadModuleFromSourceDelegate _loadModuleFromSource;
    int _createdGlobalSessionCount;
    SlangNativeRuntime(string libraryPath)
    {
        LibraryPath = Path.GetFullPath(libraryPath);
        _libraryHandle = NativeModule.LoadAbsolute(LibraryPath);
        if(_libraryHandle == IntPtr.Zero)
        {
            int errorCode = Marshal.GetLastWin32Error();
            throw new InvalidOperationException(WindowsNativeLoadDiagnostics.ForLibraryFailure($"Failed to load native Slang library '{LibraryPath}' (Win32 error {errorCode}).", errorCode));
        }
        resourceLayoutReader = new(() => new SlangResourceLayoutReader(_libraryHandle));
        programLayoutReader = new(() => new SlangProgramLayoutReader(_libraryHandle));
        nint initialGlobalSession = IntPtr.Zero;
        try
        {
            SlangNativeApi.GetBuildTagStringDelegate getBuildTag = GetExport<SlangNativeApi.GetBuildTagStringDelegate>("spGetBuildTagString");
            BuildTag = Marshal.PtrToStringUTF8(getBuildTag())?.Trim() ?? string.Empty;
            if(!BuildTag.Contains(SlangNativeToolchain.PinnedVersion, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Unexpected native Slang version. Expected {SlangNativeToolchain.PinnedVersion}, received '{BuildTag}'. Runtime='{LibraryPath}'.");
            _createGlobalSession = GetExport<SlangNativeApi.CreateGlobalSessionDelegate>("slang_createGlobalSession");
            _loadModuleFromSource = GetExport<SlangNativeApi.LoadModuleFromSourceDelegate>("slang_loadModuleFromSource");
            initialGlobalSession = CreateGlobalSession(0);
            _createdGlobalSessionCount = 1;
            _availableGlobalSessions.Enqueue(initialGlobalSession);
            initialGlobalSession = IntPtr.Zero;
            _compileGate = new SemaphoreSlim(RuntimeLaneCount, RuntimeLaneCount);
        }
        catch
        {
            ReleaseOwned(initialGlobalSession);
            NativeModule.Free(_libraryHandle);
            throw;
        }
    }
    public string LibraryPath { get; }
    public string BuildTag { get; }
    public static SlangNativeRuntime GetRequiredRuntime()
    {
        string? libraryPath = SlangNativeToolchain.FindNativeLibraryPath();
        if(string.IsNullOrWhiteSpace(libraryPath))
            throw new InvalidOperationException(SlangNativeToolchain.MissingRuntimeMessage);
        return GetOrCreate(libraryPath);
    }
    public static SlangNativeRuntime GetOrCreate(string libraryPath)
    {
        if(libraryPath is null)
            throw new ArgumentNullException(nameof(libraryPath));
        if(string.IsNullOrWhiteSpace(libraryPath))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(libraryPath));
        string fullPath = Path.GetFullPath(libraryPath);
        lock(HostsGate)
        {
            if(Hosts.TryGetValue(fullPath, out SlangNativeRuntime? existing))
                return existing;
            SlangNativeRuntime runtime = new(fullPath);
            Hosts.Add(fullPath, runtime);
            return runtime;
        }
    }
    public SlangNativeEmissionResult EmitPixelHlsl(string hlsl, string entryPoint, string profile, SlangNativeSourceLanguage sourceLanguage) => EmitHlsl(hlsl, entryPoint, profile, SlangNativeApi.FragmentStage, "pixel", sourceLanguage);
    public SlangNativeEmissionResult EmitVertexHlsl(string hlsl, string entryPoint, string profile, SlangNativeSourceLanguage sourceLanguage) => EmitHlsl(hlsl, entryPoint, profile, SlangNativeApi.VertexStage, "vertex", sourceLanguage);
    public SlangNativeEmissionResult EmitComputeHlsl(string hlsl, string entryPoint, string profile, SlangNativeSourceLanguage sourceLanguage) => EmitHlsl(hlsl, entryPoint, profile, SlangNativeApi.ComputeStage, "compute", sourceLanguage);
    public SlangNativeBinaryEmissionResult EmitPixelSpirv(string source, string entryPoint, SlangNativeSourceLanguage sourceLanguage) => EmitSpirv(source, entryPoint, SlangNativeApi.FragmentStage, "pixel", sourceLanguage);
    public SlangNativeBinaryEmissionResult EmitVertexSpirv(string source, string entryPoint, SlangNativeSourceLanguage sourceLanguage) => EmitSpirv(source, entryPoint, SlangNativeApi.VertexStage, "vertex", sourceLanguage);
    public SlangNativeBinaryEmissionResult EmitComputeSpirv(string source, string entryPoint, SlangNativeSourceLanguage sourceLanguage) => EmitSpirv(source, entryPoint, SlangNativeApi.ComputeStage, "compute", sourceLanguage);
    public SlangNativeGlslEmissionResult EmitPixelGlsl(string source, string entryPoint, SlangNativeSourceLanguage sourceLanguage)
    {
        SlangNativeTextEmissionResult result = EmitText(source, entryPoint, SlangNativeApi.FragmentStage, "pixel", sourceLanguage, SlangNativeApi.BuildGlslSessionArguments(sourceLanguage), "GLSL");
        return new(result.Succeeded, result.GeneratedSource, result.Diagnostics);
    }
    public SlangNativeTextEmissionResult EmitPixelMetal(string source, string entryPoint, SlangNativeSourceLanguage sourceLanguage) => EmitText(source, entryPoint, SlangNativeApi.FragmentStage, "pixel", sourceLanguage, SlangNativeApi.BuildMetalSessionArguments(sourceLanguage), "Metal");
    public SlangNativeTextEmissionResult EmitPixelWgsl(string source, string entryPoint, SlangNativeSourceLanguage sourceLanguage) => EmitText(source, entryPoint, SlangNativeApi.FragmentStage, "pixel", sourceLanguage, SlangNativeApi.BuildWgslSessionArguments(sourceLanguage), "WGSL");
    public SlangNativeGlslEmissionResult EmitVertexGlsl(string source, string entryPoint, SlangNativeSourceLanguage sourceLanguage)
    {
        SlangNativeTextEmissionResult result = EmitText(source, entryPoint, SlangNativeApi.VertexStage, "vertex", sourceLanguage, SlangNativeApi.BuildGlslSessionArguments(sourceLanguage), "GLSL");
        return new(result.Succeeded, result.GeneratedSource, result.Diagnostics);
    }
    public SlangNativeTextEmissionResult EmitVertexMetal(string source, string entryPoint, SlangNativeSourceLanguage sourceLanguage) => EmitText(source, entryPoint, SlangNativeApi.VertexStage, "vertex", sourceLanguage, SlangNativeApi.BuildMetalSessionArguments(sourceLanguage), "Metal");
    public SlangNativeTextEmissionResult EmitVertexWgsl(string source, string entryPoint, SlangNativeSourceLanguage sourceLanguage) => EmitText(source, entryPoint, SlangNativeApi.VertexStage, "vertex", sourceLanguage, SlangNativeApi.BuildWgslSessionArguments(sourceLanguage), "WGSL");
    public SlangNativeGlslEmissionResult EmitComputeGlsl(string source, string entryPoint, SlangNativeSourceLanguage sourceLanguage)
    {
        SlangNativeTextEmissionResult result = EmitText(source, entryPoint, SlangNativeApi.ComputeStage, "compute", sourceLanguage, SlangNativeApi.BuildGlslSessionArguments(sourceLanguage), "GLSL");
        return new(result.Succeeded, result.GeneratedSource, result.Diagnostics);
    }
    public SlangNativeTextEmissionResult EmitComputeMetal(string source, string entryPoint, SlangNativeSourceLanguage sourceLanguage) => EmitText(source, entryPoint, SlangNativeApi.ComputeStage, "compute", sourceLanguage, SlangNativeApi.BuildMetalSessionArguments(sourceLanguage), "Metal");
    public SlangNativeTextEmissionResult EmitComputeWgsl(string source, string entryPoint, SlangNativeSourceLanguage sourceLanguage) => EmitText(source, entryPoint, SlangNativeApi.ComputeStage, "compute", sourceLanguage, SlangNativeApi.BuildWgslSessionArguments(sourceLanguage), "WGSL");
    SlangNativeTextEmissionResult EmitText(string source, string entryPoint, uint stage, string stageName, SlangNativeSourceLanguage sourceLanguage, IReadOnlyList<string> arguments, string targetName)
    {
        if(entryPoint is null)
            throw new ArgumentNullException(nameof(entryPoint));
        if(string.IsNullOrWhiteSpace(entryPoint))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(entryPoint));
        _compileGate.Wait();
        nint globalSession = IntPtr.Zero;
        try
        {
            globalSession = RentGlobalSession();
            SlangNativeCodeEmissionResult emitted = EmitCodeLocked(globalSession, source ?? string.Empty, entryPoint, stage, stageName, sourceLanguage, arguments, targetName);
            if(!emitted.Succeeded || emitted.Code is not { Length: > 0 })
                return new(false, null, emitted.Diagnostics);
            string generatedSource = Encoding.UTF8.GetString(emitted.Code).TrimEnd('\0');
            if(string.IsNullOrWhiteSpace(generatedSource))
                return new(false, null, AppendDiagnostic(emitted.Diagnostics, $"Slang produced empty {targetName}."));
            return new(true, generatedSource, emitted.Diagnostics);
        }
        finally
        {
            if(globalSession != IntPtr.Zero)
                _availableGlobalSessions.Enqueue(globalSession);
            _ = _compileGate.Release();
        }
    }
    public SlangNativeBinaryEmissionResult EmitPixelDxil(string source, string entryPoint, SlangNativeSourceLanguage sourceLanguage) => EmitDxil(source, entryPoint, SlangNativeApi.FragmentStage, "pixel", sourceLanguage);
    public SlangNativeBinaryEmissionResult EmitVertexDxil(string source, string entryPoint, SlangNativeSourceLanguage sourceLanguage) => EmitDxil(source, entryPoint, SlangNativeApi.VertexStage, "vertex", sourceLanguage);
    public SlangNativeBinaryEmissionResult EmitComputeDxil(string source, string entryPoint, SlangNativeSourceLanguage sourceLanguage) => EmitDxil(source, entryPoint, SlangNativeApi.ComputeStage, "compute", sourceLanguage);
    SlangNativeBinaryEmissionResult EmitDxil(string source, string entryPoint, uint stage, string stageName, SlangNativeSourceLanguage sourceLanguage)
    {
        if(entryPoint is null)
            throw new ArgumentNullException(nameof(entryPoint));
        if(string.IsNullOrWhiteSpace(entryPoint))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(entryPoint));
        IReadOnlyList<string> arguments = SlangNativeApi.BuildDxilSessionArguments(sourceLanguage);
        string directory = RequireDxcDirectory();
        _compileGate.Wait();
        nint globalSession = IntPtr.Zero;
        try
        {
            globalSession = RentGlobalSession();
            ConfigureDxc(globalSession, directory);
            SlangNativeCodeEmissionResult emitted = EmitCodeLocked(globalSession, source ?? string.Empty, entryPoint, stage, stageName, sourceLanguage, arguments, "DXIL");
            if(!emitted.Succeeded || emitted.Code is not { Length: > 0 })
                return new(false, null, emitted.Diagnostics);
            SlangDxilContainer.Validate(emitted.Code);
            return new(true, emitted.Code, emitted.Diagnostics);
        }
        finally
        {
            if(globalSession != IntPtr.Zero)
                _availableGlobalSessions.Enqueue(globalSession);
            _ = _compileGate.Release();
        }
    }
    string RequireDxcDirectory()
    {
        if(!RuntimeInformation.IsOSPlatform(OSPlatform.Windows) && !RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            throw new PlatformNotSupportedException("DXIL emission currently supports Windows and Linux DXC distributions.");
        return SlangNativeToolchain.FindDxcDirectory(LibraryPath)
            ?? throw new InvalidOperationException($"DXIL emission requires a compatible DXC compiler with validation support. Set {SlangNativeToolchain.DxcDirectoryEnvironmentVariable} to its native library directory, or install it beside the selected Slang runtime.");
    }
    static void ConfigureDxc(nint globalSession, string directory)
    {
        SlangNativeApi.SetDownstreamCompilerPathDelegate setPath = SlangNativeApi.GetMethod<SlangNativeApi.SetDownstreamCompilerPathDelegate>(globalSession, SlangNativeApi.GlobalSetDownstreamCompilerPathSlot);
        nint path = Marshal.StringToCoTaskMemUTF8(directory);
        try { setPath(globalSession, SlangNativeApi.DxcPassThrough, path); }
        finally { Marshal.FreeCoTaskMem(path); }
    }
    public SlangNativeGraphicsSpirvEmissionResult EmitGraphicsSpirv(string source, string vertexEntryPoint, string fragmentEntryPoint, SlangNativeSourceLanguage sourceLanguage)
    {
        SlangNativeGraphicsEmissionResult emitted = EmitGraphics(source, vertexEntryPoint, fragmentEntryPoint, sourceLanguage, SlangNativeGraphicsTarget.Spirv);
        return new(emitted.Succeeded, emitted.VertexCode, emitted.FragmentCode, emitted.Diagnostics);
    }
    /// <summary>Emits both graphics entries from the same linked native program with a common target policy.</summary>
    public SlangNativeGraphicsEmissionResult EmitGraphics(string source, string vertexEntryPoint, string fragmentEntryPoint, SlangNativeSourceLanguage sourceLanguage, SlangNativeGraphicsTarget target) => EmitGraphics(source, vertexEntryPoint, fragmentEntryPoint, sourceLanguage, target, false);

    public SlangNativeGraphicsEmissionResult EmitGraphics(string source, string vertexEntryPoint, string fragmentEntryPoint, SlangNativeSourceLanguage sourceLanguage, SlangNativeGraphicsTarget target, bool captureReflection)
    {
        if(source is null)
            throw new ArgumentNullException(nameof(source));
        if(vertexEntryPoint is null)
            throw new ArgumentNullException(nameof(vertexEntryPoint));
        if(string.IsNullOrWhiteSpace(vertexEntryPoint))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(vertexEntryPoint));
        if(fragmentEntryPoint is null)
            throw new ArgumentNullException(nameof(fragmentEntryPoint));
        if(string.IsNullOrWhiteSpace(fragmentEntryPoint))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(fragmentEntryPoint));
        if(vertexEntryPoint == fragmentEntryPoint)
            throw new ArgumentException("Vertex and fragment entries must be distinct.", nameof(fragmentEntryPoint));
        IReadOnlyList<string> arguments = BuildGraphicsTargetArguments(sourceLanguage, target);
        string? dxcDirectory = target == SlangNativeGraphicsTarget.Dxil ? RequireDxcDirectory() : null;
        _compileGate.Wait();
        nint globalSession = IntPtr.Zero;
        try
        {
            globalSession = RentGlobalSession();
            if(dxcDirectory != null)
                ConfigureDxc(globalSession, dxcDirectory);
            SlangNativeCodeEmissionResult emitted = EmitCodeLocked(globalSession, source, fragmentEntryPoint, SlangNativeApi.FragmentStage, "graphics", sourceLanguage, arguments, target.ToString(), vertexEntryPoint, captureReflection: captureReflection);
            if(!emitted.Succeeded || emitted.Code is not { Length: > 0 } || emitted.SecondaryCode is not { Length: > 0 })
                return new(false, null, null, emitted.Diagnostics);
            byte[] vertexCode = emitted.SecondaryCode;
            byte[] fragmentCode = emitted.Code;
            if(target == SlangNativeGraphicsTarget.Spirv)
            {
                ValidateSpirv(vertexCode);
                ValidateSpirv(fragmentCode);
            }
            else if(target == SlangNativeGraphicsTarget.Dxil)
            {
                SlangDxilContainer.Validate(vertexCode);
                SlangDxilContainer.Validate(fragmentCode);
            }
            else
            {
                string vertexSource = Encoding.UTF8.GetString(vertexCode).TrimEnd('\0');
                string fragmentSource = Encoding.UTF8.GetString(fragmentCode).TrimEnd('\0');
                if(string.IsNullOrWhiteSpace(vertexSource) || string.IsNullOrWhiteSpace(fragmentSource))
                    return new(false, null, null, AppendDiagnostic(emitted.Diagnostics, $"Slang produced empty {target} graphics source."));
                vertexCode = Encoding.UTF8.GetBytes(vertexSource);
                fragmentCode = Encoding.UTF8.GetBytes(fragmentSource);
            }
            return new(true, vertexCode, fragmentCode, emitted.Diagnostics) { ProgramLayout = emitted.ProgramLayout };
        }
        finally
        {
            if(globalSession != IntPtr.Zero)
                _availableGlobalSessions.Enqueue(globalSession);
            _ = _compileGate.Release();
        }
    }
    static IReadOnlyList<string> BuildGraphicsTargetArguments(SlangNativeSourceLanguage sourceLanguage, SlangNativeGraphicsTarget target) => target switch
    {
        SlangNativeGraphicsTarget.Hlsl => SlangNativeApi.BuildSessionArguments(SlangNativeToolchain.GraphicsHlslProfile, sourceLanguage),
        SlangNativeGraphicsTarget.Spirv => SlangNativeApi.BuildSpirvSessionArguments(sourceLanguage),
        SlangNativeGraphicsTarget.Dxil => SlangNativeApi.BuildDxilSessionArguments(sourceLanguage),
        SlangNativeGraphicsTarget.Glsl => SlangNativeApi.BuildGlslSessionArguments(sourceLanguage),
        SlangNativeGraphicsTarget.Metal => SlangNativeApi.BuildMetalSessionArguments(sourceLanguage),
        SlangNativeGraphicsTarget.Wgsl => SlangNativeApi.BuildWgslSessionArguments(sourceLanguage),
        _ => throw new ArgumentOutOfRangeException(nameof(target))
    };

    /// <summary>Emits a pixel stage and copies declared resource coordinates from that same linked target program.</summary>
    public SlangNativeResourceEmissionResult EmitPixelWithResourceLayout(string source, string entryPoint, SlangNativeSourceLanguage sourceLanguage, SlangNativeGraphicsTarget target) => EmitPixelWithResourceLayout(source, entryPoint, sourceLanguage, target, false);

    public SlangNativeResourceEmissionResult EmitPixelWithResourceLayout(string source, string entryPoint, SlangNativeSourceLanguage sourceLanguage, SlangNativeGraphicsTarget target, bool captureReflection)
    {
        if(target is not (SlangNativeGraphicsTarget.Dxil or SlangNativeGraphicsTarget.Glsl or SlangNativeGraphicsTarget.Metal or SlangNativeGraphicsTarget.Wgsl))
            throw new ArgumentOutOfRangeException(nameof(target));
        return EmitResourceCode(source, entryPoint, sourceLanguage, target, SlangNativeApi.FragmentStage, "pixel", null, true, captureReflection);
    }

    /// <summary>Captures declared program layout from the same native session that emits the artifact.</summary>
    public SlangNativeResourceEmissionResult EmitWithReflection(string source, string entryPoint, SlangNativeSourceLanguage sourceLanguage, SlangNativeGraphicsTarget target, SlangNativeShaderStage stage, string? hlslProfile = null)
    {
        uint nativeStage = stage switch
        {
            SlangNativeShaderStage.Pixel => SlangNativeApi.FragmentStage,
            SlangNativeShaderStage.Vertex => SlangNativeApi.VertexStage,
            SlangNativeShaderStage.Compute => SlangNativeApi.ComputeStage,
            _ => throw new ArgumentOutOfRangeException(nameof(stage))
        };
        string stageName = stage switch
        {
            SlangNativeShaderStage.Pixel => "pixel",
            SlangNativeShaderStage.Vertex => "vertex",
            SlangNativeShaderStage.Compute => "compute",
            _ => throw new ArgumentOutOfRangeException(nameof(stage))
        };
        return EmitResourceCode(source, entryPoint, sourceLanguage, target, nativeStage, stageName, hlslProfile, false, true);
    }

    SlangNativeResourceEmissionResult EmitResourceCode(string source, string entryPoint, SlangNativeSourceLanguage sourceLanguage, SlangNativeGraphicsTarget target, uint stage, string stageName, string? hlslProfile, bool strictLayout, bool captureReflection)
    {
        if(source is null)
            throw new ArgumentNullException(nameof(source));
        if(entryPoint is null)
            throw new ArgumentNullException(nameof(entryPoint));
        if(string.IsNullOrWhiteSpace(entryPoint))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(entryPoint));
        IReadOnlyList<string> arguments = target == SlangNativeGraphicsTarget.Hlsl && hlslProfile != null
            ? SlangNativeApi.BuildSessionArguments(hlslProfile, sourceLanguage)
            : BuildGraphicsTargetArguments(sourceLanguage, target);
        string? dxcDirectory = target == SlangNativeGraphicsTarget.Dxil ? RequireDxcDirectory() : null;
        _compileGate.Wait();
        nint globalSession = IntPtr.Zero;
        try
        {
            globalSession = RentGlobalSession();
            if(dxcDirectory != null)
                ConfigureDxc(globalSession, dxcDirectory);
            SlangNativeCodeEmissionResult emitted = EmitCodeLocked(globalSession, source, entryPoint, stage, stageName, sourceLanguage, arguments, target.ToString(), resourceLayoutTarget: strictLayout ? target : null, captureReflection: captureReflection);
            if(!emitted.Succeeded || emitted.Code is not { Length: > 0 } || (strictLayout && emitted.ResourceBindings == null) || (captureReflection && emitted.ProgramLayout == null))
                return new(false, null, emitted.Diagnostics, Array.Empty<SlangResourceBinding>());
            byte[] code = emitted.Code;
            if(target == SlangNativeGraphicsTarget.Dxil)
                SlangDxilContainer.Validate(code);
            else if(target == SlangNativeGraphicsTarget.Spirv)
                ValidateSpirv(code);
            else
            {
                string generated = Encoding.UTF8.GetString(code).TrimEnd('\0');
                if(string.IsNullOrWhiteSpace(generated))
                    return new(false, null, AppendDiagnostic(emitted.Diagnostics, $"Slang produced empty {target} source."), Array.Empty<SlangResourceBinding>());
                code = Encoding.UTF8.GetBytes(generated);
            }
            return new(true, code, emitted.Diagnostics, emitted.ResourceBindings ?? Array.Empty<SlangResourceBinding>()) { ProgramLayout = emitted.ProgramLayout };
        }
        finally
        {
            if(globalSession != IntPtr.Zero)
                _availableGlobalSessions.Enqueue(globalSession);
            _ = _compileGate.Release();
        }
    }

    // WebGL consumes both stages of one linked program.
    public SlangNativeWebGlEmissionResult EmitWebGlSpirv(string source, string fragmentEntryPoint, string? vertexEntryPoint, int textureBindingShift, int samplerBindingShift)
    {
        if(fragmentEntryPoint is null)
            throw new ArgumentNullException(nameof(fragmentEntryPoint));
        if(string.IsNullOrWhiteSpace(fragmentEntryPoint))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(fragmentEntryPoint));
        _compileGate.Wait();
        nint globalSession = IntPtr.Zero;
        try
        {
            globalSession = RentGlobalSession();
            SlangNativeCodeEmissionResult emitted = EmitCodeLocked(
                globalSession, source, fragmentEntryPoint, SlangNativeApi.FragmentStage,
                "pixel", SlangNativeSourceLanguage.Slang,
                SlangNativeApi.BuildWebGlSpirvSessionArguments(textureBindingShift, samplerBindingShift, hasVertexStage: vertexEntryPoint is not null),
                "WebGL SPIR-V", vertexEntryPoint, restrictFileAccess: true);
            return new(emitted.Succeeded, emitted.Code, emitted.SecondaryCode, emitted.Diagnostics);
        }
        finally
        {
            if(globalSession != IntPtr.Zero)
                _availableGlobalSessions.Enqueue(globalSession);
            _ = _compileGate.Release();
        }
    }
    SlangNativeEmissionResult EmitHlsl(string hlsl, string entryPoint, string profile, uint stage, string stageName, SlangNativeSourceLanguage sourceLanguage)
    {
        hlsl ??= string.Empty;
        if(entryPoint is null)
            throw new ArgumentNullException(nameof(entryPoint));
        if(string.IsNullOrWhiteSpace(entryPoint))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(entryPoint));
        if(profile is null)
            throw new ArgumentNullException(nameof(profile));
        if(string.IsNullOrWhiteSpace(profile))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(profile));
        if(stageName is null)
            throw new ArgumentNullException(nameof(stageName));
        if(string.IsNullOrWhiteSpace(stageName))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(stageName));
        _compileGate.Wait();
        nint globalSession = IntPtr.Zero;
        try
        {
            globalSession = RentGlobalSession();
            return EmitHlslLocked(globalSession, hlsl, entryPoint, profile, stage, stageName, sourceLanguage);
        }
        finally
        {
            if(globalSession != IntPtr.Zero)
                _availableGlobalSessions.Enqueue(globalSession);
            _ = _compileGate.Release();
        }
    }
    SlangNativeBinaryEmissionResult EmitSpirv(string source, string entryPoint, uint stage, string stageName, SlangNativeSourceLanguage sourceLanguage)
    {
        source ??= string.Empty;
        if(entryPoint is null)
            throw new ArgumentNullException(nameof(entryPoint));
        if(string.IsNullOrWhiteSpace(entryPoint))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(entryPoint));
        if(stageName is null)
            throw new ArgumentNullException(nameof(stageName));
        if(string.IsNullOrWhiteSpace(stageName))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(stageName));
        _compileGate.Wait();
        nint globalSession = IntPtr.Zero;
        try
        {
            globalSession = RentGlobalSession();
            return EmitSpirvLocked(globalSession, source, entryPoint, stage, stageName, sourceLanguage);
        }
        finally
        {
            if(globalSession != IntPtr.Zero)
                _availableGlobalSessions.Enqueue(globalSession);
            _ = _compileGate.Release();
        }
    }
    nint RentGlobalSession()
    {
        if(_availableGlobalSessions.TryDequeue(out nint globalSession))
            return globalSession;
        lock(_globalSessionCreationGate)
        {
            if(_availableGlobalSessions.TryDequeue(out globalSession))
                return globalSession;
            int laneIndex = _createdGlobalSessionCount;
            if(laneIndex >= RuntimeLaneCount)
            {
                while(!_availableGlobalSessions.TryDequeue(out globalSession))
                    Thread.Yield();
                return globalSession;
            }
            globalSession = CreateGlobalSession(laneIndex);
            _createdGlobalSessionCount = laneIndex + 1;
            return globalSession;
        }
    }
    nint CreateGlobalSession(int laneIndex)
    {
        int result = _createGlobalSession(SlangNativeApi.ApiVersion, out nint globalSession);
        if(result < 0 || globalSession == IntPtr.Zero)
        {
            ReleaseOwned(globalSession);
            throw new InvalidOperationException($"slang_createGlobalSession failed for runtime lane {laneIndex} with {FormatResult(result)}.");
        }
        try
        {
            ConfigureSpirvDownstreamPaths(globalSession);
            return globalSession;
        }
        catch
        {
            ReleaseOwned(globalSession);
            throw;
        }
    }

    void ConfigureSpirvDownstreamPaths(nint globalSession)
    {
        // Loading the primary DLL by absolute path does not establish a search
        // path for the downstream libraries Slang opens later. In particular,
        // the isolated worker runs from a temporary shader directory. Register
        // the selected compiler's own distribution on every global session;
        // do not change the process cwd, PATH, or the shader file-system policy.
        string directory = Path.GetDirectoryName(LibraryPath)
            ?? throw new InvalidOperationException($"Slang runtime path has no parent directory: '{LibraryPath}'.");
        SlangNativeApi.SetDownstreamCompilerPathDelegate setPath =
            SlangNativeApi.GetMethod<SlangNativeApi.SetDownstreamCompilerPathDelegate>(globalSession, SlangNativeApi.GlobalSetDownstreamCompilerPathSlot);
        nint path = Marshal.StringToCoTaskMemUTF8(directory);
        try
        {
            // glslang, spirv-opt and spirv-dis are served by the same
            // slang-glslang native library in the pinned distribution.
            setPath(globalSession, SlangNativeApi.GlslangPassThrough, path);
            setPath(globalSession, SlangNativeApi.SpirvOptPassThrough, path);
            setPath(globalSession, SlangNativeApi.SpirvDisPassThrough, path);
        }
        finally
        {
            Marshal.FreeCoTaskMem(path);
        }
    }
    SlangNativeEmissionResult EmitHlslLocked(nint globalSession, string hlsl, string entryPoint, string profile, uint stage, string stageName, SlangNativeSourceLanguage sourceLanguage)
    {
        SlangNativeCodeEmissionResult emitted = EmitCodeLocked(globalSession, hlsl, entryPoint, stage, stageName, sourceLanguage, SlangNativeApi.BuildSessionArguments(profile, sourceLanguage), "HLSL");
        if(!emitted.Succeeded || emitted.Code == null || emitted.Code.Length == 0)
            return new SlangNativeEmissionResult(false, null, emitted.Diagnostics);
        string generatedHlsl = Encoding.UTF8.GetString(emitted.Code).TrimEnd('\0');
        if(string.IsNullOrWhiteSpace(generatedHlsl))
            return new SlangNativeEmissionResult(false, null, AppendDiagnostic(emitted.Diagnostics, "Slang produced empty HLSL."));
        return new SlangNativeEmissionResult(true, generatedHlsl, emitted.Diagnostics);
    }
    SlangNativeBinaryEmissionResult EmitSpirvLocked(nint globalSession, string source, string entryPoint, uint stage, string stageName, SlangNativeSourceLanguage sourceLanguage)
    {
        SlangNativeCodeEmissionResult emitted = EmitCodeLocked(globalSession, source, entryPoint, stage, stageName, sourceLanguage, SlangNativeApi.BuildSpirvSessionArguments(sourceLanguage), "SPIR-V");
        if(!emitted.Succeeded || emitted.Code == null || emitted.Code.Length == 0)
            return new SlangNativeBinaryEmissionResult(false, null, emitted.Diagnostics);
        ValidateSpirv(emitted.Code);
        return new SlangNativeBinaryEmissionResult(true, emitted.Code, emitted.Diagnostics);
    }
    public static void ValidateSpirv(ReadOnlySpan<byte> code)
    {
        if(code.Length < SpirvHeaderSize || code.Length % sizeof(uint) != 0)
            throw new InvalidOperationException($"Slang returned invalid SPIR-V byte length {code.Length}.");
        uint magic = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(code);
        if(magic != SpirvMagic)
            throw new InvalidOperationException($"Slang returned invalid SPIR-V magic 0x{magic:X8}.");
    }
    SlangNativeCodeEmissionResult EmitCodeLocked(nint globalSession, string source, string entryPoint, uint stage, string stageName, SlangNativeSourceLanguage sourceLanguage, IReadOnlyList<string> sessionArguments, string targetName, string? vertexEntryPoint = null, bool restrictFileAccess = false, SlangNativeGraphicsTarget? resourceLayoutTarget = null, bool captureReflection = false)
    {
        StringBuilder diagnostics = new();
        nint auxiliaryAllocation = IntPtr.Zero;
        nint session = IntPtr.Zero;
        nint module = IntPtr.Zero;
        nint entryPointComponent = IntPtr.Zero;
        nint vertexEntryPointComponent = IntPtr.Zero;
        nint composite = IntPtr.Zero;
        nint linked = IntPtr.Zero;
        try
        {
            SlangNativeApi.SessionDesc sessionDesc = SlangNativeApi.SessionDesc.CreateForCommandLineParsing();
            int parseResult = WithUtf8Arguments(sessionArguments, (argc, argv) =>
            {
                SlangNativeApi.ParseCommandLineArgumentsDelegate parse = SlangNativeApi.GetMethod<SlangNativeApi.ParseCommandLineArgumentsDelegate>(globalSession, SlangNativeApi.GlobalParseCommandLineArgumentsSlot);
                return parse(globalSession, argc, argv, ref sessionDesc, out auxiliaryAllocation);
            });
            if(parseResult < 0)
                return CodeFailure(diagnostics, $"Slang failed to parse the native {targetName} session options with {FormatResult(parseResult)}.");
            if(restrictFileAccess)
                sessionDesc.FileSystem = SlangDenyFileSystem.Instance;
            SlangNativeApi.CreateSessionDelegate createSession = SlangNativeApi.GetMethod<SlangNativeApi.CreateSessionDelegate>(globalSession, SlangNativeApi.GlobalCreateSessionSlot);
            int createSessionResult = createSession(globalSession, ref sessionDesc, out session);
            if(createSessionResult < 0 || session == IntPtr.Zero)
                return CodeFailure(diagnostics, $"Slang failed to create a {targetName} compilation session with {FormatResult(createSessionResult)}.");
            nint loadDiagnostics = IntPtr.Zero;
            module = LoadModule(session, source, stageName, sourceLanguage, out loadDiagnostics, addModuleDeclaration: !restrictFileAccess);
            AppendDiagnostics(diagnostics, loadDiagnostics);
            if(module == IntPtr.Zero)
                return CodeFailure(diagnostics, "Slang failed to load the shader module.");
            entryPointComponent = FindEntryPoint(module, entryPoint, stage, diagnostics);
            if(entryPointComponent == IntPtr.Zero)
                return CodeFailure(diagnostics, $"Slang failed to validate entry point '{entryPoint}'.");
            if(vertexEntryPoint is not null)
            {
                vertexEntryPointComponent = FindEntryPoint(module, vertexEntryPoint, SlangNativeApi.VertexStage, diagnostics);
                if(vertexEntryPointComponent == IntPtr.Zero)
                    return CodeFailure(diagnostics, $"Slang failed to validate entry point '{vertexEntryPoint}'.");
            }
            int componentCount = vertexEntryPoint is null ? 2 : 3;
            nint components = Marshal.AllocHGlobal(checked(componentCount * IntPtr.Size));
            try
            {
                Marshal.WriteIntPtr(components, 0, module);
                Marshal.WriteIntPtr(components, IntPtr.Size, entryPointComponent);
                if(vertexEntryPoint is not null)
                    Marshal.WriteIntPtr(components, 2 * IntPtr.Size, vertexEntryPointComponent);
                SlangNativeApi.CreateCompositeComponentTypeDelegate createComposite = SlangNativeApi.GetMethod<SlangNativeApi.CreateCompositeComponentTypeDelegate>(session, SlangNativeApi.SessionCreateCompositeComponentTypeSlot);
                nint compositeDiagnostics = IntPtr.Zero;
                int compositeResult = createComposite(session, components, (nint)componentCount, out composite, out compositeDiagnostics);
                AppendDiagnostics(diagnostics, compositeDiagnostics);
                if(compositeResult < 0 || composite == IntPtr.Zero)
                    return CodeFailure(diagnostics, $"Slang failed to compose the module and entry points with {FormatResult(compositeResult)}.");
            }
            finally
            {
                Marshal.FreeHGlobal(components);
            }
            SlangNativeApi.LinkDelegate link = SlangNativeApi.GetMethod<SlangNativeApi.LinkDelegate>(composite, SlangNativeApi.ComponentLinkSlot);
            nint linkDiagnostics = IntPtr.Zero;
            int linkResult = link(composite, out linked, out linkDiagnostics);
            AppendDiagnostics(diagnostics, linkDiagnostics);
            if(linkResult < 0 || linked == IntPtr.Zero)
                return CodeFailure(diagnostics, $"Slang failed to link the {stageName} program with {FormatResult(linkResult)}.");
            byte[]? bytes = ReadEntryPointCode(linked, 0, diagnostics);
            if(bytes is null)
                return CodeFailure(diagnostics, $"Slang produced no {targetName} output.");
            byte[]? secondary = vertexEntryPoint is null ? null : ReadEntryPointCode(linked, 1, diagnostics);
            if(vertexEntryPoint is not null && secondary is null)
                return CodeFailure(diagnostics, $"Slang produced no vertex {targetName} output.");
            IReadOnlyList<SlangResourceBinding>? bindings = null;
            SlangProgramLayout? programLayout = null;
            if(resourceLayoutTarget != null || captureReflection)
            {
                SlangNativeApi.GetLayoutDelegate getLayout = SlangNativeApi.GetMethod<SlangNativeApi.GetLayoutDelegate>(linked, SlangNativeApi.ComponentGetLayoutSlot);
                nint layout = getLayout(linked, 0, out nint layoutDiagnostics);
                AppendDiagnostics(diagnostics, layoutDiagnostics);
                if(resourceLayoutTarget is SlangNativeGraphicsTarget layoutTarget)
                    bindings = resourceLayoutReader.Value.Read(layout, layoutTarget);
                if(captureReflection)
                    programLayout = programLayoutReader.Value.Read(layout);
            }
            return new SlangNativeCodeEmissionResult(true, bytes, diagnostics.ToString().Trim(), secondary, bindings, programLayout);
        }
        catch(Exception exception)
        {
            AppendLine(diagnostics, exception.Message);
            return new SlangNativeCodeEmissionResult(false, null, WindowsNativeLoadDiagnostics.ForCompilerFailure(diagnostics.ToString().Trim(), RuntimeInformation.IsOSPlatform(OSPlatform.Windows)));
        }
        finally
        {
            ReleaseOwned(linked);
            ReleaseOwned(composite);
            ReleaseOwned(vertexEntryPointComponent);
            ReleaseOwned(entryPointComponent);
            // The session owns this borrowed module; releasing it here corrupts session ownership.
            ReleaseOwned(session);
            ReleaseOwned(auxiliaryAllocation);
        }
    }
    static nint FindEntryPoint(nint module, string entryPoint, uint stage, StringBuilder diagnostics)
    {
        nint entryName = Marshal.StringToCoTaskMemUTF8(entryPoint);
        try
        {
            SlangNativeApi.FindAndCheckEntryPointDelegate findAndCheck = SlangNativeApi.GetMethod<SlangNativeApi.FindAndCheckEntryPointDelegate>(module, SlangNativeApi.ModuleFindAndCheckEntryPointSlot);
            int result = findAndCheck(module, entryName, stage, out nint component, out nint messages);
            AppendDiagnostics(diagnostics, messages);
            if(result >= 0 && component != IntPtr.Zero)
                return component;
            ReleaseOwned(component);
            AppendLine(diagnostics, $"Slang entry point validation failed with {FormatResult(result)}.");
            return IntPtr.Zero;
        }
        finally { Marshal.FreeCoTaskMem(entryName); }
    }

    static byte[]? ReadEntryPointCode(nint linked, int index, StringBuilder diagnostics)
    {
        SlangNativeApi.GetEntryPointCodeDelegate getCode = SlangNativeApi.GetMethod<SlangNativeApi.GetEntryPointCodeDelegate>(linked, SlangNativeApi.ComponentGetEntryPointCodeSlot);
        nint code = IntPtr.Zero;
        try
        {
            int result = getCode(linked, index, 0, out code, out nint messages);
            AppendDiagnostics(diagnostics, messages);
            if(result < 0 || code == IntPtr.Zero)
            {
                AppendLine(diagnostics, $"Slang code generation failed with {FormatResult(result)}.");
                return null;
            }
            byte[] bytes = ReadBlobBytes(code);
            return bytes.Length == 0 ? null : bytes;
        }
        finally { ReleaseOwned(code); }
    }
    nint LoadModule(nint session, string hlsl, string stageName, SlangNativeSourceLanguage sourceLanguage, out nint diagnostics, bool addModuleDeclaration = true)
    {
        string moduleNameText = "shaderui_" + stageName + "_" + Guid.NewGuid().ToString("N");
        string extension;
        string sourceText;
        if(sourceLanguage == SlangNativeSourceLanguage.Slang)
        {
            extension = ".slang";
            sourceText = addModuleDeclaration ? "module " + moduleNameText + ";" + Environment.NewLine + hlsl : hlsl;
        }
        else if(sourceLanguage == SlangNativeSourceLanguage.Hlsl)
        {
            extension = ".hlsl";
            sourceText = hlsl;
        }
        else
        {
            throw new ArgumentOutOfRangeException(nameof(sourceLanguage));
        }
        nint moduleName = Marshal.StringToCoTaskMemUTF8(moduleNameText);
        nint path = Marshal.StringToCoTaskMemUTF8(moduleNameText + extension);
        nint source = Marshal.StringToCoTaskMemUTF8(sourceText);
        try
        {
            nuint sourceSize = checked((nuint)Encoding.UTF8.GetByteCount(sourceText));
            return _loadModuleFromSource(session, moduleName, path, source, sourceSize, out diagnostics);
        }
        finally
        {
            Marshal.FreeCoTaskMem(source);
            Marshal.FreeCoTaskMem(path);
            Marshal.FreeCoTaskMem(moduleName);
        }
    }
    T GetExport<T>(string name) where T : Delegate
    {
        nint address = NativeModule.GetExport(_libraryHandle, name);
        return Marshal.GetDelegateForFunctionPointer<T>(address);
    }
    static int WithUtf8Arguments(IReadOnlyList<string> arguments, Func<int, nint, int> action)
    {
        List<nint> strings = new(arguments.Count);
        nint argv = IntPtr.Zero;
        try
        {
            argv = Marshal.AllocHGlobal(checked(arguments.Count * IntPtr.Size));
            for(int i = 0; i < arguments.Count; i++)
            {
                nint value = Marshal.StringToCoTaskMemUTF8(arguments[i]);
                strings.Add(value);
                Marshal.WriteIntPtr(argv, i * IntPtr.Size, value);
            }
            return action(arguments.Count, argv);
        }
        finally
        {
            if(argv != IntPtr.Zero)
                Marshal.FreeHGlobal(argv);
            for(int i = 0; i < strings.Count; i++)
                Marshal.FreeCoTaskMem(strings[i]);
        }
    }
    static SlangNativeCodeEmissionResult CodeFailure(StringBuilder diagnostics, string message)
    {
        AppendLine(diagnostics, message);
        return new SlangNativeCodeEmissionResult(false, null, WindowsNativeLoadDiagnostics.ForCompilerFailure(diagnostics.ToString().Trim(), RuntimeInformation.IsOSPlatform(OSPlatform.Windows)));
    }
    static string AppendDiagnostic(string diagnostics, string message)
    {
        if(string.IsNullOrWhiteSpace(diagnostics))
            return message;
        return diagnostics.Trim() + Environment.NewLine + message;
    }
    static void AppendDiagnostics(StringBuilder destination, nint blob)
    {
        if(blob == IntPtr.Zero)
            return;
        try
        {
            string value = ReadBlob(blob).Trim();
            if(value.Length != 0)
                AppendLine(destination, value);
        }
        finally
        {
            ReleaseOwned(blob);
        }
    }
    static void AppendLine(StringBuilder destination, string value)
    {
        if(string.IsNullOrWhiteSpace(value))
            return;
        if(destination.Length != 0)
            destination.AppendLine();
        destination.Append(value.Trim());
    }
    static byte[] ReadBlobBytes(nint blob)
    {
        if(blob == IntPtr.Zero)
            return [];
        SlangNativeApi.GetBufferPointerDelegate getPointer = SlangNativeApi.GetMethod<SlangNativeApi.GetBufferPointerDelegate>(blob, SlangNativeApi.BlobGetBufferPointerSlot);
        SlangNativeApi.GetBufferSizeDelegate getSize = SlangNativeApi.GetMethod<SlangNativeApi.GetBufferSizeDelegate>(blob, SlangNativeApi.BlobGetBufferSizeSlot);
        nint pointer = getPointer(blob);
        nuint size = getSize(blob);
        if(pointer == IntPtr.Zero || size == 0)
            return [];
        if(size > int.MaxValue)
            throw new InvalidOperationException($"Slang returned an unexpectedly large blob ({size} bytes).");
        byte[] bytes = new byte[checked((int)size)];
        Marshal.Copy(pointer, bytes, 0, bytes.Length);
        return bytes;
    }
    static string ReadBlob(nint blob)
    {
        if(blob == IntPtr.Zero)
            return string.Empty;
        SlangNativeApi.GetBufferPointerDelegate getPointer =
            SlangNativeApi.GetMethod<SlangNativeApi.GetBufferPointerDelegate>(blob, SlangNativeApi.BlobGetBufferPointerSlot);
        SlangNativeApi.GetBufferSizeDelegate getSize =
            SlangNativeApi.GetMethod<SlangNativeApi.GetBufferSizeDelegate>(blob, SlangNativeApi.BlobGetBufferSizeSlot);
        nint pointer = getPointer(blob);
        nuint size = getSize(blob);
        if(pointer == IntPtr.Zero || size == 0)
            return string.Empty;
        if(size > int.MaxValue)
            throw new InvalidOperationException($"Slang returned an unexpectedly large blob ({size} bytes).");
        return (Marshal.PtrToStringUTF8(pointer, checked((int)size)) ?? string.Empty).TrimEnd('\0');
    }
    static void ReleaseOwned(nint instance)
    {
        if(instance == IntPtr.Zero)
            return;
        try
        {
            SlangNativeApi.ReleaseDelegate release =
                SlangNativeApi.GetMethod<SlangNativeApi.ReleaseDelegate>(instance, SlangNativeApi.UnknownReleaseSlot);
            _ = release(instance);
        }
        catch
        {
        }
    }
    static string FormatResult(int result) => $"SlangResult 0x{unchecked((uint)result):X8}";
    readonly record struct SlangNativeCodeEmissionResult(bool Succeeded, byte[]? Code, string Diagnostics, byte[]? SecondaryCode = null, IReadOnlyList<SlangResourceBinding>? ResourceBindings = null, SlangProgramLayout? ProgramLayout = null);
}
