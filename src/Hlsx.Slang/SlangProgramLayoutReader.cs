using Hlsx.Interop;
using System.Runtime.InteropServices;

namespace Hlsx.Slang;

/// <summary>Copies the pinned Slang 2026.14.1 linked-program reflection API while its owner is alive.</summary>
internal sealed class SlangProgramLayoutReader
{
    const int MaxDepth = 64;
    const uint ResourceBaseShapeMask = 0x0f;
    const uint StructuredBufferShape = 6;
    readonly Count globalCount, fieldCount, entryParameterCount, kind, scalar, rows, columns, matrixMode, shape, access, entryStage, categoryCount;
    readonly Index globalAt, fieldAt, entryParameterAt;
    readonly NativeCount entryCount, semanticIndex, elementCount;
    readonly NativeIndex entryAt;
    readonly Pointer variable, variableType, variableName, type, typeName, elementType, entryName, entryOverride, entryResult, globalScope, semanticName;
    readonly CategoryIndex categoryAt;
    readonly Measure size, stride, elementStride, offset, space;

    internal SlangProgramLayoutReader(nint library)
    {
        T Load<T>(string name) where T : Delegate => Marshal.GetDelegateForFunctionPointer<T>(NativeModule.GetExport(library, name));
        globalCount = Load<Count>("spReflection_GetParameterCount");
        globalAt = Load<Index>("spReflection_GetParameterByIndex");
        globalScope = Load<Pointer>("spReflection_getGlobalParamsVarLayout");
        variable = Load<Pointer>("spReflectionVariableLayout_GetVariable");
        variableType = Load<Pointer>("spReflectionVariableLayout_GetTypeLayout");
        variableName = Load<Pointer>("spReflectionVariable_GetName");
        type = Load<Pointer>("spReflectionTypeLayout_GetType");
        typeName = Load<Pointer>("spReflectionType_GetName");
        kind = Load<Count>("spReflectionTypeLayout_getKind");
        categoryCount = Load<Count>("spReflectionTypeLayout_GetCategoryCount");
        categoryAt = Load<CategoryIndex>("spReflectionTypeLayout_GetCategoryByIndex");
        size = Load<Measure>("spReflectionTypeLayout_GetSize");
        stride = Load<Measure>("spReflectionTypeLayout_GetStride");
        elementStride = Load<Measure>("spReflectionTypeLayout_GetElementStride");
        offset = Load<Measure>("spReflectionVariableLayout_GetOffset");
        space = Load<Measure>("spReflectionVariableLayout_GetSpace");
        fieldCount = Load<Count>("spReflectionTypeLayout_GetFieldCount");
        fieldAt = Load<Index>("spReflectionTypeLayout_GetFieldByIndex");
        elementType = Load<Pointer>("spReflectionTypeLayout_GetElementTypeLayout");
        elementCount = Load<NativeCount>("spReflectionType_GetElementCount");
        scalar = Load<Count>("spReflectionType_GetScalarType");
        rows = Load<Count>("spReflectionType_GetRowCount");
        columns = Load<Count>("spReflectionType_GetColumnCount");
        matrixMode = Load<Count>("spReflectionTypeLayout_GetMatrixLayoutMode");
        shape = Load<Count>("spReflectionType_GetResourceShape");
        access = Load<Count>("spReflectionType_GetResourceAccess");
        entryCount = Load<NativeCount>("spReflection_getEntryPointCount");
        entryAt = Load<NativeIndex>("spReflection_getEntryPointByIndex");
        entryName = Load<Pointer>("spReflectionEntryPoint_getName");
        entryOverride = Load<Pointer>("spReflectionEntryPoint_getNameOverride");
        entryStage = Load<Count>("spReflectionEntryPoint_getStage");
        entryParameterCount = Load<Count>("spReflectionEntryPoint_getParameterCount");
        entryParameterAt = Load<Index>("spReflectionEntryPoint_getParameterByIndex");
        entryResult = Load<Pointer>("spReflectionEntryPoint_getResultVarLayout");
        semanticName = Load<Pointer>("spReflectionVariableLayout_GetSemanticName");
        semanticIndex = Load<NativeCount>("spReflectionVariableLayout_GetSemanticIndex");
    }

    internal SlangProgramLayout Read(nint layout)
    {
        Required(layout);
        List<SlangVariableLayout> globals = new();
        List<SlangEntryPointLayout> entries = new();
        Dictionary<nint, SlangTypeLayout> types = new();
        HashSet<nint> visiting = new();
        for(uint i = 0, count = globalCount(layout); i < count; i++)
            globals.Add(ReadVariable(globalAt(layout, i), types, visiting, 0));
        nint scope = globalScope(layout);
        for(nuint i = 0, count = entryCount(layout); i < count; i++)
        {
            nint entry = Required(entryAt(layout, i));
            List<SlangVariableLayout> parameters = new();
            for(uint j = 0, countParameters = entryParameterCount(entry); j < countParameters; j++)
                parameters.Add(ReadVariable(entryParameterAt(entry, j), types, visiting, 0));
            nint result = entryResult(entry);
            entries.Add(new(Text(entryName(entry)), Text(entryOverride(entry)), entryStage(entry), parameters.AsReadOnly(), result == 0 ? null : ReadVariable(result, types, visiting, 0)));
        }
        return new(globals.AsReadOnly(), scope == 0 ? null : ReadVariable(scope, types, visiting, 0), entries.AsReadOnly());
    }

