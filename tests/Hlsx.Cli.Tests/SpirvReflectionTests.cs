using System.Buffers.Binary;
using Hlsx.Compiler;
using Hlsx.Language.Compilation.Spirv;
using Xunit;

namespace Hlsx.Cli.Tests;

public sealed class SpirvReflectionTests
{
    // Real captured Slang fragment. The authored b0 became set 0, binding 3.
    const string CapturedFragment = "AwIjBwADAQAAACgAEwAAAAAAAAARAAIAAQAAAA4AAwAAAAAAAQAAAA8ABgAEAAAAAgAAAG1haW4AAAAAEAAAABAAAwACAAAABwAAAAMAAwALAAAAAQAAAAUADQAFAAAAU0xBTkdfUGFyYW1ldGVyR3JvdXBfU2hhZGVyUGFyYW1zX3N0ZDE0MAAAAAAGAAUABQAAAAAAAAB0aW50AAAAAAUABgAJAAAAU2hhZGVyUGFyYW1zAAAAAAUACAAQAAAAZW50cnlQb2ludFBhcmFtX21haW4AAAAABQAEAAIAAABtYWluAAAAAEcAAwAFAAAAAgAAAEgABQAFAAAAAAAAACMAAAAAAAAARwAEAAkAAAAhAAAAAwAAAEcABAAJAAAAIgAAAAAAAABHAAQAEAAAAB4AAAAAAAAAEwACAAEAAAAhAAMAAwAAAAEAAAAWAAMABgAAACAAAAAXAAQABwAAAAYAAAAEAAAAHgADAAUAAAAHAAAAIAAEAAgAAAACAAAABQAAABUABAAKAAAAIAAAAAEAAAArAAQACgAAAAsAAAAAAAAAIAAEAAwAAAACAAAABwAAACAABAAPAAAAAwAAAAcAAAA7AAQACAAAAAkAAAACAAAAOwAEAA8AAAAQAAAAAwAAADYABQABAAAAAgAAAAAAAAADAAAA+AACAAQAAABBAAUADAAAAA0AAAAJAAAACwAAAD0ABAAHAAAADgAAAA0AAAA+AAMAEAAAAA4AAAD9AAEAOAABAA==";

    [Fact]
    public void JointModuleReflectionRetainsDescriptorAndInterfaceMetadata()
    {
        byte[] binary = Convert.FromBase64String(CapturedFragment);
        HlsxSpirvModuleReflection module = HlsxSpirvReflection.ReadModule(binary);
        HlsxSpirvResource descriptor = Assert.Single(module.Resources);
        Assert.Equal(3u, descriptor.Binding);
        Assert.Equal<ulong?>(16, descriptor.BufferLayout!.OccupiedByteCount);
        HlsxSpirvEntryPointInterface entry = Assert.Single(module.EntryPoints);
        Assert.Equal("main", entry.Name);
        Assert.Single(entry.Outputs);
    }

    [Fact]
    public void VariableInventoryRetainsMissingBindingsAndNonDescriptorStorage()
    {
        byte[] binary = Module(
            Instruction(27, 7, 6),
            Instruction(32, 8, 0, 7),
            Instruction(59, 8, 3, 0),
            Instruction(71, 3, 33, 32),
            Instruction(71, 3, 34, 0),
            Instruction(59, 8, 4, 0),
            Instruction(32, 9, 9, 6),
            Instruction(59, 9, 5, 9));
        var variables = HlsxSpirvReflection.ReadVariableBindings(binary);
        var bound = Assert.Single(variables.Where(variable => variable.Id == 3));
        Assert.Equal(HlsxSpirvResourceKind.CombinedImageSampler, bound.Kind);
        Assert.Equal<uint?>(32, bound.Binding);
        Assert.Equal<uint?>(0, bound.DescriptorSet);
        var unbound = Assert.Single(variables.Where(variable => variable.Id == 4));
        Assert.Null(unbound.Binding);
        Assert.Null(unbound.DescriptorSet);
        Assert.Equal(HlsxSpirvStorageClass.UniformConstant, unbound.StorageClass);
        Assert.Equal(HlsxSpirvStorageClass.PushConstant, Assert.Single(variables.Where(variable => variable.Id == 5)).StorageClass);
    }

