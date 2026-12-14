using System.Text.RegularExpressions;
using Hlsx.Language.Analysis;
using Hlsx.Language.Compilation.Spirv;
using Hlsx.Language.ShaderLanguage;
using Hlsx.SpirvCross;

namespace Hlsx.Compiler;

// The native translator supplies original module-local descriptor IDs for each
// combined uniform. Validate those IDs against the binary and authored inventory.
internal static class WebGlSampledImageReflection
{
    static readonly Regex SamplerUniform = new(@"\buniform\s+(?:(?:lowp|mediump|highp)\s+)?sampler2D\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*;", RegexOptions.CultureInvariant);

    internal static IReadOnlyList<HlsxWebGlSampledImage> Read(HlsxDocument document, string fragment, byte[] fragmentSpirv, string? vertex, byte[]? vertexSpirv, SpirvToWebGlTranslation translation)
    {
        Dictionary<string, HlsxWebGlSampledImage> images = new(StringComparer.Ordinal);
        var inventory = WebGlTextureInventory.Read(document).ToDictionary(texture => texture.Name, StringComparer.Ordinal);
        ReadStage(fragment, fragmentSpirv, ShaderStage.Pixel, translation.FragmentSampledImages);
        if(vertex != null && vertexSpirv != null)
            ReadStage(vertex, vertexSpirv, ShaderStage.Vertex, translation.VertexSampledImages);
        return Array.AsReadOnly(images.Values.OrderBy(image => image.Name, StringComparer.Ordinal).ToArray());

        void ReadStage(string source, byte[] binary, ShaderStage stage, IReadOnlyList<TranslatedSampledImage> mappings)
        {
            var resources = HlsxSpirvReflection.ReadResources(binary).Where(resource => resource.Kind != HlsxSpirvResourceKind.UniformBuffer).ToArray();
            if(resources.Any(resource => resource.IsDescriptorArray || resource.DescriptorSet != 0 || resource.Kind is not (HlsxSpirvResourceKind.SampledImage or HlsxSpirvResourceKind.Sampler)))
                throw new InvalidOperationException("WebGL sampled-image reflection supports only non-array separate sampled images and samplers in descriptor set zero.");
            if(resources.Select(resource => (resource.DescriptorSet, resource.Binding)).Distinct().Count() != resources.Length)
                throw new InvalidOperationException("WebGL sampled images have conflicting SPIR-V descriptor coordinates.");
            var textures = resources.Where(resource => resource.Kind == HlsxSpirvResourceKind.SampledImage).ToArray();
            var samplers = resources.Where(resource => resource.Kind == HlsxSpirvResourceKind.Sampler).ToArray();
            if(textures.Length == 0 && samplers.Length == 0 && mappings.Count == 0 && !SamplerUniform.IsMatch(source))
                return;
            var authoredTextures = textures.ToDictionary(resource => resource.Id, resource => resource.Name is string name && inventory.TryGetValue(name, out var texture) ? texture : throw new InvalidOperationException($"No declared media or pass texture matches SPIR-V resource '{resource.Name}'."));
            var authoredSamplers = samplers.ToDictionary(resource => resource.Id, resource => document.Samplers.SingleOrDefault(item => item.Name == resource.Name && !item.IsComparisonSampler) ?? throw new InvalidOperationException($"No authored sampler matches SPIR-V resource '{resource.Name}'."));
            var textureById = textures.ToDictionary(resource => resource.Id);
            var samplerById = samplers.ToDictionary(resource => resource.Id);
            Dictionary<string, TranslatedSampledImage> mappingByName = new(StringComparer.Ordinal);
            foreach(var mapping in mappings)
                if(!mappingByName.TryAdd(mapping.Name, mapping))
                    throw new InvalidOperationException($"Duplicate translated sampler identity '{mapping.Name}'.");
            HashSet<uint> consumed = [];
            HashSet<string> names = new(StringComparer.Ordinal);
            foreach(Match match in SamplerUniform.Matches(source))
            {
                string name = match.Groups["name"].Value;
                if(!names.Add(name))
                    throw new InvalidOperationException($"Duplicate GLSL sampler uniform '{name}'.");
                if(!mappingByName.TryGetValue(name, out var mapping) || !textureById.TryGetValue(mapping.ImageId, out var texture))
                    throw new InvalidOperationException($"GLSL sampler '{name}' has no authoritative SPIR-V image mapping.");
                HlsxSpirvResource? sampler = null;
                if(mapping.SamplerId is uint samplerId && !samplerById.TryGetValue(samplerId, out sampler))
                    throw new InvalidOperationException($"GLSL sampler '{name}' has no authoritative SPIR-V sampler mapping.");
                var authoredTexture = authoredTextures[texture.Id];
                var authoredSampler = sampler == null ? null : authoredSamplers[sampler.Id];
                consumed.Add(texture.Id);
                if(sampler != null)
                    consumed.Add(sampler.Id);
                HlsxWebGlSampledImageStageBinding binding = new(stage, texture.DescriptorSet!.Value, texture.Binding, sampler?.DescriptorSet, sampler?.Binding);
                if(images.TryGetValue(name, out var existing))
                {
                    if(existing.TextureName != authoredTexture.Name || existing.TextureRegister != authoredTexture.Slot || existing.SamplerName != authoredSampler?.Name || existing.SamplerRegister != authoredSampler?.Slot)
                        throw new InvalidOperationException($"Linked stages disagree on sampler uniform '{name}'.");
                    images[name] = existing with { StageBindings = Array.AsReadOnly(existing.StageBindings.Append(binding).ToArray()) };
                }
                else images.Add(name, new(name, authoredTexture.Name, authoredTexture.Slot, authoredSampler?.Name, authoredSampler?.Slot, authoredSampler?.Settings, Array.AsReadOnly(new[] { binding })));
            }
            if(names.Count != mappingByName.Count)
                throw new InvalidOperationException("GLSL ES emission did not preserve every combined sampler mapping.");
            if(consumed.Count != textures.Length + samplers.Length)
            {
                string unresolved = string.Join(", ", resources.Where(resource => !consumed.Contains(resource.Id)).Select(resource => $"{resource.Name} ({resource.Kind}, binding {resource.Binding})"));
                throw new InvalidOperationException($"{stage} GLSL ES translation did not resolve every reflected sampled image and sampler. Unresolved descriptors: {unresolved}. GLSL sampler uniforms: {string.Join(", ", names.OrderBy(name => name, StringComparer.Ordinal))}.");
            }
        }
    }

}
