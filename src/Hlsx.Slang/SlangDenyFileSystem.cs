using System.Runtime.InteropServices;

namespace ShaderUI.Core.Compilation.Slang;

// Slang's ISlangFileSystem (ISlangUnknown + ISlangCastable + loadFile).
// An immortal process-local object: native sessions may retain it, but it
// has no files, handles or managed object lifetime to release.
internal static class SlangDenyFileSystem
{
    static readonly Guid Unknown = new("00000000-0000-0000-c000-000000000046");
    static readonly Guid Castable = new("87ede0e1-4852-44b0-8bf2-cb31874de239");
    static readonly Guid FileSystem = new("003a09fc-3a4d-4ba0-ad60-1fd863a915ab");

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int Query(nint self, ref Guid id, out nint value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate uint Reference(nint self);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate nint Cast(nint self, ref Guid id);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int Load(nint self, nint path, out nint blob);

    static readonly Query QueryCallback = QueryInterface;
    static readonly Reference ReferenceCallback = _ => 1;
    static readonly Cast CastCallback = CastAs;
    static readonly Load LoadCallback = RejectFile;
    internal static readonly nint Instance = Create();

    static nint Create()
    {
        nint vtable = Marshal.AllocHGlobal(5 * IntPtr.Size);
        Marshal.WriteIntPtr(vtable, 0, Marshal.GetFunctionPointerForDelegate(QueryCallback));
        Marshal.WriteIntPtr(vtable, IntPtr.Size, Marshal.GetFunctionPointerForDelegate(ReferenceCallback));
        Marshal.WriteIntPtr(vtable, 2 * IntPtr.Size, Marshal.GetFunctionPointerForDelegate(ReferenceCallback));
        Marshal.WriteIntPtr(vtable, 3 * IntPtr.Size, Marshal.GetFunctionPointerForDelegate(CastCallback));
        Marshal.WriteIntPtr(vtable, 4 * IntPtr.Size, Marshal.GetFunctionPointerForDelegate(LoadCallback));
        nint instance = Marshal.AllocHGlobal(IntPtr.Size);
        Marshal.WriteIntPtr(instance, vtable);
        return instance;
    }

    static nint CastAs(nint self, ref Guid id) => id == Unknown || id == Castable || id == FileSystem ? self : IntPtr.Zero;

    static int QueryInterface(nint self, ref Guid id, out nint value)
    {
        value = CastAs(self, ref id);
        return value != IntPtr.Zero ? 0 : unchecked((int)0x80004002);
    }

    static int RejectFile(nint self, nint path, out nint blob)
    {
        blob = IntPtr.Zero;
        return unchecked((int)0x80004005);
    }
}