    [Fact]
    public void ResourceReflectionCountsInstructionsWithoutSecondScan()
    {
        byte[] binary = Convert.FromBase64String(CapturedFragment);
        var resources = HlsxSpirvReflection.ReadResourceLayouts(binary, out int instructions);
        var module = HlsxSpirvReflection.ReadModule(binary);
        Assert.True(instructions > 0);
        Assert.Equal(module.InstructionCount, instructions);
        Assert.Equal(module.Resources.Select(resource => resource.Binding), resources.Select(resource => resource.Binding));
    }

    [Fact]
    public void PushConstantsHaveRecursiveLayoutButNoDescriptorBinding()
    {
        byte[] binary = Module(
            Instruction(22, 1, 32),
            Instruction(23, 2, 1, 4),
            Instruction(30, 3, 2, 2),
            Instruction(71, 3, 2), // Block
            Instruction(72, 3, 0, 35, 16),
            Instruction(72, 3, 1, 35, 32),
            Instruction(32, 4, 9, 3), // PushConstant storage class
            Instruction(59, 4, 5, 9));
        var reflected = HlsxSpirvReflection.ReadModule(binary);
        Assert.Empty(reflected.Resources);
        Assert.Empty(HlsxSpirvReflection.ReadResourceLayouts(binary));
        var constants = Assert.Single(reflected.PushConstants);
        Assert.Equal(5u, constants.Id);
        Assert.Equal(HlsxSpirvTypeKind.Structure, constants.Layout.Kind);
        Assert.Equal(new uint?[] { 16, 32 }, constants.Layout.Members.Select(member => member.Offset));
        Assert.Equal<ulong?>(48, constants.Layout.OccupiedByteCount);
    }

    [Fact]
    public void StorageBufferMemberAccessAndRuntimeArrayRemainExplicit()
    {
        byte[] binary = Module(
            Instruction(21, 1, 32, 0),
            Instruction(29, 2, 1),
            Instruction(71, 2, 6, 4),
            Instruction(30, 3, 1, 2),
            Instruction(71, 3, 2),
            Instruction(72, 3, 0, 35, 0),
            Instruction(72, 3, 0, 24), // NonWritable
            Instruction(72, 3, 1, 35, 4),
            Instruction(72, 3, 1, 25), // NonReadable
            Instruction(32, 4, 12, 3),
            Instruction(59, 4, 5, 12),
            Instruction(71, 5, 33, 7),
            Instruction(71, 5, 34, 2));
        var resource = Assert.Single(HlsxSpirvReflection.ReadModule(binary).Resources);
        Assert.Equal(HlsxSpirvResourceKind.StorageBuffer, resource.Kind);
        Assert.False(resource.NonWritable);
        Assert.False(resource.NonReadable);
        Assert.True(resource.Members[0].NonWritable);
        Assert.False(resource.Members[0].NonReadable);
        Assert.True(resource.Members[1].NonReadable);
        Assert.False(resource.Members[1].NonWritable);
        var tail = resource.Members[1].TypeLayout!;
        Assert.Equal(HlsxSpirvTypeKind.RuntimeArray, tail.Kind);
        Assert.Equal<uint?>(4, tail.Stride);
        Assert.Null(resource.BufferLayout!.OccupiedByteCount);
    }

    [Fact]
    public void ImageReflectionPreservesActualImageOperandsAndExplicitAccessDecorations()
    {
        byte[] binary = Module(
            Instruction(22, 1, 32),
            Instruction(25, 2, 1, 1, 0, 1, 0, 2, 1), // storage image, 2D array
            Instruction(32, 3, 0, 2),
            Instruction(59, 3, 4, 0),
            Instruction(71, 4, 33, 7),
            Instruction(71, 4, 34, 2),
            Instruction(71, 4, 25)); // NonReadable
        HlsxSpirvResource resource = Assert.Single(HlsxSpirvReflection.ReadModule(binary).Resources);
        Assert.Equal(HlsxSpirvResourceKind.StorageImage, resource.Kind);
        HlsxSpirvImageLayout image = Assert.IsType<HlsxSpirvImageLayout>(resource.ImageLayout);
        Assert.Equal(1u, image.Dimension);
        Assert.True(image.Arrayed);
        Assert.False(image.Multisampled);
        Assert.Equal(2u, image.Sampled);
        Assert.Equal(1u, image.Format);
        Assert.Equal<uint?>(32, image.SampledType.BitWidth);
        Assert.True(resource.NonReadable);
        Assert.False(resource.NonWritable);
        Assert.Null(Assert.Single(HlsxSpirvReflection.ReadResources(binary)).ImageLayout);
    }

