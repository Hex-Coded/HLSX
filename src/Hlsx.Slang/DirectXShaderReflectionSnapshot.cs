using System.Runtime.InteropServices;

namespace Hlsx.Slang;

// ID3D11ShaderReflection and ID3D12ShaderReflection share these method positions
// and descriptor layouts, except for the additional Space and RangeId in D3D12 bindings.
// Child reflection interfaces are borrowed (not IUnknown); they live until the root is released.
internal sealed class DirectXShaderReflectionSnapshot(nint root, bool dxil)
{
    const int ShaderDescSlot = 3, BufferByIndexSlot = 4, ResourceDescSlot = 6,
        InputDescSlot = 7, OutputDescSlot = 8;
    const int ChildDescSlot = 0, ChildByIndexSlot = 1, VariableTypeSlot = 1, MemberNameSlot = 3;
    const int MaximumTypeDepth = 64;

    internal DirectXShaderReflection Read()
    {
        ShaderDesc shader = ReadDesc<ShaderDesc>(root, ShaderDescSlot);
        DirectXResourceReflection resources = ReadResources(shader);
        var inputs = ReadList(shader.InputParameters, i => ReadSignature(InputDescSlot, i));
        var outputs = ReadList(shader.OutputParameters, i => ReadSignature(OutputDescSlot, i));
        return new(shader.Version, resources.Resources, resources.Buffers, inputs, outputs) { InstructionCount = resources.InstructionCount };
    }

    internal DirectXResourceReflection ReadResources() => ReadResources(ReadDesc<ShaderDesc>(root, ShaderDescSlot));

    internal DirectXResourceReflection ReadResources(bool captureDefaultValues) => ReadResources(ReadDesc<ShaderDesc>(root, ShaderDescSlot), captureDefaultValues);

    DirectXResourceReflection ReadResources(ShaderDesc shader, bool captureDefaultValues = false) => new(shader.InstructionCount, ReadList(shader.BoundResources, i => ReadResource(i)), ReadList(shader.ConstantBuffers, i => ReadBuffer(Method<IndexedPointer>(root, BufferByIndexSlot)(root, i), captureDefaultValues)));

    DirectXResourceBinding ReadResource(uint index)
    {
        BindingDesc value = ReadIndexedDesc<BindingDesc>(root, ResourceDescSlot, index);
        return new(Text(value.Name), (DirectXResourceKind)value.Type, value.BindPoint, value.BindCount, dxil ? value.Space : null, dxil ? value.RangeId : null, value.Flags, value.ReturnType, value.Dimension, value.SampleCount);
    }

    DirectXSignatureParameter ReadSignature(int slot, uint index)
    {
        SignatureDesc value = ReadIndexedDesc<SignatureDesc>(root, slot, index);
        return new(Text(value.SemanticName), value.SemanticIndex, value.Register, value.SystemValueType, value.ComponentType, value.Mask, value.ReadWriteMask, value.Stream, value.MinPrecision);
    }

    static DirectXBufferLayout ReadBuffer(nint buffer, bool captureDefaultValues)
    {
        BufferDesc value = ReadDesc<BufferDesc>(buffer, ChildDescSlot);
        return new(Text(value.Name), value.Type, value.Size, value.Flags, ReadList(value.Variables, i => ReadVariable(Method<IndexedPointer>(buffer, ChildByIndexSlot)(buffer, i), captureDefaultValues)));
    }

    static DirectXVariableLayout ReadVariable(nint variable, bool captureDefaultValues)
    {
        VariableDesc value = ReadDesc<VariableDesc>(variable, ChildDescSlot);
        nint type = Method<Pointer>(variable, VariableTypeSlot)(variable);
        var layout = new DirectXVariableLayout(Text(value.Name), value.StartOffset, value.Size, value.Flags, ReadType(type, 0));
        if(!captureDefaultValues || value.DefaultValue == 0 || value.Size == 0)
            return layout;
        byte[] defaultValue = new byte[checked((int)value.Size)];
        Marshal.Copy(value.DefaultValue, defaultValue, 0, defaultValue.Length);
        return layout with { DefaultValue = defaultValue };
    }

