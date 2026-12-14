using System.Buffers.Binary;
using Hlsx.Slang;
using Xunit;

namespace Hlsx.Cli.Tests;

public sealed class DxilContainerTests
{
    [Fact]
    public void RejectsLegacyBytecodeAndInvalidContainers()
    {
        byte[] legacy = CreateContainer("SHDR"u8, 4);
        Assert.Throws<InvalidOperationException>(() => SlangDxilContainer.Validate(legacy));
        Assert.Throws<InvalidOperationException>(() => SlangDxilContainer.Validate("DXBC"u8));
        byte[] invalid = CreateContainer("DXIL"u8, 4);
        Assert.Throws<InvalidOperationException>(() => SlangDxilContainer.Validate(invalid));
        byte[] outOfBounds = CreateContainer("DXIL"u8, 4);
        Write(outOfBounds, 32, uint.MaxValue);
        Assert.Throws<InvalidOperationException>(() => SlangDxilContainer.Validate(outOfBounds));
    }

    [Fact]
    public void RecognizesDxilProgramStructureAndChecksBitcodeBounds()
    {
        byte[] container = CreateContainer("DXIL"u8, 28);
        // A synthetic structural fixture, not executable shader bytecode.
        int programStart = 44;
        "DXIL"u8.CopyTo(container.AsSpan(programStart + 8));
        Write(container, programStart + 16, 16);
        Write(container, programStart + 20, 4);
        Write(container, programStart + 24, 0xDEC04342u);
        SlangDxilContainer.Validate(container);
        Write(container, programStart + 20, uint.MaxValue);
        Assert.Throws<InvalidOperationException>(() => SlangDxilContainer.Validate(container));
    }

    static byte[] CreateContainer(ReadOnlySpan<byte> kind, int size)
    {
        byte[] container = new byte[44 + size];
        "DXBC"u8.CopyTo(container);
        Write(container, 24, (uint)container.Length);
        Write(container, 28, 1);
        Write(container, 32, 36);
        kind.CopyTo(container.AsSpan(36));
        Write(container, 40, (uint)size);
        return container;
    }

    static void Write(byte[] bytes, int offset, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset, sizeof(uint)), value);
}