    [Fact]
    public void CapturedFragmentReportsNativeBindingAndMemberOffset()
    {
        HlsxSpirvResource resource = Assert.Single(HlsxSpirvReflection.ReadResources(Convert.FromBase64String(CapturedFragment)));
        Assert.Equal(9u, resource.Id);
        Assert.Equal("ShaderParams", resource.Name);
        Assert.Equal("SLANG_ParameterGroup_ShaderParams_std140", resource.TypeName);
        Assert.Equal(HlsxSpirvResourceKind.UniformBuffer, resource.Kind);
        Assert.Equal<uint?>(0u, resource.DescriptorSet);
        Assert.Equal(3u, resource.Binding);
        Assert.False(resource.IsDescriptorArray);
        HlsxSpirvBufferMember member = Assert.Single(resource.Members);
        Assert.Equal(0u, member.Index);
        Assert.Equal("tint", member.Name);
        Assert.Equal<uint?>(0u, member.Offset);
        Assert.Null(member.MatrixStride);
        Assert.Null(member.MatrixMajor);
        Assert.Null(member.ArrayStride);
    }

    [Fact]
    public void CapturedBufferLayoutReportsFloatVectorAndOccupiedBytes()
    {
        byte[] binary = Convert.FromBase64String(CapturedFragment);
        HlsxSpirvResource basic = Assert.Single(HlsxSpirvReflection.ReadResources(binary));
        Assert.Null(basic.BufferLayout);
        Assert.Null(basic.DescriptorArrayDimensions);
        Assert.Null(Assert.Single(basic.Members).TypeLayout);
        HlsxSpirvResource detailed = Assert.Single(HlsxSpirvReflection.ReadResourceLayouts(binary));
        HlsxSpirvTypeLayout block = Assert.IsType<HlsxSpirvTypeLayout>(detailed.BufferLayout);
        Assert.Equal(HlsxSpirvTypeKind.Structure, block.Kind);
        Assert.Equal<ulong?>(16, block.OccupiedByteCount);
        HlsxSpirvTypeLayout vector = Assert.IsType<HlsxSpirvTypeLayout>(Assert.Single(block.Members).TypeLayout);
        Assert.Equal(HlsxSpirvTypeKind.Vector, vector.Kind);
        Assert.Equal<ulong?>(4, vector.ElementCount);
        Assert.Equal(HlsxSpirvTypeKind.FloatingPoint, vector.ElementType!.Kind);
        Assert.Equal<uint?>(32, vector.ElementType.BitWidth);
        Assert.Empty(detailed.DescriptorArrayDimensions!);
    }

    [Fact]
    public void RecursiveLayoutsKeepMatrixOrientationAndNestedArrayStrides()
    {
        byte[] binary = Module(
            Instruction(22, 1, 32), // float
            Instruction(23, 2, 1, 2), // two rows
            Instruction(24, 3, 2, 3), // three columns
            Instruction(21, 4, 32, 0), // uint
            Instruction(43, 4, 5, 2), // array length two
            Instruction(28, 6, 3, 5), // array of matrices
            Instruction(71, 6, 6, 48), // array stride 48
            Instruction(30, 7, 6, 3), // nested struct with two orientations of same matrix type
            Instruction(72, 7, 0, 35, 0),
            Instruction(72, 7, 0, 7, 16),
            Instruction(72, 7, 0, 4), // row major array
            Instruction(72, 7, 1, 35, 96),
            Instruction(72, 7, 1, 7, 16),
            Instruction(72, 7, 1, 5), // column major
            Instruction(28, 8, 7, 5), // array of structures
            Instruction(71, 8, 6, 144),
            Instruction(30, 9, 8), // root block
            Instruction(71, 9, 2),
            Instruction(72, 9, 0, 35, 16),
            Instruction(32, 10, 2, 9),
            Instruction(59, 10, 11, 2),
            Instruction(71, 11, 33, 3));
        HlsxSpirvResource buffer = Assert.Single(HlsxSpirvReflection.ReadResourceLayouts(binary));
        HlsxSpirvTypeLayout outer = buffer.Members[0].TypeLayout!;
        Assert.Equal(HlsxSpirvTypeKind.Array, outer.Kind);
        Assert.Equal<ulong?>(2, outer.ElementCount);
        Assert.Equal<uint?>(144, outer.Stride);
        HlsxSpirvTypeLayout nested = outer.ElementType!;
        HlsxSpirvTypeLayout matrixArray = nested.Members[0].TypeLayout!;
        HlsxSpirvTypeLayout rowMatrix = matrixArray.ElementType!;
        HlsxSpirvTypeLayout columnMatrix = nested.Members[1].TypeLayout!;
        Assert.Equal(rowMatrix.TypeId, columnMatrix.TypeId);
        Assert.Equal<HlsxSpirvMatrixMajor?>(HlsxSpirvMatrixMajor.Row, rowMatrix.MatrixMajor);
        Assert.Equal<HlsxSpirvMatrixMajor?>(HlsxSpirvMatrixMajor.Column, columnMatrix.MatrixMajor);
        Assert.Equal<ulong?>(3, rowMatrix.ElementCount);
        Assert.Equal<ulong?>(2, rowMatrix.ElementType!.ElementCount);
        Assert.Equal<ulong?>(28, rowMatrix.OccupiedByteCount);
        Assert.Equal<ulong?>(40, columnMatrix.OccupiedByteCount);
        Assert.Equal<ulong?>(76, matrixArray.OccupiedByteCount);
        Assert.Equal<ulong?>(136, nested.OccupiedByteCount);
        Assert.Equal<ulong?>(280, outer.OccupiedByteCount);
        Assert.Equal<ulong?>(296, buffer.BufferLayout!.OccupiedByteCount);
    }

