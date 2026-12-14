using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Hlsx.Language.Compilation.Spirv;
using Hlsx.Language.Compilation.WebGl;
using static Hlsx.SpirvCross.SpirvCrossNativeApi;

namespace Hlsx.SpirvCross;

/// <summary>Translates GLSL ES with authoritative combined image/sampler mappings from the same native compiler that emits the source.</summary>
public sealed class SpirvCrossSampledImageTranslator : ISpirvToWebGlTranslator
{
    static readonly Regex SamplerUniform = new(@"\buniform\s+(?:(?:lowp|mediump|highp)\s+)?sampler2D\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*;", RegexOptions.CultureInvariant);

    public SpirvToWebGlTranslation TranslateFragment(byte[] fragmentSpirv)
    {
        var fragment = TranslateStage(fragmentSpirv, false, false);
        return new(WebGlGlslSanitizer.NormalizeFragment(fragment.Source), WebGlUniformBlockReflection.ReadUniformBlocks(fragment.Source, fragmentSpirv)) { FragmentSampledImages = fragment.Images };
    }

    public SpirvToWebGlTranslation TranslateVertexFragment(byte[] vertexSpirv, byte[] fragmentSpirv)
    {
        var vertex = TranslateStage(vertexSpirv, true, true);
        var fragment = TranslateStage(fragmentSpirv, false, true);
        HashSet<(string, int)> blockKeys = new();
        var blocks = WebGlUniformBlockReflection.ReadUniformBlocks(fragment.Source, fragmentSpirv).Concat(WebGlUniformBlockReflection.ReadUniformBlocks(vertex.Source, vertexSpirv)).Where(block => blockKeys.Add((block.Name, block.BindingPoint))).ToArray();
        (string vertexSource, string fragmentSource) = WebGlGlslSanitizer.NormalizeVertexFragment(vertex.Source, fragment.Source);
        return new(fragmentSource, blocks) { VertexSource = vertexSource, VertexSampledImages = vertex.Images, FragmentSampledImages = fragment.Images };
    }

