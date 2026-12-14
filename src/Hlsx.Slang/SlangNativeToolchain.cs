using System.Runtime.InteropServices;
namespace ShaderUI.Core.Compilation.Slang;

public static class SlangNativeToolchain
{
    public const string PinnedVersion = "2026.14.1";
    public const string EnvironmentVariable = "SHADERUI_SLANGC";
    public const string VulkanSpirvProfile = "spirv_1_3";
    public const string GraphicsHlslProfile = "sm_5_0";
    public const string DxilProfile = "sm_6_0";
    public const string GlslProfile = "glsl_450";
    public const string DxcDirectoryEnvironmentVariable = "HLSX_DXC_DIRECTORY";
    public const string PixelFrontendIdentity = "Slang.Native.2026.14.1.Slang2026.ps.column-major.preserve-params.no-mangle.no-hlsl-pack-constant-buffer-elements.line-directives-none.direct-source-v1";
    public const string VertexFrontendIdentity = "Slang.Native.2026.14.1.Slang2026.vs.column-major.preserve-params.no-mangle.no-hlsl-pack-constant-buffer-elements.line-directives-none.direct-source-v1";
    public const string ComputeFrontendIdentity = "Slang.Native.2026.14.1.Slang2026.cs.column-major.preserve-params.no-mangle.no-hlsl-pack-constant-buffer-elements.line-directives-none.direct-source-v1";
    public const string VulkanPixelIdentity = "Slang.Native.2026.14.1.Slang2026.ps.spirv-1.3.column-major.preserve-params.no-mangle.dx-layout.bindings-t32-s64-u96.opt3.combined-primary-sampler-v1.native-register-bindings-v1.reflected-descriptors-v1.direct-source-v6";
    public const string VulkanVertexIdentity = "Slang.Native.2026.14.1.Slang2026.vs.spirv-1.3.column-major.preserve-params.no-mangle.dx-layout.bindings-b0-t32-s64-u96.opt3.direct-source-v1";

    // The native payload is published alongside Hlsx.Slang.dll. In an embedded
    // CLR host the process/application base need not be that directory.
    public static string RuntimeDirectory
    {
        get
        {
            string? assemblyDirectory = Path.GetDirectoryName(typeof(SlangNativeToolchain).Assembly.Location);
            return GetRuntimeDirectory(string.IsNullOrEmpty(assemblyDirectory) ? AppContext.BaseDirectory : assemblyDirectory);
        }
    }

    static string GetRuntimeDirectory(string baseDirectory) => Path.Combine(baseDirectory, "Toolchains", "Slang", "runtime");

    static IEnumerable<string> GetBundledRuntimeDirectories()
    {
        string runtimeDirectory = RuntimeDirectory;
        yield return runtimeDirectory;
        string applicationDirectory = GetRuntimeDirectory(AppContext.BaseDirectory);
        if(!string.Equals(runtimeDirectory, applicationDirectory, RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            yield return applicationDirectory;
    }

    public static string MissingRuntimeMessage =>
        $"Native Slang {PinnedVersion} runtime is unavailable. " +
        $"Expected the platform Slang native library in {string.Join(" or ", GetBundledRuntimeDirectories())}, " +
        $"or set {EnvironmentVariable} to the matching slangc executable.";

    static string? FindConfiguredCompilerPath()
    {
        string? configured = Environment.GetEnvironmentVariable(EnvironmentVariable);
        return !string.IsNullOrWhiteSpace(configured) && File.Exists(configured)
            ? Path.GetFullPath(configured)
            : null;
    }

    public static string? FindCompilerPath()
    {
        string? configured = FindConfiguredCompilerPath();
        if(configured is not null)
            return configured;

        string name = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "slangc.exe" : "slangc";
        foreach(string directory in GetBundledRuntimeDirectories())
        {
            string bundled = Path.Combine(directory, name);
            if(File.Exists(bundled))
                return Path.GetFullPath(bundled);
        }

        return null;
    }

    // DXC is required only for DXIL; hosts can supply it separately.
    public static string? FindDxcDirectory(string slangLibraryPath)
    {
        if(slangLibraryPath is null)
            throw new ArgumentNullException(nameof(slangLibraryPath));
        if(string.IsNullOrWhiteSpace(slangLibraryPath))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(slangLibraryPath));
        string? configured = Environment.GetEnvironmentVariable(DxcDirectoryEnvironmentVariable);
        string? directory = string.IsNullOrWhiteSpace(configured) ? Path.GetDirectoryName(Path.GetFullPath(slangLibraryPath)) : Path.GetFullPath(configured);
        if(directory is null)
            return null;
        // Current DXC builds validate internally.
        string compiler;
        if(RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            compiler = "dxcompiler.dll";
        else if(RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            compiler = "libdxcompiler.so";
        else
            return null;
        if(RuntimeInformation.IsOSPlatform(OSPlatform.Linux) && string.IsNullOrWhiteSpace(configured))
        {
            string libraryDirectory = Path.Combine(directory, "lib");
            if(File.Exists(Path.Combine(libraryDirectory, compiler)))
                return libraryDirectory;
        }
        return File.Exists(Path.Combine(directory, compiler)) ? directory : null;
    }

    public static string? FindNativeLibraryPath()
    {
        // Keep an explicit compiler override first, but do not require slangc
        // to be present when using a bundled native library directly.
        string? configured = FindConfiguredCompilerPath();
        IEnumerable<string> directories = GetBundledRuntimeDirectories();
        if(configured is not null && Path.GetDirectoryName(configured) is string configuredDirectory)
            directories = directories.Prepend(configuredDirectory);

        string[] names = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? ["slang.dll", "slang-compiler.dll"]
            : ["libslang.so", "libslang-compiler.so", $"libslang-compiler.so.{PinnedVersion}", $"libslang-compiler.so.0.{PinnedVersion}"];
        foreach(string directory in directories.Distinct(RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal))
        {
            foreach(string name in names)
            {
                string candidate = Path.Combine(directory, name);
                if(File.Exists(candidate))
                    return Path.GetFullPath(candidate);
            }
        }
        return null;
    }
}
