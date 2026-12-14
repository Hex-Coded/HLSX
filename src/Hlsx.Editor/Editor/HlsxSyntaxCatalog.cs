using System.Collections.ObjectModel;
using Hlsx.Language.AutoParams;
using Hlsx.Language.StandardLibrary;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;
namespace Hlsx.Language.Editor;
public static class HlsxSyntaxCatalog
{
    public static IReadOnlyList<string> AuthoringTypes { get; } = Freeze(C.Vertex.AuthorVertexType, C.Vertex.AuthorPixelType, C.Vertex.AuthorInstanceType, C.Vertex.AuthorMeshVertexType, C.Vertex.AuthorMeshPixelType, "WorleyResult", "string");
    public static IReadOnlyList<string> Keywords { get; } = Freeze(
        "asm", "asm_fragment", "break", "case", "catch", "cbuffer", "centroid", "class", "column_major", "compile", "const", "const_cast", "continue", "default", "delete", "discard", "do", "dynamic_cast", "else", "enum", "explicit", "export", "extern", "false", "for", "friend", "globallycoherent", "goto", "groupshared", "if", "in", "inline", "inout", "interface", "line", "lineadj", "linear", "namespace", "new", "nointerpolation", "noperspective", "NULL", "operator", "out", "packoffset", "pass", "point", "precise", "private", "protected", "public", "register", "reinterpret_cast", "return", "row_major", "sample", "shared", "signed", "sizeof", "snorm", "static", "static_cast", "struct", "switch", "tbuffer", "technique", "technique10", "template", "this", "throw", "triangle", "triangleadj", "true", "try", "typedef", "typename", "uniform", "union", "unorm", "unsigned", "using", "virtual", "volatile", "while");
    public static IReadOnlyList<string> SlangKeywords { get; } = Freeze("__generic", "__subscript", "associatedtype", "each", "expand", "extension", "get", "import", "interface", "internal", "let", "module", "mutating", "namespace", "operator", "private", "property", "protected", "public", "ref", "set", "this", "typealias", "where");
    internal static IReadOnlyList<string> SlangTypes { get; } = Freeze("Optional");
    internal static IReadOnlyList<string> SlangLiterals { get; } = Freeze("none");
    public static IReadOnlyList<string> Types { get; } = BuildTypes();
    public static IReadOnlyList<string> Intrinsics { get; } = Freeze(
        "abort", "abs", "acos", "all", "AllMemoryBarrier", "AllMemoryBarrierWithGroupSync", "any", "asdouble", "asfloat", "asin", "asint", "asuint", "atan", "atan2", "ceil", "CheckAccessFullyMapped", "clamp", "clip", "cos", "cosh", "countbits", "cross", "D3DCOLORtoUBYTE4", "ddx", "ddx_coarse", "ddx_fine", "ddy", "ddy_coarse", "ddy_fine", "degrees", "determinant", "DeviceMemoryBarrier", "DeviceMemoryBarrierWithGroupSync", "distance", "dot", "dst", "errorf", "EvaluateAttributeAtCentroid", "EvaluateAttributeAtSample", "EvaluateAttributeSnapped", "exp", "exp2", "f16tof32", "f32tof16", "faceforward", "firstbithigh", "firstbitlow", "floor", "fma", "fmod", "frac", "frexp", "fwidth", "GetAttributeAtVertex", "GetRenderTargetSampleCount", "GetRenderTargetSamplePosition", "GroupMemoryBarrier", "GroupMemoryBarrierWithGroupSync", "InterlockedAdd", "InterlockedAnd", "InterlockedCompareExchange", "InterlockedCompareStore", "InterlockedExchange", "InterlockedMax", "InterlockedMin", "InterlockedOr", "InterlockedXor", "isfinite", "isinf", "isnan", "ldexp", "length", "lerp", "lit", "log", "log10", "log2", "mad", "max", "min", "modf", "msad4", "mul", "noise", "normalize", "pow", "printf", "Process2DQuadTessFactorsAvg", "Process2DQuadTessFactorsMax", "Process2DQuadTessFactorsMin", "ProcessIsolineTessFactors", "ProcessQuadTessFactorsAvg", "ProcessQuadTessFactorsMax", "ProcessQuadTessFactorsMin", "ProcessTriTessFactorsAvg", "ProcessTriTessFactorsMax", "ProcessTriTessFactorsMin", "radians", "rcp", "reflect", "refract", "reversebits", "round", "rsqrt", "saturate", "sign", "sin", "sincos", "sinh", "smoothstep", "sqrt", "step", "tan", "tanh", "tex1D", "tex1Dbias", "tex1Dgrad", "tex1Dlod", "tex1Dproj", "tex2D", "tex2Dbias", "tex2Dgrad", "tex2Dlod", "tex2Dproj", "tex3D", "tex3Dbias", "tex3Dgrad", "tex3Dlod", "tex3Dproj", "texCUBE", "texCUBEbias", "texCUBEgrad", "texCUBElod", "texCUBEproj", "transpose", "trunc",
        "WaveActiveAllEqual", "WaveActiveBallot", "WaveActiveBitAnd", "WaveActiveBitOr", "WaveActiveBitXor", "WaveActiveCountBits", "WaveActiveMax", "WaveActiveMin", "WaveActiveProduct", "WaveActiveSum", "WaveAllBitAnd", "WaveAllBitOr", "WaveAllBitXor", "WaveAllEqual", "WaveAnyTrue", "WaveGetLaneCount", "WaveGetLaneIndex", "WaveIsFirstLane", "WaveMatch", "WaveMultiPrefixBitAnd", "WaveMultiPrefixBitOr", "WaveMultiPrefixBitXor", "WaveMultiPrefixCountBits", "WaveMultiPrefixProduct", "WaveMultiPrefixSum", "WavePrefixCountBits", "WavePrefixProduct", "WavePrefixSum", "WaveReadLaneAt", "WaveReadLaneFirst",
        "QuadReadAcrossDiagonal", "QuadReadAcrossX", "QuadReadAcrossY", "QuadReadLaneAt");
    public static IReadOnlyList<string> ObjectMethods { get; } = Freeze(
        "Append", "CalculateLevelOfDetail", "CalculateLevelOfDetailUnclamped", "Consume", "Gather", "GatherAlpha", "GatherBlue", "GatherCmp", "GatherCmpAlpha", "GatherCmpBlue", "GatherCmpGreen", "GatherCmpRed", "GatherGreen", "GatherRed", "GetDimensions", "GetSamplePosition", "Load", "Sample", "SampleBias", "SampleCmp", "SampleCmpLevelZero", "SampleGrad", "SampleLevel", "Store");
    public static IReadOnlyList<string> Semantics { get; } = Freeze(
        "BINORMAL", "BLENDINDICES", "BLENDWEIGHT", "COLOR", "FOG", "NORMAL", "POSITION", "PSIZE", "TANGENT", "TESSFACTOR", "TEXCOORD", "VFACE", "VPOS");
    public static IReadOnlyList<string> AnnotationTags { get; } = Freeze(
        C.Annotation.Bool, C.Annotation.Color, C.Annotation.Range, C.Annotation.Step, C.Annotation.Enum, C.Annotation.Group, C.Annotation.Tooltip, C.Annotation.Hide, C.Annotation.HideIf, C.Annotation.Log, C.Annotation.LogScale, C.Annotation.Labels, C.Annotation.VectorLabel, C.Annotation.LayoutString, C.Annotation.FontFamily, C.Annotation.LetterSpacing, C.Annotation.LineHeight, C.Annotation.TextAlign, C.Annotation.WrapWidth, C.Annotation.TextDirection, C.Annotation.LayoutUnit, C.Annotation.AuthoringResolution, C.Annotation.Media, C.Annotation.LiveAudio, C.Annotation.AudioTexture, C.Annotation.Sampler, C.Annotation.PassTexture, C.Annotation.Pass, C.Annotation.Vertex, "UnityRender");
    public static IReadOnlyList<string> HlslAttributes { get; } = Freeze(
        "allow_uav_condition", "branch", "call", "domain", "earlydepthstencil", "fastopt", "flatten", "forcecase", "instance", "loop", "maxtessfactor", "maxvertexcount", "numthreads", "outputcontrolpoints", "outputtopology", "partitioning", "patchconstantfunc", "rootsignature", "shader", "unroll", "wavesize");
    public static IReadOnlyList<string> EngineRoots { get; } = BuildEngineRoots();
    public static IReadOnlyList<string> StandardLibraryNamespaces { get; } = Freeze(HlsxStandardLibraryRegistry.KnownNamespaces);
    public static IReadOnlyList<string> StandardLibraryMembers { get; } = Freeze(HlsxStandardLibraryRegistry.All.Select(symbol => symbol.Name));
    static IReadOnlyList<string> BuildTypes()
    {
        List<string> types =
        [
            "void", "bool", "int", "uint", "dword", "half", "float", "double", "min10float", "min16float", "min12int", "min16int", "min16uint", "int16_t", "uint16_t", "int32_t", "uint32_t", "int64_t", "uint64_t",
            "matrix", "vector", "InputPatch", "OutputPatch", "PointStream", "LineStream", "TriangleStream", "RayDesc", "BuiltInTriangleIntersectionAttributes",
            "Buffer", "RWBuffer", "ByteAddressBuffer", "RWByteAddressBuffer", "StructuredBuffer", "RWStructuredBuffer", "AppendStructuredBuffer", "ConsumeStructuredBuffer", "ConstantBuffer",
            "Texture1D", "Texture1DArray", "Texture2D", "Texture2DArray", "Texture2DMS", "Texture2DMSArray", "Texture3D", "TextureCube", "TextureCubeArray",
            "RWTexture1D", "RWTexture1DArray", "RWTexture2D", "RWTexture2DArray", "RWTexture3D",
            "RasterizerOrderedBuffer", "RasterizerOrderedByteAddressBuffer", "RasterizerOrderedStructuredBuffer", "RasterizerOrderedTexture1D", "RasterizerOrderedTexture1DArray", "RasterizerOrderedTexture2D", "RasterizerOrderedTexture2DArray", "RasterizerOrderedTexture3D",
            "SamplerState", "SamplerComparisonState", "RaytracingAccelerationStructure"
        ];
        types.AddRange(AuthoringTypes);
        types.AddRange(HlsxStandardLibraryRegistry.PublicTypes.Keys);
        string[] scalarTypes = ["bool", "int", "uint", "half", "float", "double", "min10float", "min16float", "min16int", "min16uint"];
        for(int scalarIndex = 0; scalarIndex < scalarTypes.Length; scalarIndex++)
        {
            string scalar = scalarTypes[scalarIndex];
            for(int size = 2; size <= 4; size++)
                types.Add(scalar + size);
            for(int rows = 2; rows <= 4; rows++)
                for(int columns = 2; columns <= 4; columns++)
                    types.Add(scalar + rows + "x" + columns);
        }
        return Freeze(types);
    }
    static IReadOnlyList<string> BuildEngineRoots()
    {
        HashSet<string> roots = new(StringComparer.Ordinal);
        for(int i = 0; i < ShaderGlobalParamRegistry.ShaderSpecs.Count; i++)
            AddRoot(ShaderGlobalParamRegistry.ShaderSpecs[i].ShaderPath);
        for(int i = 0; i < ShaderDrawParamRegistry.ShaderSpecs.Count; i++)
            AddRoot(ShaderDrawParamRegistry.ShaderSpecs[i].ShaderPath);
        roots.Add("Text");
        roots.Add("Audio");
        roots.Add("Metrics");
        return Freeze(roots);
        void AddRoot(string? path)
        {
            if(string.IsNullOrWhiteSpace(path))
                return;
            int dot = path.IndexOf('.');
            roots.Add(dot < 0 ? path : path.Substring(0, dot));
        }
    }
    static IReadOnlyList<string> Freeze(IEnumerable<string> values)
    {
        string[] result = values.Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value.Trim()).Distinct(StringComparer.Ordinal).OrderBy(value => value, StringComparer.Ordinal).ToArray();
        return new ReadOnlyCollection<string>(result);
    }
    static IReadOnlyList<string> Freeze(params string[] values) => Freeze((IEnumerable<string>)values);
}
