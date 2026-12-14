using System.Buffers.Binary;

namespace Hlsx.Slang;

public static class SlangDxilContainer
{
    // DirectX containers use the DXBC signature for both legacy bytecode
    // and DXIL. A signature alone cannot distinguish the two formats.
    const int ContainerHeaderSize = 32;
    const int ContainerSizeOffset = 24;
    const int PartCountOffset = 28;
    const int PartOffsetSize = sizeof(uint);
    const int PartHeaderSize = 8;
    const int ProgramHeaderSize = 24;
    const int ProgramMagicOffset = 8;
    const int BitcodeOffsetField = 16;
    const int BitcodeSizeField = 20;

    public static void Validate(ReadOnlySpan<byte> code)
    {
        if(code.Length < ContainerHeaderSize || !code[..4].SequenceEqual("DXBC"u8) || ReadUInt32(code, ContainerSizeOffset) != (uint)code.Length)
            throw new InvalidOperationException("Slang returned an invalid DirectX container.");
        uint count = ReadUInt32(code, PartCountOffset);
        if(count > (uint)((code.Length - ContainerHeaderSize) / PartOffsetSize))
            throw new InvalidOperationException("Slang returned an invalid DirectX part table.");
        int tableEnd = ContainerHeaderSize + (int)count * PartOffsetSize;
        bool hasDxil = false;
        for(int i = 0; i < (int)count; i++)
        {
            uint offset = ReadUInt32(code, ContainerHeaderSize + i * PartOffsetSize);
            if(offset < (uint)tableEnd || offset > (uint)(code.Length - PartHeaderSize))
                throw new InvalidOperationException("Slang returned an invalid DirectX part offset.");
            int start = (int)offset;
            uint size = ReadUInt32(code, start + sizeof(uint));
            if(size > (uint)(code.Length - start - PartHeaderSize))
                throw new InvalidOperationException("Slang returned a truncated DirectX part.");
            if(!code.Slice(start, sizeof(uint)).SequenceEqual("DXIL"u8))
                continue;
            ReadOnlySpan<byte> program = code.Slice(start + PartHeaderSize, (int)size);
            if(program.Length < ProgramHeaderSize || !program.Slice(ProgramMagicOffset, sizeof(uint)).SequenceEqual("DXIL"u8))
                throw new InvalidOperationException("Slang returned an invalid DXIL program header.");
            uint bitcodeOffset = ReadUInt32(program, BitcodeOffsetField);
            uint bitcodeSize = ReadUInt32(program, BitcodeSizeField);
            uint available = (uint)(program.Length - ProgramMagicOffset);
            if(bitcodeOffset < ProgramHeaderSize - ProgramMagicOffset || bitcodeOffset > available || bitcodeSize < sizeof(uint) || bitcodeSize > available - bitcodeOffset)
                throw new InvalidOperationException("Slang returned an invalid DXIL bitcode range.");
            if(ReadUInt32(program, ProgramMagicOffset + (int)bitcodeOffset) != 0xDEC04342u) // LLVM bitcode magic: BC C0 DE
                throw new InvalidOperationException("Slang returned invalid LLVM bitcode magic.");
            hasDxil = true;
        }
        if(!hasDxil)
            throw new InvalidOperationException("Slang returned a DirectX container without a DXIL program.");
    }

    static uint ReadUInt32(ReadOnlySpan<byte> bytes, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(offset, sizeof(uint)));
}
