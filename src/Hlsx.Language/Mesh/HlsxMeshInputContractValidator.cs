namespace Hlsx.Language.Mesh;

/// <summary>
/// Validates the shader's exact semantic/type requirements against a host-provided layout.
/// The host remains responsible for physical formats, offsets, vertex streams and buffer lifetime.
/// </summary>
public static class HlsxMeshInputContractValidator
{
    public static void Validate(IReadOnlyList<HlsxMeshInputBinding> required, IReadOnlyList<HlsxMeshProvidedInput> provided)
    {
        if(required == null)
            throw new ArgumentNullException(nameof(required));
        if(provided == null)
            throw new ArgumentNullException(nameof(provided));

        Dictionary<string, HlsxMeshProvidedInput> available = new(StringComparer.OrdinalIgnoreCase);
        foreach(HlsxMeshProvidedInput attribute in provided)
        {
            if(attribute == null || string.IsNullOrWhiteSpace(attribute.Semantic) || string.IsNullOrWhiteSpace(attribute.Type))
                throw new InvalidDataException("The host vertex layout contains an invalid semantic or type.");
            if(!available.TryAdd(attribute.Semantic, attribute))
                throw new InvalidDataException($"The host vertex layout declares semantic '{attribute.Semantic}' more than once.");
        }

        HashSet<string> requiredSemantics = new(StringComparer.OrdinalIgnoreCase);
        foreach(HlsxMeshInputBinding binding in required)
        {
            if(binding == null || binding.Input == null || string.IsNullOrWhiteSpace(binding.Semantic))
                throw new InvalidDataException("The HLSX mesh shader has an invalid vertex binding.");
            if(!requiredSemantics.Add(binding.Semantic))
                throw new InvalidDataException($"The HLSX mesh shader declares semantic '{binding.Semantic}' more than once.");
            if(!available.TryGetValue(binding.Semantic, out HlsxMeshProvidedInput? attribute))
                throw new InvalidDataException($"Mesh is missing required HLSX vertex input '{binding.Input.Name}' ({binding.Semantic}, {binding.Input.Type}).");
            if(!string.Equals(attribute.Type, binding.Input.Type, StringComparison.Ordinal))
                throw new InvalidDataException($"HLSX vertex input '{binding.Input.Name}' ({binding.Semantic}) requires {binding.Input.Type}, but the host layout provides {attribute.Type}.");
        }
    }
}
