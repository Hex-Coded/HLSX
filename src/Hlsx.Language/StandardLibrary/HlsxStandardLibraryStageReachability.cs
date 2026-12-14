using Hlsx.Language.Analysis;
using Hlsx.Language.Multipass;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.Vertex;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;

namespace Hlsx.Language.StandardLibrary;

internal static class HlsxStandardLibraryStageReachability
{
    public static IReadOnlyList<HlsxStandardLibraryStageFunction> Analyze(HlsxSourceSnapshot snapshot, HlsxPassGraph passGraph, HlsxVertexDeclaration? vertexStage)
    {
        return Analyze(snapshot, passGraph, vertexStage, null, HlsxShaderStageMask.None);
    }

    public static IReadOnlyList<HlsxStandardLibraryStageFunction> Analyze(HlsxSourceSnapshot snapshot, string entryPoint, HlsxShaderStageMask stage) => Analyze(snapshot, HlsxPassGraph.Empty, null, entryPoint, stage);

    static IReadOnlyList<HlsxStandardLibraryStageFunction> Analyze(HlsxSourceSnapshot snapshot, HlsxPassGraph passGraph, HlsxVertexDeclaration? vertexStage, string? entryPoint, HlsxShaderStageMask stage)
    {
        List<HlsxStandardLibraryStageFunction> functions = BuildCallGraph(snapshot, false, out var byName, out var byQualifiedName);
        if(functions.Count > 0)
            PropagateStages(byName, byQualifiedName, passGraph, vertexStage, entryPoint, stage);
        return functions;
    }

    internal static IReadOnlyList<HlsxStandardLibraryStageFunction> BuildDependencyGraph(HlsxSourceSnapshot snapshot) => BuildCallGraph(snapshot, true, out _, out _);

    static List<HlsxStandardLibraryStageFunction> ParseFunctions(HlsxSourceSnapshot snapshot)
    {
        string code = snapshot.CodeMask;
        IReadOnlyList<HlsxSourceNamespaceScope> namespaceScopes = HlsxSourceNamespaceFacts.FindScopes(code);
        int[] braceDepthMap = HlsxSourceNamespaceFacts.BuildBraceDepthMap(code);
        List<HlsxStandardLibraryStageFunction> functions = [];
        for(int open = code.IndexOf('('); open >= 0; open = code.IndexOf('(', open + 1))
        {
            if(!HlsxSourceNamespaceFacts.TryGetDeclarationNamespace(namespaceScopes, braceDepthMap, open, out string namespaceName) || !HlsxSourceFunctionFacts.TryReadDeclaration(code, open, out HlsxSourceFunctionDeclaration? declaration) || declaration == null)
                continue;
            functions.Add(new HlsxStandardLibraryStageFunction(declaration, namespaceName));
            open = System.Math.Max(open, declaration.BodyClose);
        }
        return functions;
    }

    static List<HlsxStandardLibraryStageFunction> BuildCallGraph(HlsxSourceSnapshot snapshot, bool includeUnresolvedOverloads, out IReadOnlyDictionary<string, List<HlsxStandardLibraryStageFunction>> byName, out IReadOnlyDictionary<string, List<HlsxStandardLibraryStageFunction>> byQualifiedName)
    {
        List<HlsxStandardLibraryStageFunction> functions = ParseFunctions(snapshot);
        HlsxSourceCallResolver resolver = new(functions);
        byName = resolver.ByName;
        byQualifiedName = resolver.ByQualifiedName;
        for(int i = 0; i < functions.Count; i++)
            resolver.BuildCallEdges(snapshot.CodeMask, functions[i], includeUnresolvedOverloads);
        return functions;
    }

    static void PropagateStages(IReadOnlyDictionary<string, List<HlsxStandardLibraryStageFunction>> byName, IReadOnlyDictionary<string, List<HlsxStandardLibraryStageFunction>> byQualifiedName, HlsxPassGraph passGraph, HlsxVertexDeclaration? vertexStage, string? entryPoint, HlsxShaderStageMask stage)
    {
        Queue<HlsxStandardLibraryStageFunction> queue = new();
        if(entryPoint != null)
            MarkRoots(byQualifiedName, byQualifiedName, entryPoint, stage, queue);
        else
        {
            MarkRoots(byName, byQualifiedName, C.Shader.EntryPoint, HlsxShaderStageMask.Pixel, queue);
            for(int i = 0; i < passGraph.Passes.Count; i++)
                MarkRoots(byName, byQualifiedName, passGraph.Passes[i].EntryPoint, HlsxShaderStageMask.Pixel, queue);
            if(vertexStage != null)
                MarkRoots(byName, byQualifiedName, vertexStage.EntryPoint, HlsxShaderStageMask.Vertex, queue);
        }
        while(queue.Count > 0)
        {
            HlsxStandardLibraryStageFunction caller = queue.Dequeue();
            for(int i = 0; i < caller.Callees.Count; i++)
            {
                HlsxStandardLibraryStageFunction callee = caller.Callees[i];
                HlsxShaderStageMask combined = callee.Stages | caller.Stages;
                if(combined == callee.Stages)
                    continue;
                callee.Stages = combined;
                queue.Enqueue(callee);
            }
        }
    }

    static void MarkRoots(IReadOnlyDictionary<string, List<HlsxStandardLibraryStageFunction>> byName, IReadOnlyDictionary<string, List<HlsxStandardLibraryStageFunction>> byQualifiedName, string name, HlsxShaderStageMask stage, Queue<HlsxStandardLibraryStageFunction> queue)
    {
        if(string.IsNullOrWhiteSpace(name))
            return;
        string normalized = NormalizeQualifiedName(name);
        IReadOnlyDictionary<string, List<HlsxStandardLibraryStageFunction>> index = normalized.IndexOf('.') >= 0 ? byQualifiedName : byName;
        if(!index.TryGetValue(normalized, out List<HlsxStandardLibraryStageFunction>? functions))
            return;
        for(int i = 0; i < functions.Count; i++)
        {
            HlsxStandardLibraryStageFunction function = functions[i];
            HlsxShaderStageMask combined = function.Stages | stage;
            if(combined == function.Stages)
                continue;
            function.Stages = combined;
            queue.Enqueue(function);
        }
    }

    static string NormalizeQualifiedName(string name) => name.Replace("::", ".");
}
