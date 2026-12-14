using System.Collections.ObjectModel;
using Hlsx.Language.Materials;
namespace Hlsx.Language.Binding;
public sealed class HlsxBindingMap
{
    readonly IReadOnlyDictionary<string, HlsxParameterBinding> parameterByHlsxName;
    readonly IReadOnlyDictionary<string, HlsxResourceBinding> resourceByHlsxName;
    readonly IReadOnlyDictionary<int, HlsxResourceBinding> resourceByDx11Slot;
    public static HlsxBindingMap Empty { get; } = BuildFromSnapshots(Array.Empty<HlsxParameterSnapshot>(), Array.Empty<HlsxResourceSnapshot>());
    public IReadOnlyList<HlsxParameterBinding> Parameters { get; }
    public IReadOnlyList<HlsxResourceBinding> Resources { get; }
    HlsxBindingMap(IReadOnlyList<HlsxParameterBinding> parameters, IReadOnlyList<HlsxResourceBinding> resources)
    {
        Parameters = Hlsx.Language.Collections.HlsxCollectionSnapshot.Freeze(parameters);
        Resources = Hlsx.Language.Collections.HlsxCollectionSnapshot.Freeze(resources);
        parameterByHlsxName = BuildStringIndex(Parameters, static binding => binding.HlsxName);
        resourceByHlsxName = BuildStringIndex(Resources, static binding => binding.HlsxName);
        resourceByDx11Slot = BuildSlotIndex(Resources);
    }
    internal static HlsxBindingMap Build(IReadOnlyList<ShaderParameter>? parameters, IReadOnlyList<ShaderResourceDeclaration>? resources)
    {
        return BuildFromSnapshots(HlsxMaterialSnapshotFactory.SnapshotParameters(parameters), HlsxMaterialSnapshotFactory.SnapshotResources(resources));
    }
    internal static HlsxBindingMap BuildFromSnapshots(IReadOnlyList<HlsxParameterSnapshot>? parameters, IReadOnlyList<HlsxResourceSnapshot>? resources)
    {
        List<HlsxParameterBinding> parameterBindings = BuildParameterBindings(parameters);
        List<HlsxResourceBinding> resourceBindings = BuildResourceBindings(resources);
        return new HlsxBindingMap(parameterBindings, resourceBindings);
    }
    static List<HlsxParameterBinding> BuildParameterBindings(IReadOnlyList<HlsxParameterSnapshot>? parameters)
    {
        List<HlsxParameterBinding> result = [];
        if(parameters == null)
            return result;
        for(int i = 0; i < parameters.Count; i++)
        {
            HlsxParameterSnapshot? parameter = parameters[i];
            if(parameter == null || string.IsNullOrWhiteSpace(parameter.Name))
                continue;
            result.Add(new HlsxParameterBinding(parameter, parameter.Name, HlsxBindingNameRules.ToDx11Name(parameter.Name), parameter.IsAutomatic));
        }
        return result;
    }
    static List<HlsxResourceBinding> BuildResourceBindings(IReadOnlyList<HlsxResourceSnapshot>? resources)
    {
        List<HlsxResourceBinding> result = [];
        if(resources == null)
            return result;
        for(int i = 0; i < resources.Count; i++)
        {
            HlsxResourceSnapshot? resource = resources[i];
            if(resource == null || string.IsNullOrWhiteSpace(resource.Name))
                continue;
            result.Add(new HlsxResourceBinding(resource, resource.Name, resource.Slot, HlsxBindingNameRules.ToDx11TextureRegister(resource.Slot)));
        }
        return result;
    }
    public bool TryGetParameterByHlsxName(string name, out HlsxParameterBinding binding) => parameterByHlsxName.TryGetValue(name ?? "", out binding!);
    public bool TryGetResourceByHlsxName(string name, out HlsxResourceBinding binding) => resourceByHlsxName.TryGetValue(name ?? "", out binding!);
    public bool TryGetResourceByDx11Slot(int slot, out HlsxResourceBinding binding) => resourceByDx11Slot.TryGetValue(slot, out binding!);
    static IReadOnlyDictionary<string, T> BuildStringIndex<T>(IReadOnlyList<T> source, Func<T, string> keySelector)
    {
        Dictionary<string, T> result = new(StringComparer.Ordinal);
        for(int i = 0; i < source.Count; i++)
        {
            T item = source[i];
            string key = keySelector(item);
            if(!string.IsNullOrWhiteSpace(key) && !result.ContainsKey(key))
                result.Add(key, item);
        }
        return new ReadOnlyDictionary<string, T>(result);
    }
    static IReadOnlyDictionary<int, HlsxResourceBinding> BuildSlotIndex(IReadOnlyList<HlsxResourceBinding> source)
    {
        Dictionary<int, HlsxResourceBinding> result = [];
        for(int i = 0; i < source.Count; i++)
        {
            HlsxResourceBinding binding = source[i];
            if(binding.Dx11Slot >= 0 && !result.ContainsKey(binding.Dx11Slot))
                result.Add(binding.Dx11Slot, binding);
        }
        return new ReadOnlyDictionary<int, HlsxResourceBinding>(result);
    }
}