    static DirectXTypeLayout ReadType(nint type, int depth)
    {
        if(depth >= MaximumTypeDepth)
            throw new InvalidOperationException("DirectX reflection type nesting exceeds the supported depth.");
        TypeDesc value = ReadDesc<TypeDesc>(type, ChildDescSlot);
        var members = ReadList(value.Members, i => new DirectXTypeMember(Text(Method<IndexedPointer>(type, MemberNameSlot)(type, i)), ReadType(Method<IndexedPointer>(type, ChildByIndexSlot)(type, i), depth + 1)));
        return new(Text(value.Name), (DirectXVariableClass)value.Class, value.Type, value.Rows, value.Columns, value.Elements, value.Offset, members);
    }

    static IReadOnlyList<X> ReadList<X>(uint count, Func<uint, X> read)
    {
        X[] result = new X[checked((int)count)];
        for(uint i = 0; i < count; i++)
            result[i] = read(i);
        return Array.AsReadOnly(result);
    }

    static string? Text(nint address) => address == 0 ? null : Marshal.PtrToStringUTF8(address);
    static T Method<T>(nint instance, int slot) where T : Delegate => DirectXReflectionReader.Method<T>(instance, slot);

    static X ReadDesc<X>(nint instance, int slot) where X : struct => ReadNative<X>(address => Method<Descriptor>(instance, slot)(instance, address));
    static X ReadIndexedDesc<X>(nint instance, int slot, uint index) where X : struct => ReadNative<X>(address => Method<IndexedDescriptor>(instance, slot)(instance, index, address));

    static X ReadNative<X>(Func<nint, int> read) where X : struct
    {
        nint storage = Marshal.AllocHGlobal(Marshal.SizeOf<X>());
        try
        {
            // Zero the D3D12-only tail when invoking the shorter D3D11 binding descriptor.
            Marshal.StructureToPtr(default(X), storage, false);
            DirectXReflectionReader.Check(read(storage), typeof(X).Name);
            return Marshal.PtrToStructure<X>(storage);
        }
        finally { Marshal.FreeHGlobal(storage); }
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate int Descriptor(nint instance, nint result);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate int IndexedDescriptor(nint instance, uint index, nint result);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate nint IndexedPointer(nint instance, uint index);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate nint Pointer(nint instance);

    // Native layouts are from d3d11shader.h/d3d12shader.h. All enum fields use 32-bit storage.
    // The complete shader descriptor is allocated, even though only its prefix is consumed.
    [StructLayout(LayoutKind.Sequential)]
    struct ShaderDesc
    {
        public uint Version;
        public nint Creator;
        public uint Flags, ConstantBuffers, BoundResources, InputParameters, OutputParameters;
        public uint InstructionCount, TempRegisterCount, TempArrayCount, DefCount, DclCount;
        public uint TextureNormalInstructions, TextureLoadInstructions, TextureCompInstructions, TextureBiasInstructions, TextureGradientInstructions;
        public uint FloatInstructionCount, IntInstructionCount, UintInstructionCount, StaticFlowControlCount, DynamicFlowControlCount;
        public uint MacroInstructionCount, ArrayInstructionCount, CutInstructionCount, EmitInstructionCount;
        public uint GSOutputTopology, GSMaxOutputVertexCount, InputPrimitive, PatchConstantParameters, GSInstanceCount, ControlPoints;
        public uint HSOutputPrimitive, HSPartitioning, TessellatorDomain, BarrierInstructions, InterlockedInstructions, TextureStoreInstructions;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct BindingDesc
    {
        public nint Name;
        public uint Type, BindPoint, BindCount, Flags, ReturnType, Dimension, SampleCount, Space, RangeId;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct SignatureDesc
    {
        public nint SemanticName;
        public uint SemanticIndex, Register, SystemValueType, ComponentType;
        public byte Mask, ReadWriteMask;
        public uint Stream, MinPrecision;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct BufferDesc { public nint Name; public uint Type, Variables, Size, Flags; }
    [StructLayout(LayoutKind.Sequential)]
    struct VariableDesc
    {
        public nint Name;
        public uint StartOffset, Size, Flags;
        public nint DefaultValue;
        public uint StartTexture, TextureSize, StartSampler, SamplerSize;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct TypeDesc
    {
        public uint Class, Type, Rows, Columns, Elements, Members, Offset;
        public nint Name;
    }
}
