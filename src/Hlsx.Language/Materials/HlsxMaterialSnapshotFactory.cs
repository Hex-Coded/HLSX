using Hlsx.Language.Collections;

namespace Hlsx.Language.Materials;

internal static class HlsxMaterialSnapshotFactory
{
    public static IReadOnlyList<HlsxParameterSnapshot> SnapshotParameters(IReadOnlyList<ShaderParameter>? source)
    {
        if(source == null || source.Count == 0)
            return Array.Empty<HlsxParameterSnapshot>();

        List<HlsxParameterSnapshot> result = new(source.Count);
        for(int i = 0; i < source.Count; i++)
        {
            ShaderParameter? parameter = source[i];
            if(parameter != null)
                result.Add(new HlsxParameterSnapshot(parameter));
        }

        return HlsxCollectionSnapshot.Freeze(result);
    }

    public static IReadOnlyList<HlsxResourceSnapshot> SnapshotResources(IReadOnlyList<ShaderResourceDeclaration>? source)
    {
        if(source == null || source.Count == 0)
            return Array.Empty<HlsxResourceSnapshot>();

        List<HlsxResourceSnapshot> result = new(source.Count);
        for(int i = 0; i < source.Count; i++)
        {
            ShaderResourceDeclaration? resource = source[i];
            if(resource != null)
                result.Add(new HlsxResourceSnapshot(resource));
        }

        return HlsxCollectionSnapshot.Freeze(result);
    }
}