    static string HashSamplerName(string identity)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(identity);
#if NETSTANDARD2_1
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", string.Empty);
#else
        return Convert.ToHexString(SHA256.HashData(bytes));
#endif
    }

    static (string Source, IReadOnlyList<TranslatedSampledImage> Images) TranslateStage(byte[] binary, bool vertex, bool linked)
    {
        var resources = HlsxSpirvReflection.ReadResources(binary).ToDictionary(resource => resource.Id);
        if(!BitConverter.IsLittleEndian)
            throw new PlatformNotSupportedException("The native WebGL translator requires a little-endian host.");
        uint[] words = new uint[binary.Length / sizeof(uint)];
        Buffer.BlockCopy(binary, 0, words, 0, binary.Length);
        SpirvCrossNativeApi api = SpirvCrossNativeApi.GetRequired();
        IntPtr context = IntPtr.Zero;
        try
        {
            Check(api, api.ContextCreate(out context), context, "create context");
            Check(api, api.ContextParseSpirv(context, words, (nuint)words.Length, out IntPtr ir), context, "parse SPIR-V");
            Check(api, api.ContextCreateCompiler(context, GlslBackend, ir, TakeOwnership, out IntPtr compiler), context, "create GLSL compiler");
            Check(api, api.CompilerCreateCompilerOptions(compiler, out IntPtr options), context, "create options");
            Check(api, api.CompilerOptionsSetUint(options, GlslVersion, 300), context, "select GLSL version");
            Check(api, api.CompilerOptionsSetBool(options, GlslEs, 1), context, "select GLSL ES");
            Check(api, api.CompilerInstallCompilerOptions(compiler, options), context, "install options");
            // ESSL 300 does not retain interstage locations. Assign common names
            // from the actual SPIR-V locations before the emitter drops them.
            if(linked)
                NameVaryings(api, compiler, binary, vertex);
            Check(api, api.CompilerBuildDummySamplerForCombinedImages(compiler, out uint dummySampler), context, "build dummy sampler");
            Check(api, api.CompilerBuildCombinedImageSamplers(compiler), context, "build combined samplers");
            Check(api, api.CompilerGetCombinedImageSamplers(compiler, out IntPtr table, out nuint count), context, "read combined samplers");
            int stride = Marshal.SizeOf<CombinedImageSampler>();
            if(count > (nuint)(int.MaxValue / stride) || (count != 0 && table == IntPtr.Zero))
                throw new InvalidOperationException("Invalid SPIRV-Cross combined sampler table.");
            List<TranslatedSampledImage> images = new((int)count);
            HashSet<string> names = new(StringComparer.Ordinal);
            for(int index = 0; index < (int)count; index++)
            {
                CombinedImageSampler remap = Marshal.PtrToStructure<CombinedImageSampler>(IntPtr.Add(table, index * stride));
                if(!resources.TryGetValue(remap.ImageId, out var image) || image.Kind != HlsxSpirvResourceKind.SampledImage || string.IsNullOrEmpty(image.Name))
                    throw new InvalidOperationException($"SPIRV-Cross returned an unknown sampled image ID {remap.ImageId}.");
                uint? samplerId = dummySampler != 0 && remap.SamplerId == dummySampler ? null : remap.SamplerId;
                string? samplerName = null;
                if(samplerId.HasValue)
                {
                    if(!resources.TryGetValue(samplerId.Value, out var sampler) || sampler.Kind != HlsxSpirvResourceKind.Sampler || string.IsNullOrEmpty(sampler.Name))
                        throw new InvalidOperationException($"SPIRV-Cross returned an unknown sampler ID {samplerId.Value}.");
                    samplerName = sampler.Name;
                }
                // Same authored pair gets the same name in either stage, even if
                // the module-local IDs or physical descriptor locations differ.
                // The remap table supplies identity; the name is only a GLSL label.
                string name = "hlsxSampledImage_" + HashSamplerName(image.Name + "\0" + samplerName);
                if(!names.Add(name))
                    throw new InvalidOperationException("SPIRV-Cross returned a duplicate combined sampled-image identity.");
                api.CompilerSetName(compiler, remap.CombinedId, name);
                images.Add(new(name, remap.ImageId, samplerId) { ImageName = image.Name, SamplerName = samplerName });
            }
            Check(api, api.CompilerCompile(compiler, out IntPtr nativeSource), context, "emit GLSL ES");
            string source = Marshal.PtrToStringUTF8(nativeSource) ?? throw new InvalidOperationException("SPIRV-Cross returned no GLSL source.");
            var emittedNames = SamplerUniform.Matches(source).Select(match => match.Groups["name"].Value).ToArray();
            if(emittedNames.Length != names.Count || !names.SetEquals(emittedNames))
                throw new InvalidOperationException("GLSL ES emission did not preserve the authoritative combined sampler names.");
            return (source, images.AsReadOnly());
        }
        finally
        {
            if(context != IntPtr.Zero)
                api.ContextDestroy(context);
        }
    }

    static void NameVaryings(SpirvCrossNativeApi api, IntPtr compiler, byte[] binary, bool vertex)
    {
        var entries = HlsxSpirvReflection.ReadEntryPointInterfaces(binary);
        if(entries.Count != 1 || entries[0].ExecutionModel != (vertex ? 0u : 4u))
            throw new InvalidOperationException("Expected one SPIR-V graphics entry point in the module.");
        var variables = vertex ? entries[0].Outputs : entries[0].Inputs;
        HashSet<uint> locations = new();
        foreach(var variable in variables)
        {
            var element = variable.Element;
            if(element.BuiltIn.HasValue || (element.Members.Count != 0 && element.Members.All(IsBuiltIn)))
                continue;
            if(element.Members.Count != 0 || element.Location is not uint location || element.Component.GetValueOrDefault() != 0 || element.Index.GetValueOrDefault() != 0 || !locations.Add(location))
                throw new InvalidOperationException("WebGL sampled-image translation requires unambiguous flat interstage locations.");
            api.CompilerSetName(compiler, variable.Id, $"hlsxVarying{location}");
        }
    }

    static bool IsBuiltIn(HlsxSpirvInterfaceElement element) => element.BuiltIn.HasValue || (element.Members.Count != 0 && element.Members.All(IsBuiltIn));

    static void Check(SpirvCrossNativeApi api, int result, IntPtr context, string operation)
    {
        if(result == 0)
            return;
        string? message = context == IntPtr.Zero ? null : Marshal.PtrToStringUTF8(api.ContextGetLastErrorString(context));
        throw new InvalidOperationException($"SPIRV-Cross could not {operation} ({result}): {message}");
    }
}
