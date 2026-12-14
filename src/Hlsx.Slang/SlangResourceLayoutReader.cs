using Hlsx.Interop;
using System.Runtime.InteropServices;
using ShaderUI.Core.Compilation.Slang;

namespace Hlsx.Slang;

// These exported functions are the C entry points backing Slang's C++ reflection
// helpers in the pinned 2026.14.1 headers. All reflection pointers are borrowed
// from the linked program; only managed values escape this reader.
internal sealed class SlangResourceLayoutReader
{
    readonly CountDelegate parameterCount;
    readonly IndexedPointerDelegate parameterByIndex;
    readonly PointerDelegate variable;
    readonly PointerDelegate typeLayout;
    readonly PointerDelegate variableName;
    readonly CountDelegate typeKind;
    readonly CountDelegate categoryCount;
    readonly IndexedCategoryDelegate categoryByIndex;
    readonly MeasureDelegate size;
    readonly MeasureDelegate offset;
    readonly MeasureDelegate space;

    internal SlangResourceLayoutReader(nint library)
    {
        parameterCount = Load<CountDelegate>(library, "spReflection_GetParameterCount");
        parameterByIndex = Load<IndexedPointerDelegate>(library, "spReflection_GetParameterByIndex");
        variable = Load<PointerDelegate>(library, "spReflectionVariableLayout_GetVariable");
        typeLayout = Load<PointerDelegate>(library, "spReflectionVariableLayout_GetTypeLayout");
        variableName = Load<PointerDelegate>(library, "spReflectionVariable_GetName");
        typeKind = Load<CountDelegate>(library, "spReflectionTypeLayout_getKind");
        categoryCount = Load<CountDelegate>(library, "spReflectionTypeLayout_GetCategoryCount");
        categoryByIndex = Load<IndexedCategoryDelegate>(library, "spReflectionTypeLayout_GetCategoryByIndex");
        size = Load<MeasureDelegate>(library, "spReflectionTypeLayout_GetSize");
        offset = Load<MeasureDelegate>(library, "spReflectionVariableLayout_GetOffset");
        space = Load<MeasureDelegate>(library, "spReflectionVariableLayout_GetSpace");
    }

    internal IReadOnlyList<SlangResourceBinding> Read(nint programLayout, SlangNativeGraphicsTarget target)
    {
        if(programLayout == IntPtr.Zero)
            throw new InvalidOperationException("Slang returned no linked program layout.");
        List<SlangResourceBinding> bindings = new();
        HashSet<(SlangResourceBindingCategory Category, ulong Space, ulong Index)> locations = new();
        uint count = parameterCount(programLayout);
        for(uint i = 0; i < count; i++)
        {
            nint parameter = Required(parameterByIndex(programLayout, i));
            nint type = Required(typeLayout(parameter));
            string name = Marshal.PtrToStringUTF8(variableName(Required(variable(parameter)))) ?? string.Empty;
            var kind = (SlangResourceBindingKind)typeKind(type);
            // Restrict this first resource contract to explicit flat global declarations.
            // Nested parameter blocks and implicit global uniform groups need their own layout traversal.
            if(!Enum.IsDefined(typeof(SlangResourceBindingKind), kind) || kind == SlangResourceBindingKind.Array)
                throw new InvalidOperationException($"Target resource reflection does not yet support global parameter '{name}' (Slang type kind {(uint)kind}).");
            uint categories = categoryCount(type);
            List<SlangResourceBinding> parameterBindings = new();
            for(uint j = 0; j < categories; j++)
            {
                var category = categoryByIndex(type, j);
                if(!Enum.IsDefined(typeof(SlangResourceBindingCategory), category))
                    throw new InvalidOperationException($"Target resource reflection does not yet support binding category {(uint)category} on '{name}'.");
                nuint bindingCount = size(type, category);
                if(bindingCount == 0)
                    continue;
                nuint bindingIndex = offset(parameter, category);
                nuint bindingSpace = space(parameter, category);
                if(string.IsNullOrWhiteSpace(name) || IsUnknown(bindingIndex) || IsUnknown(bindingSpace))
                    throw new InvalidOperationException($"Slang returned an unresolved target resource coordinate for '{name}'.");
                parameterBindings.Add(new(name, kind, category, (ulong)bindingSpace, (ulong)bindingIndex, IsUnknown(bindingCount) ? null : (ulong)bindingCount));
            }
            if(parameterBindings.Count == 0)
                throw new InvalidOperationException($"No supported flat resource binding was reflected for '{name}'.");
            if(target == SlangNativeGraphicsTarget.Metal && kind == SlangResourceBindingKind.Resource)
                RemoveMetalTextureAlias(parameterBindings);
            foreach(SlangResourceBinding binding in parameterBindings)
            {
                if(!locations.Add((binding.Category, binding.Space, binding.Index)))
                    throw new InvalidOperationException($"Slang returned duplicate target resource coordinates for '{name}'.");
                bindings.Add(binding);
            }
        }
        return bindings.AsReadOnly();
    }

    // Metal can describe one texture slot using both the MetalTexture alias
    // (ShaderResource) and DescriptorTableSlot. Collapse only the exact pair
    // within this parameter; never combine unrelated resource namespaces.
    static void RemoveMetalTextureAlias(List<SlangResourceBinding> bindings)
    {
        var textures = bindings.Where(binding => binding.Category == SlangResourceBindingCategory.ShaderResource).ToArray();
        var descriptors = bindings.Where(binding => binding.Category == SlangResourceBindingCategory.DescriptorTableSlot).ToArray();
        if(textures.Length == 0 || descriptors.Length == 0)
            return;
        if(textures.Length != 1 || descriptors.Length != 1 || textures[0].Space != descriptors[0].Space || textures[0].Index != descriptors[0].Index || textures[0].Count == null || textures[0].Count != descriptors[0].Count)
            throw new InvalidOperationException($"Slang returned conflicting Metal texture and descriptor coordinates for '{bindings[0].Name}'.");
        bindings.Remove(descriptors[0]);
    }

    static bool IsUnknown(nuint value) => value == (~(nuint)0) || value == (~(nuint)0) - 1;
    static nint Required(nint pointer) => pointer != IntPtr.Zero ? pointer : throw new InvalidOperationException("Slang returned a null reflection object.");
    static T Load<T>(nint library, string name) where T : Delegate => Marshal.GetDelegateForFunctionPointer<T>(NativeModule.GetExport(library, name));

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate uint CountDelegate(nint value);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate nint IndexedPointerDelegate(nint value, uint index);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate nint PointerDelegate(nint value);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate SlangResourceBindingCategory IndexedCategoryDelegate(nint value, uint index);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate nuint MeasureDelegate(nint value, SlangResourceBindingCategory category);
}