    [Fact]
    public void UnknownArrayLengthsAndRuntimeTailsAreNotReportedAsFixedSizes()
    {
        byte[] binary = Module(
            Instruction(21, 1, 32, 0),
            Instruction(43, 1, 2, 4), // literal length
            Instruction(50, 1, 3, 8), // specialization constant, not a fixed length
            Instruction(29, 4, 1),
            Instruction(71, 4, 6, 4),
            Instruction(30, 5, 1, 4),
            Instruction(71, 5, 2),
            Instruction(72, 5, 0, 35, 0),
            Instruction(72, 5, 1, 35, 4),
            Instruction(32, 6, 12, 5),
            Instruction(59, 6, 7, 12),
            Instruction(71, 7, 33, 0),
            Instruction(25, 8, 1, 1, 0, 0, 0, 1, 0),
            Instruction(28, 9, 8, 3),
            Instruction(28, 10, 9, 2),
            Instruction(32, 11, 0, 10),
            Instruction(59, 11, 12, 0),
            Instruction(71, 12, 33, 1),
            Instruction(29, 13, 8),
            Instruction(32, 14, 0, 13),
            Instruction(59, 14, 15, 0),
            Instruction(71, 15, 33, 2));
        IReadOnlyList<HlsxSpirvResource> resources = HlsxSpirvReflection.ReadResourceLayouts(binary);
        HlsxSpirvResource buffer = resources[0];
        Assert.Equal<ulong?>(4, buffer.Members[0].TypeLayout!.OccupiedByteCount);
        HlsxSpirvTypeLayout tail = buffer.Members[1].TypeLayout!;
        Assert.Equal(HlsxSpirvTypeKind.RuntimeArray, tail.Kind);
        Assert.Equal<uint?>(4, tail.Stride);
        Assert.Null(tail.ElementCount);
        Assert.Null(tail.OccupiedByteCount);
        Assert.Null(buffer.BufferLayout!.OccupiedByteCount);
        Assert.Equal(new[] { new HlsxSpirvArrayDimension(4, false), new HlsxSpirvArrayDimension(null, false) }, resources[1].DescriptorArrayDimensions!.ToArray());
        Assert.Equal(new HlsxSpirvArrayDimension(null, true), Assert.Single(resources[2].DescriptorArrayDimensions!));
    }

    [Fact]
    public void MissingLayoutDecorationsAndRecursiveTypesAreHandledExplicitly()
    {
        byte[] incomplete = Module(
            Instruction(22, 1, 32),
            Instruction(23, 2, 1, 2),
            Instruction(24, 3, 2, 3),
            Instruction(30, 4, 3),
            Instruction(71, 4, 2),
            Instruction(72, 4, 0, 35, 0),
            Instruction(32, 5, 2, 4),
            Instruction(59, 5, 6, 2),
            Instruction(71, 6, 33, 0));
        HlsxSpirvResource resource = Assert.Single(HlsxSpirvReflection.ReadResourceLayouts(incomplete));
        Assert.Equal(HlsxSpirvTypeKind.Matrix, resource.Members[0].TypeLayout!.Kind);
        Assert.Null(resource.BufferLayout!.OccupiedByteCount);
        byte[] cyclic = Module(
            Instruction(30, 1, 1),
            Instruction(71, 1, 2),
            Instruction(72, 1, 0, 35, 0),
            Instruction(32, 2, 2, 1),
            Instruction(59, 2, 3, 2),
            Instruction(71, 3, 33, 0));
        Assert.Throws<InvalidOperationException>(() => HlsxSpirvReflection.ReadResourceLayouts(cyclic));
    }

