using System.Runtime.InteropServices;
using ShaderUI.Core.Compilation.Slang;

namespace Hlsx.Slang;

/// <summary>Reads the native reflection metadata embedded in an emitted shader container, without compiling again.
/// The DXC path uses the same configured compiler as Slang; no GPU device or COM apartment is needed.</summary>
public static class DirectXReflectionReader
{
    static readonly Guid D3d11ReflectionId = new("8d536ca1-0cca-4956-a837-786963755584");
    static readonly Guid D3d12ReflectionId = new("5a58797d-a72c-478d-8ba2-efc6b0efe88e");
    static readonly Guid DxcUtilsClassId = new("6245d6af-66e0-48fd-80b4-4d271796748c");
    static readonly Guid DxcUtilsId = new("4605c4cb-2019-492a-ada4-65f20bb7d67f");
    // IDxcUtils::CreateReflection follows ten utility methods after IUnknown.
    const int CreateReflectionSlot = 13;
    const int ReleaseSlot = 2;

    public static DirectXShaderReflection ReadDxbc(byte[] code) => ReadDxbc(code, static snapshot => snapshot.Read());

    /// <summary>Reads only resource and buffer layouts, retaining the native instruction count.</summary>
    public static DirectXResourceReflection ReadDxbcResources(byte[] code) => ReadDxbc(code, static snapshot => snapshot.ReadResources());

    /// <summary>Optionally copies embedded variable default bytes before releasing the native reflection interface.</summary>
    public static DirectXResourceReflection ReadDxbcResources(byte[] code, bool captureDefaultValues) => ReadDxbc(code, snapshot => snapshot.ReadResources(captureDefaultValues));

    static X ReadDxbc<X>(byte[] code, Func<DirectXShaderReflectionSnapshot, X> read)
    {
        ArgumentNullException.ThrowIfNull(code);
        if(!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("DXBC reflection requires the Windows D3DCompiler runtime.");
        GCHandle pinned = GCHandle.Alloc(code, GCHandleType.Pinned);
        nint reflection = 0;
        try
        {
            Guid iid = D3d11ReflectionId;
            Check(D3DReflect(pinned.AddrOfPinnedObject(), (nuint)code.Length, ref iid, out reflection), "D3DReflect");
            return read(new DirectXShaderReflectionSnapshot(reflection, false));
        }
        finally
        {
            try { Release(reflection); }
            finally { pinned.Free(); }
        }
    }

    public static DirectXShaderReflection ReadDxil(byte[] code, string slangLibraryPath)
    {
        ArgumentNullException.ThrowIfNull(code);
        SlangDxilContainer.Validate(code);
        string directory = SlangNativeToolchain.FindDxcDirectory(slangLibraryPath) ?? throw new InvalidOperationException("DXIL reflection requires the configured DXC runtime.");
        string path = Path.Combine(directory, OperatingSystem.IsWindows() ? "dxcompiler.dll" : "libdxcompiler.so");
        nint library = OperatingSystem.IsWindows()
            ? SlangNativeApi.LoadLibraryExW(path, 0, SlangNativeApi.LoadLibrarySearchDllLoadDir | SlangNativeApi.LoadLibrarySearchDefaultDirs)
            : NativeLibrary.Load(path);
        if(library == 0)
            throw new InvalidOperationException($"Could not load DXC for reflection: '{path}'.");
        nint utils = 0, reflection = 0;
        GCHandle pinned = default;
        try
        {
            var create = Marshal.GetDelegateForFunctionPointer<CreateInstance>(NativeLibrary.GetExport(library, "DxcCreateInstance"));
            Guid clsid = DxcUtilsClassId, iid = DxcUtilsId;
            Check(create(ref clsid, ref iid, out utils), "DxcCreateInstance(IDxcUtils)");
            pinned = GCHandle.Alloc(code, GCHandleType.Pinned);
            DxcBuffer buffer = new() { Data = pinned.AddrOfPinnedObject(), Size = (nuint)code.Length, Encoding = 0 };
            iid = D3d12ReflectionId;
            Check(Method<CreateReflection>(utils, CreateReflectionSlot)(utils, ref buffer, ref iid, out reflection), "IDxcUtils.CreateReflection");
            return new DirectXShaderReflectionSnapshot(reflection, true).Read();
        }
        finally
        {
            try { Release(reflection); }
            finally
            {
                try { Release(utils); }
                finally
                {
                    if(pinned.IsAllocated)
                        pinned.Free();
                    NativeLibrary.Free(library);
                }
            }
        }
    }

    internal static T Method<T>(nint instance, int slot) where T : Delegate
    {
        if(instance == 0)
            throw new InvalidOperationException("DirectX reflection returned a null interface.");
        nint table = Marshal.ReadIntPtr(instance);
        return Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(table, slot * IntPtr.Size));
    }

    internal static void Check(int result, string operation)
    {
        if(result < 0)
            throw new InvalidOperationException($"{operation} failed (HRESULT 0x{unchecked((uint)result):X8}).");
    }

    static void Release(nint instance)
    {
        if(instance != 0)
            Method<ReleaseInterface>(instance, ReleaseSlot)(instance);
    }

    [DllImport("d3dcompiler_47.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern int D3DReflect(nint code, nuint size, ref Guid iid, out nint reflection);

    [StructLayout(LayoutKind.Sequential)]
    struct DxcBuffer { public nint Data; public nuint Size; public uint Encoding; }
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate int CreateInstance(ref Guid clsid, ref Guid iid, out nint instance);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate int CreateReflection(nint instance, ref DxcBuffer buffer, ref Guid iid, out nint reflection);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate uint ReleaseInterface(nint instance);
}