    SlangVariableLayout ReadVariable(nint value, Dictionary<nint, SlangTypeLayout> types, HashSet<nint> visiting, int depth)
    {
        Required(value);
        nint layout = Required(variableType(value));
        nint declaration = variable(value);
        string? semantic = Text(semanticName(value));
        List<SlangLayoutCoordinate> coordinates = new();
        for(uint i = 0, count = categoryCount(layout); i < count; i++)
        {
            SlangLayoutCategory category = categoryAt(layout, i);
            if(category is SlangLayoutCategory.None or SlangLayoutCategory.Mixed)
                continue;
            coordinates.Add(new(category, Known(offset(value, category)), category is SlangLayoutCategory.Uniform or SlangLayoutCategory.VaryingInput or SlangLayoutCategory.VaryingOutput or SlangLayoutCategory.MetalAttribute ? null : Known(space(value, category)), Known(size(layout, category))));
        }
        return new(declaration == 0 ? null : Text(variableName(declaration)), semantic, semantic == null ? null : Known(semanticIndex(value)), coordinates.AsReadOnly(), ReadType(layout, types, visiting, depth));
    }

    SlangTypeLayout ReadType(nint layout, Dictionary<nint, SlangTypeLayout> types, HashSet<nint> visiting, int depth)
    {
        Required(layout);
        if(types.TryGetValue(layout, out SlangTypeLayout? cached))
            return cached;
        if(depth >= MaxDepth || !visiting.Add(layout))
            throw new InvalidOperationException("Slang returned a cyclic or excessively deep type layout.");
        try
        {
            // Synthetic global groups may have no reflected type.
            nint nativeType = type(layout);
            var typeKind = (SlangLayoutTypeKind)kind(layout);
            bool numeric = nativeType != 0 && (typeKind is SlangLayoutTypeKind.Scalar or SlangLayoutTypeKind.Vector or SlangLayoutTypeKind.Matrix);
            bool array = typeKind == SlangLayoutTypeKind.Array;
            bool resource = nativeType != 0 && typeKind == SlangLayoutTypeKind.Resource;
            uint? resourceShape = resource ? shape(nativeType) : null;
            bool structured = resourceShape is uint nativeShape && (nativeShape & ResourceBaseShapeMask) == StructuredBufferShape;
            List<SlangVariableLayout> fields = new();
            if(typeKind == SlangLayoutTypeKind.Struct)
                for(uint i = 0, count = fieldCount(layout); i < count; i++)
                    fields.Add(ReadVariable(fieldAt(layout, i), types, visiting, depth + 1));
            nint element = array || structured || (typeKind is SlangLayoutTypeKind.Vector or SlangLayoutTypeKind.Matrix or SlangLayoutTypeKind.ConstantBuffer or SlangLayoutTypeKind.TextureBuffer or SlangLayoutTypeKind.StorageBuffer or SlangLayoutTypeKind.ParameterBlock)
                ? elementType(layout) : 0;
            nuint countElements = nativeType != 0 && (array || typeKind == SlangLayoutTypeKind.Vector) ? elementCount(nativeType) : 0;
            bool hasUniform = false;
            for(uint i = 0, count = categoryCount(layout); i < count; i++)
                hasUniform |= categoryAt(layout, i) == SlangLayoutCategory.Uniform;
            var result = new SlangTypeLayout(typeKind, nativeType == 0 ? null : Text(typeName(nativeType)), numeric ? scalar(nativeType) : null,
                numeric ? rows(nativeType) : null, numeric ? columns(nativeType) : null,
                countElements == 0 ? null : Known(countElements), array && countElements == (~(nuint)0),
                hasUniform ? Known(size(layout, SlangLayoutCategory.Uniform)) : null,
                hasUniform ? Known(stride(layout, SlangLayoutCategory.Uniform)) : null,
                array && hasUniform ? Known(elementStride(layout, SlangLayoutCategory.Uniform)) : null,
                typeKind == SlangLayoutTypeKind.Matrix ? matrixMode(layout) : null,
                resourceShape, resource ? access(nativeType) : null,
                element == 0 ? null : ReadType(element, types, visiting, depth + 1), fields.AsReadOnly());
            types.Add(layout, result);
            return result;
        }
        finally { visiting.Remove(layout); }
    }

    static nint Required(nint value) => value != 0 ? value : throw new InvalidOperationException("Slang returned a null reflection object.");
    static string? Text(nint value) => value == 0 ? null : Marshal.PtrToStringUTF8(value);
    static ulong? Known(nuint value) => value == (~(nuint)0) || value == (~(nuint)0) - 1 ? null : (ulong)value;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate uint Count(nint value);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate nuint NativeCount(nint value);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate nint Index(nint value, uint index);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate nint NativeIndex(nint value, nuint index);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate nint Pointer(nint value);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate SlangLayoutCategory CategoryIndex(nint value, uint index);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate nuint Measure(nint value, SlangLayoutCategory category);
}