    [Fact]
    public void DirectDecorationsPreserveDescriptorSetsArraysAndMatrixLayout()
    {
        // Instruction-only fixture for reflection, not an executable module.
        // SPIR-V IDs are intentionally unrelated to member and binding indices.
        byte[] binary = Module(
            Instruction(30, 5, 6, 7), // OpTypeStruct
            Instruction(28, 7, 6, 8), // OpTypeArray
            Instruction(71, 5, 2), // Block
            Instruction(71, 7, 6, 64), // ArrayStride
            Instruction(72, 5, 0, 35, 0), // Offset
            Instruction(72, 5, 0, 7, 16), // MatrixStride
            Instruction(72, 5, 0, 4), // RowMajor
            Instruction(72, 5, 1, 35, 64), // Offset
            Instruction(72, 5, 1, 7, 16), // MatrixStride
            Instruction(72, 5, 1, 5), // ColMajor
            Instruction(32, 10, 2, 5), // Uniform pointer
            Instruction(59, 10, 11, 2), // Uniform variable
            Instruction(71, 11, 33, 9), // Binding
            Instruction(71, 11, 34, 0), // DescriptorSet
            Instruction(25, 12, 6, 1, 0, 0, 0, 1, 0), // Sampled 2D image
            Instruction(28, 13, 12, 8), // Descriptor array
            Instruction(32, 14, 0, 13), // UniformConstant pointer
            Instruction(59, 14, 15, 0), // Image array variable
            Instruction(71, 15, 33, 9), // Same binding, different set
            Instruction(71, 15, 34, 2));
        IReadOnlyList<HlsxSpirvResource> resources = HlsxSpirvReflection.ReadResources(binary);
        Assert.Equal(2, resources.Count);
        HlsxSpirvResource buffer = Assert.Single(resources.Where(resource => resource.Kind == HlsxSpirvResourceKind.UniformBuffer));
        HlsxSpirvResource images = Assert.Single(resources.Where(resource => resource.Kind == HlsxSpirvResourceKind.SampledImage));
        Assert.Equal(buffer.Binding, images.Binding);
        Assert.Equal<uint?>(0u, buffer.DescriptorSet);
        Assert.Equal<uint?>(2u, images.DescriptorSet);
        Assert.Null(buffer.Name);
        Assert.True(images.IsDescriptorArray);
        Assert.Empty(images.Members);
        Assert.Equal(2, buffer.Members.Count);
        Assert.Equal<uint?>(0u, buffer.Members[0].Offset);
        Assert.Equal<uint?>(16u, buffer.Members[0].MatrixStride);
        Assert.Equal<HlsxSpirvMatrixMajor?>(HlsxSpirvMatrixMajor.Row, buffer.Members[0].MatrixMajor);
        Assert.Equal<uint?>(64u, buffer.Members[1].Offset);
        Assert.Equal<uint?>(64u, buffer.Members[1].ArrayStride);
        Assert.Equal<HlsxSpirvMatrixMajor?>(HlsxSpirvMatrixMajor.Column, buffer.Members[1].MatrixMajor);
    }

    [Fact]
    public void StorageResourcesAndCombinedImagesKeepDistinctKinds()
    {
        byte[] binary = Module(
            Instruction(30, 5, 6), // OpTypeStruct
            Instruction(71, 5, 2), // Block
            Instruction(32, 7, 12, 5), // StorageBuffer pointer
            Instruction(59, 7, 8, 12),
            Instruction(71, 8, 33, 0),
            Instruction(25, 9, 6, 1, 0, 0, 0, 2, 0), // Storage image
            Instruction(32, 10, 0, 9),
            Instruction(59, 10, 11, 0),
            Instruction(71, 11, 33, 1),
            Instruction(25, 12, 6, 1, 0, 0, 0, 1, 0), // Sampled image
            Instruction(27, 13, 12), // Combined image sampler
            Instruction(32, 14, 0, 13),
            Instruction(59, 14, 15, 0),
            Instruction(71, 15, 33, 2),
            Instruction(26, 16), // Sampler
            Instruction(32, 17, 0, 16),
            Instruction(59, 17, 18, 0),
            Instruction(71, 18, 33, 3));
        IReadOnlyList<HlsxSpirvResource> resources = HlsxSpirvReflection.ReadResources(binary);
        Assert.Equal(new[] { HlsxSpirvResourceKind.StorageBuffer, HlsxSpirvResourceKind.StorageImage, HlsxSpirvResourceKind.CombinedImageSampler, HlsxSpirvResourceKind.Sampler }, resources.Select(resource => resource.Kind));
        Assert.All(resources, resource => Assert.Null(resource.DescriptorSet));
        Assert.Null(Assert.Single(resources[0].Members).Offset);
    }

