using System.Runtime.InteropServices;
using System.Text;

namespace Hlsx.Slang;

internal static class D3dCompiler
{
    const int ReleaseSlot = 2;
    const int BufferPointerSlot = 3;
    const int BufferSizeSlot = 4;

    internal static byte[] Compile(string source, string entryPoint, string profile, int flags)
    {
        byte[] sourceBytes = Encoding.UTF8.GetBytes(source);
        nint code = 0, diagnostics = 0;
        try
        {
            int result = D3DCompile(sourceBytes, (nuint)sourceBytes.Length, 0, 0, 0, entryPoint, profile, unchecked((uint)flags), 0, out code, out diagnostics);
            if(result < 0)
            {
                string message = Encoding.UTF8.GetString(ReadBlob(diagnostics)).TrimEnd('\0');
                throw new InvalidOperationException($"D3DCompile failed (HRESULT 0x{unchecked((uint)result):X8}).{Environment.NewLine}{message}");
            }
            byte[] bytes = ReadBlob(code);
            if(bytes.Length == 0)
                throw new InvalidOperationException("D3DCompile returned no bytecode.");
            return bytes;
        }
        finally
        {
            try { Release(diagnostics); }
            finally { Release(code); }
        }
    }

    static byte[] ReadBlob(nint blob)
    {
        if(blob == 0)
            return [];
        nuint size = Method<GetBufferSize>(blob, BufferSizeSlot)(blob);
        if(size == 0)
            return [];
        nint pointer = Method<GetBufferPointer>(blob, BufferPointerSlot)(blob);
        if(pointer == 0 || size > int.MaxValue)
            throw new InvalidOperationException("D3DCompiler returned an invalid blob.");
        byte[] bytes = new byte[checked((int)size)];
        Marshal.Copy(pointer, bytes, 0, bytes.Length);
        return bytes;
    }

    static T Method<T>(nint instance, int slot) where T : Delegate => Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), slot * IntPtr.Size));

    static void Release(nint instance)
    {
        if(instance != 0)
            Method<ReleaseBlob>(instance, ReleaseSlot)(instance);
    }

    [DllImport("d3dcompiler_47.dll", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern int D3DCompile([In] byte[] source, nuint sourceSize, nint sourceName, nint defines, nint include, [MarshalAs(UnmanagedType.LPStr)] string entryPoint, [MarshalAs(UnmanagedType.LPStr)] string target, uint flags1, uint flags2, out nint code, out nint diagnostics);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate uint ReleaseBlob(nint instance);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate nint GetBufferPointer(nint instance);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate nuint GetBufferSize(nint instance);
}