    [Fact]
    public void MalformedInstructionsAndUnsupportedDecorationGroupsFailExplicitly()
    {
        Assert.Throws<InvalidOperationException>(() => HlsxSpirvReflection.ReadResources(new byte[20]));
        Assert.Throws<InvalidOperationException>(() => HlsxSpirvReflection.ReadResources(Module(new uint[] { 0 })));
        Assert.Throws<InvalidOperationException>(() => HlsxSpirvReflection.ReadResources(Module(new uint[] { (4u << 16) | 71u, 9, 33 })));
        Assert.Throws<NotSupportedException>(() => HlsxSpirvReflection.ReadResources(Module(Instruction(73, 5))));
    }

    [NativeSlangFact]
    public void CompilerOutputExposesBuffersImagesAndSamplersWithoutAuthoredRegisterAssumptions()
    {
        const string source = """
            cbuffer ShaderParams : register(b0) { float4 tint; };
            Texture2D<float4> image : register(t3);
            SamplerState imageSampler : register(s1);
            float4 main(float4 position : SV_POSITION) : SV_TARGET
            {
                return image.Sample(imageSampler, position.xy * 0.01) * tint;
            }
            """;
        HlsxCompilationResult result = HlsxCompiler.Compile(source, ShaderTarget.Spirv);
        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message)) + Environment.NewLine + result.NativeDiagnostics);
        IReadOnlyList<HlsxSpirvResource> resources = HlsxSpirvReflection.ReadResources(result.Code!);
        HlsxSpirvResource buffer = Assert.Single(resources.Where(resource => resource.Name == "ShaderParams"));
        Assert.Equal(HlsxSpirvResourceKind.UniformBuffer, buffer.Kind);
        Assert.Equal<uint?>(0u, Assert.Single(buffer.Members).Offset);
        Assert.Contains(resources, resource => resource.Name == "image" && resource.Kind == HlsxSpirvResourceKind.SampledImage);
        Assert.Contains(resources, resource => resource.Name == "imageSampler" && resource.Kind == HlsxSpirvResourceKind.Sampler);
        Assert.All(resources, resource => Assert.NotNull(resource.DescriptorSet));
        Assert.Equal(resources.Count, resources.Select(resource => (resource.DescriptorSet, resource.Binding)).Distinct().Count());
        HlsxSpirvResource detailed = Assert.Single(HlsxSpirvReflection.ReadResourceLayouts(result.Code!).Where(resource => resource.Name == "ShaderParams"));
        Assert.Equal<ulong?>(16, detailed.BufferLayout!.OccupiedByteCount);
        Assert.Equal(HlsxSpirvTypeKind.Vector, Assert.Single(detailed.Members).TypeLayout!.Kind);
    }

    [Fact]
    public void CapturedFragmentExposesItsDeclaredOutputInterface()
    {
        HlsxSpirvEntryPointInterface entry = Assert.Single(HlsxSpirvReflection.ReadEntryPointInterfaces(Convert.FromBase64String(CapturedFragment)));
        Assert.Equal("main", entry.Name);
        Assert.Equal(4u, entry.ExecutionModel); // Fragment
        Assert.Empty(entry.Inputs);
        HlsxSpirvInterfaceVariable output = Assert.Single(entry.Outputs);
        Assert.Equal(16u, output.Id);
        Assert.Equal<uint?>(0, output.Element.Location);
        Assert.Null(output.Element.BuiltIn);
        Assert.Null(output.Element.Component);
        Assert.Equal(HlsxSpirvTypeKind.Vector, output.Element.TypeLayout.Kind);
        Assert.Equal<ulong?>(4, output.Element.TypeLayout.ElementCount);
        Assert.Equal<uint?>(32, output.Element.TypeLayout.ElementType!.BitWidth);
    }

    [Fact]
    public void EntryPointMembershipAndMemberDecorationsRemainDistinct()
    {
        // Reflection fixture only: function bodies are intentionally omitted.
        byte[] binary = Module(
            Instruction(15, 0, 20, 0x74726576, 0x00007865, 7, 8, 12), // "vertex", plus a non-I/O global
            Instruction(15, 4, 21, 0x6e69616d, 0, 9), // "main", exactly four bytes before terminator
            Instruction(22, 1, 32),
            Instruction(23, 2, 1, 2),
            Instruction(23, 3, 1, 4),
            Instruction(30, 4, 2, 3),
            Instruction(6, 4, 0, 0x00007675), // "uv"
            Instruction(72, 4, 0, 30, 3), // member Location
            Instruction(72, 4, 0, 31, 2), // member Component
            Instruction(72, 4, 1, 11, 0), // member BuiltIn Position
            Instruction(32, 5, 1, 2),
            Instruction(32, 6, 3, 4),
            Instruction(59, 5, 7, 1),
            Instruction(59, 6, 8, 3),
            Instruction(59, 5, 9, 1),
            Instruction(71, 7, 30, 0),
            Instruction(71, 7, 31, 0),
            Instruction(71, 9, 30, 3),
            Instruction(32, 11, 6, 1),
            Instruction(59, 11, 12, 6)); // Private, not a shader input
        IReadOnlyList<HlsxSpirvEntryPointInterface> entries = HlsxSpirvReflection.ReadEntryPointInterfaces(binary);
        Assert.Equal(new[] { "vertex", "main" }, entries.Select(entry => entry.Name));
        HlsxSpirvInterfaceVariable vertexInput = Assert.Single(entries[0].Inputs);
        Assert.Equal(7u, vertexInput.Id);
        Assert.Equal<uint?>(0, vertexInput.Element.Location);
        Assert.Equal<uint?>(0, vertexInput.Element.Component);
        HlsxSpirvInterfaceElement block = Assert.Single(entries[0].Outputs).Element;
        Assert.Null(block.Location);
        Assert.Equal(2, block.Members.Count);
        Assert.Equal("uv", block.Members[0].Name);
        Assert.Equal<uint?>(3, block.Members[0].Location);
        Assert.Equal<uint?>(2, block.Members[0].Component);
        Assert.Null(block.Members[0].BuiltIn);
        Assert.Equal<uint?>(0, block.Members[1].BuiltIn);
        Assert.Null(block.Members[1].Location);
        Assert.Equal(9u, Assert.Single(entries[1].Inputs).Id);
        Assert.Empty(entries[1].Outputs);
        Assert.Empty(HlsxSpirvReflection.ReadResources(binary));
    }

    [Fact]
    public void ArrayAndMatrixInterfaceShapesDoNotInventLocations()
    {
        byte[] binary = Module(
            Instruction(15, 0, 20, 0x6e69616d, 0, 9),
            Instruction(22, 1, 32),
            Instruction(23, 2, 1, 3),
            Instruction(24, 3, 2, 2),
            Instruction(21, 4, 32, 0),
            Instruction(43, 4, 5, 4),
            Instruction(30, 6, 3),
            Instruction(28, 7, 6, 5),
            Instruction(32, 8, 1, 7),
            Instruction(59, 8, 9, 1),
            Instruction(71, 9, 30, 5));
        HlsxSpirvInterfaceElement input = Assert.Single(Assert.Single(HlsxSpirvReflection.ReadEntryPointInterfaces(binary)).Inputs).Element;
        Assert.Equal<uint?>(5, input.Location);
        Assert.Equal(HlsxSpirvTypeKind.Array, input.TypeLayout.Kind);
        Assert.Equal<ulong?>(4, input.TypeLayout.ElementCount);
        HlsxSpirvInterfaceElement matrix = Assert.Single(input.Members);
        Assert.Null(matrix.Location);
        Assert.Equal(HlsxSpirvTypeKind.Matrix, matrix.TypeLayout.Kind);
        Assert.Equal<ulong?>(2, matrix.TypeLayout.ElementCount);
        Assert.Equal<ulong?>(3, matrix.TypeLayout.ElementType!.ElementCount);
        Assert.Null(matrix.TypeLayout.OccupiedByteCount);
    }

    [Fact]
    public void MalformedEntryPointInterfacesFailWithoutFabricatingBindings()
    {
        Assert.Throws<InvalidOperationException>(() => HlsxSpirvReflection.ReadEntryPointInterfaces(Module(Instruction(15, 0, 20))));
        Assert.Throws<InvalidOperationException>(() => HlsxSpirvReflection.ReadEntryPointInterfaces(Module(Instruction(15, 0, 20, 0x6e69616d))));
        Assert.Throws<InvalidOperationException>(() => HlsxSpirvReflection.ReadEntryPointInterfaces(Module(Instruction(15, 0, 20, 0, 9))));
        Assert.Throws<InvalidOperationException>(() => HlsxSpirvReflection.ReadEntryPointInterfaces(Module(Instruction(15, 0, 20, 0, 9), Instruction(59, 8, 9, 1), Instruction(32, 8, 3, 1))));
    }

    [NativeSlangFact]
    public void NativeMeshExposesPhysicalVertexLocationsAndLinkedVarying()
    {
        const string source = """
            cbuffer HostMatrices : register(b12)
            {
                float4x4 HostObjectToWorld;
                float4x4 HostWorldToClip;
                float3x3 HostNormalMatrix;
            };
            float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.UV0, 0.0, 1.0); }
            """;
        Hlsx.Language.Mesh.HlsxMeshTransformBindings transforms = new("HostObjectToWorld", "HostWorldToClip", "HostNormalMatrix");
        HlsxGraphicsPipelineCompilationResult result = HlsxCompiler.CompileMeshPipeline(source, ShaderTarget.Spirv, transforms);
        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message)) + Environment.NewLine + result.NativeDiagnostics);
        HlsxGraphicsPipeline pipeline = Assert.IsType<HlsxGraphicsPipeline>(result.Pipeline);
        HlsxSpirvEntryPointInterface vertex = Assert.Single(HlsxSpirvReflection.ReadEntryPointInterfaces(pipeline.VertexCode));
        HlsxSpirvEntryPointInterface fragment = Assert.Single(HlsxSpirvReflection.ReadEntryPointInterfaces(pipeline.FragmentCode));
        Assert.Equal(0u, vertex.ExecutionModel);
        Assert.Equal(4u, fragment.ExecutionModel);
        HlsxSpirvInterfaceElement[] attributes = vertex.Inputs.SelectMany(variable => InterfaceElements(variable.Element)).Where(element => element.Location.HasValue && !element.BuiltIn.HasValue).ToArray();
        Assert.Equal(2, attributes.Length);
        Assert.Equal(2, attributes.Select(attribute => attribute.Location).Distinct().Count());
        Assert.All(attributes, attribute => Assert.Equal(HlsxSpirvTypeKind.Vector, attribute.TypeLayout.Kind));
        Assert.Equal(new ulong?[] { 2, 3 }, attributes.Select(attribute => attribute.TypeLayout.ElementCount).OrderBy(count => count).ToArray());
        HlsxSpirvInterfaceElement varying = Assert.Single(fragment.Inputs.SelectMany(variable => InterfaceElements(variable.Element)).Where(element => element.Location.HasValue && !element.BuiltIn.HasValue));
        HlsxSpirvInterfaceElement producer = Assert.Single(vertex.Outputs.SelectMany(variable => InterfaceElements(variable.Element)).Where(element => element.Location == varying.Location && !element.BuiltIn.HasValue));
        Assert.Equal<ulong?>(2, varying.TypeLayout.ElementCount);
        Assert.Equal(varying.TypeLayout.ElementCount, producer.TypeLayout.ElementCount);
        Assert.Equal(varying.TypeLayout.ElementType!.BitWidth, producer.TypeLayout.ElementType!.BitWidth);
    }

    static IEnumerable<HlsxSpirvInterfaceElement> InterfaceElements(HlsxSpirvInterfaceElement element)
    {
        yield return element;
        foreach(HlsxSpirvInterfaceElement member in element.Members)
            foreach(HlsxSpirvInterfaceElement descendant in InterfaceElements(member)) yield return descendant;
    }

    static uint[] Instruction(uint opcode, params uint[] operands) => new[] { ((uint)(operands.Length + 1) << 16) | opcode }.Concat(operands).ToArray();

    static byte[] Module(params uint[][] instructions)
    {
        uint[] words = new uint[] { 0x07230203, 0x00010300, 0, 32, 0 }.Concat(instructions.SelectMany(instruction => instruction)).ToArray();
        byte[] result = new byte[words.Length * sizeof(uint)];
        for(int index = 0; index < words.Length; index++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(index * sizeof(uint)), words[index]);
        return result;
    }
}
