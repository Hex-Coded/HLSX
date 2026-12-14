using Hlsx.Language.AutoParams;
using Hlsx.Language.Text;
using Hlsx.Language.Documentation;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.StandardLibrary;

namespace Hlsx.Language.Editor.Intellisense;

internal static class HlsxStaticCompletionCatalog
{
    static readonly Dictionary<string, string> AttributeHints = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Group"] = "name",
        ["Step"] = "increment",
        ["Range"] = "min, max",
        ["VectorLabel"] = "x, y, z, w",
        ["Enum"] = "option1, option2, ...",
        ["Tooltip"] = "\"text\"",
        ["HideIf"] = "expr"
    };

    static readonly Lazy<IReadOnlyList<HlsxCompletionItem>> RootItems = new(BuildStaticRootCompletions);
    static readonly Lazy<IReadOnlyList<HlsxCompletionItem>> AttributeItems = new(BuildAttributeCompletions);
    static readonly Lazy<Dictionary<string, Lazy<IReadOnlyList<HlsxCompletionItem>?>>> MemberItems = new(BuildMemberIndex);

    internal static IReadOnlyList<HlsxCompletionItem> Root => RootItems.Value;
    internal static IReadOnlyList<HlsxCompletionItem> Attributes => AttributeItems.Value;

    internal static bool TryGetMembers(string parentPath, out IReadOnlyList<HlsxCompletionItem> members)
    {
        if(MemberItems.Value.TryGetValue(parentPath, out Lazy<IReadOnlyList<HlsxCompletionItem>?>? entry) && entry.Value is IReadOnlyList<HlsxCompletionItem> found)
        {
            members = found;
            return true;
        }
        members = [];
        return false;
    }

    static Dictionary<string, Lazy<IReadOnlyList<HlsxCompletionItem>?>> BuildMemberIndex()
    {
        Dictionary<string, Lazy<IReadOnlyList<HlsxCompletionItem>?>> entries = new(StringComparer.Ordinal);
        Add("Text");
        Add("Audio");
        foreach(string name in HlsxStandardLibraryRegistry.KnownNamespaces)
            Add(name);
        foreach(HlsxStandardLibrarySymbol type in HlsxStandardLibraryRegistry.PublicTypes.Values)
            if(type.Hlsl.TrimStart().StartsWith("enum ", StringComparison.Ordinal))
                Add(type.Name);
        foreach(GlobalParamSpec spec in ShaderGlobalParamRegistry.ShaderSpecs)
            AddParents(spec.ShaderPath);
        foreach(GlobalParamSpec spec in ShaderGlobalParamRegistry.Metrics)
            AddParents(spec.ShaderPath);
        foreach(DrawParamSpec spec in ShaderDrawParamRegistry.ShaderSpecs)
            AddParents(spec.ShaderPath);
        foreach(HlsxRuntimeMetricFunctionSpec function in HlsxRuntimeMetricFunctionRegistry.All)
            AddParents(function.Path);
        return entries;

        void Add(string name)
        {
            if(!entries.ContainsKey(name))
                entries.Add(name, new Lazy<IReadOnlyList<HlsxCompletionItem>?>(() => BuildMembers(name)));
        }

        void AddParents(string path)
        {
            for(int dot = path.IndexOf('.'); dot >= 0 && dot < path.Length - 1; dot = path.IndexOf('.', dot + 1))
                Add(path[..dot]);
        }
    }

    static IReadOnlyList<HlsxCompletionItem> BuildStaticRootCompletions()
    {
        List<HlsxCompletionItem> items = [];
        HashSet<string> seen = new(StringComparer.Ordinal);

        void Add(HlsxCompletionItem item)
        {
            if(seen.Add(item.Text))
                items.Add(item);
        }

        for(int i = 0; i < HlsxSyntaxCatalog.SlangKeywords.Count; i++)
        {
            string keyword = HlsxSyntaxCatalog.SlangKeywords[i];
            Add(new HlsxCompletionItem(keyword, keyword, HlsxCompletionKind.Keyword, "slang", "Slang keyword", "Slang 2026 language syntax."));
        }

        for(int i = 0; i < HlsxSyntaxCatalog.Keywords.Count; i++)
        {
            string keyword = HlsxSyntaxCatalog.Keywords[i];
            if(HlsxSyntaxCatalog.SlangKeywords.Contains(keyword))
                continue;
            Add(new HlsxCompletionItem(keyword, keyword, HlsxCompletionKind.Keyword, "hlsl", "HLSL keyword", "HLSL-compatible baseline syntax."));
        }

        for(int i = 0; i < HlsxSyntaxCatalog.Types.Count; i++)
        {
            string type = HlsxSyntaxCatalog.Types[i];
            if(HlsxStandardLibraryRegistry.PublicTypes.ContainsKey(type))
                continue;
            string language = HlsxSyntaxCatalog.AuthoringTypes.Contains(type) ? "hlsx" : "hlsl";
            Add(new HlsxCompletionItem(type, type, HlsxCompletionKind.Type, language, type, type == "string" ? HlsxTextFunctionRegistry.StringSummary : language == "hlsx" ? "HLSX generated authoring type." : "HLSL type."));
        }

        for(int i = 0; i < HlsxSyntaxCatalog.SlangTypes.Count; i++)
        {
            string type = HlsxSyntaxCatalog.SlangTypes[i];
            Add(new HlsxCompletionItem(type, type, HlsxCompletionKind.Type, "slang", type, "Slang 2026 built-in type."));
        }

        for(int i = 0; i < HlsxSyntaxCatalog.SlangLiterals.Count; i++)
        {
            string literal = HlsxSyntaxCatalog.SlangLiterals[i];
            Add(new HlsxCompletionItem(literal, literal, HlsxCompletionKind.Keyword, "slang", literal, "Slang 2026 language literal."));
        }

        for(int i = 0; i < HlsxSyntaxCatalog.Intrinsics.Count; i++)
        {
            string intrinsic = HlsxSyntaxCatalog.Intrinsics[i];
            Add(new HlsxCompletionItem(intrinsic, intrinsic + "(", HlsxCompletionKind.Intrinsic, "hlsl", intrinsic + "(…)"));
        }

        foreach(HlsxStandardLibrarySymbol type in HlsxStandardLibraryRegistry.PublicTypes.Values)
            Add(ToStandardLibraryCompletion(type));

        foreach(string root in HlsxSyntaxCatalog.StandardLibraryNamespaces)
            Add(new HlsxCompletionItem(root, root, HlsxCompletionKind.Namespace, "hlsx", root, "HLSX standard-library namespace."));

        Add(new HlsxCompletionItem("Text", "Text", HlsxCompletionKind.Namespace, "hlsx", "Text", "HLSX host-backed text functions."));
        Add(new HlsxCompletionItem("Audio", "Audio", HlsxCompletionKind.Namespace, "hlsx", "Audio", "HLSX live audio namespace."));
        Add(new HlsxCompletionItem(HlsxMetricPathNames.DisplayRoot, HlsxMetricPathNames.DisplayRoot, HlsxCompletionKind.Namespace, "hlsx", HlsxMetricPathNames.DisplayRoot, "HLSX runtime metrics namespace."));

        foreach(GlobalParamSpec spec in ShaderGlobalParamRegistry.ShaderSpecs)
        {
            if(spec.ShaderPath.IndexOf('.') >= 0)
                continue;
            HlsxDocumentation documentation = HlsxEngineDocumentationRegistry.Get(spec);
            Add(new HlsxCompletionItem(spec.ShaderPath, spec.ShaderPath, HlsxCompletionKind.Variable, "hlsx", spec.HlslType + " " + spec.ShaderPath, HlsxDocumentationText.ToPlainText(spec.ShaderPath, spec.HlslType, documentation)));
        }

        foreach(DrawParamSpec spec in ShaderDrawParamRegistry.ShaderSpecs)
        {
            if(spec.ShaderPath.IndexOf('.') >= 0)
                continue;
            HlsxDocumentation documentation = HlsxEngineDocumentationRegistry.Get(spec);
            Add(new HlsxCompletionItem(spec.ShaderPath, spec.ShaderPath, HlsxCompletionKind.Variable, "hlsx", spec.HlslType + " " + spec.ShaderPath, HlsxDocumentationText.ToPlainText(spec.ShaderPath, spec.HlslType, documentation)));
        }

        // Dotted engine paths also expose their root as a completion candidate.
        // Add these after scalar values so Time keeps its existing variable signature.
        foreach(string root in HlsxSyntaxCatalog.EngineRoots)
            Add(new HlsxCompletionItem(root, root, HlsxCompletionKind.Namespace, "hlsx", root, "HLSX engine namespace."));

        return items.ToArray();
    }

    static IReadOnlyList<HlsxCompletionItem>? BuildMembers(string parentPath)
    {
        if(string.Equals(parentPath, "Text", StringComparison.Ordinal))
            return HlsxTextFunctionRegistry.All.GroupBy(function => function.Name).Select(group =>
            {
                HlsxTextFunctionSpec function = group.First();
                return new HlsxCompletionItem(function.Name, function.Name + "(", HlsxCompletionKind.Function, "hlsx", function.Signature, HlsxDocumentationText.ToPlainText(function.Path, function.ReturnType, function.Documentation));
            }).ToArray();

        if(string.Equals(parentPath, "Audio", StringComparison.Ordinal))
            return BuildAudioMembers();

        if(parentPath.StartsWith(HlsxMetricPathNames.DisplayRoot, StringComparison.Ordinal))
        {
            List<HlsxCompletionItem> metrics = BuildMetricMembers(parentPath);
            if(metrics.Count > 0)
                return metrics;
        }

        if(HlsxStandardLibraryRegistry.PublicTypes.TryGetValue(parentPath, out HlsxStandardLibrarySymbol? publicType) && publicType.Hlsl.TrimStart().StartsWith("enum ", StringComparison.Ordinal))
        {
            return HlsxStandardLibraryTypeMembers.ReadEnumMembers(publicType.Hlsl, publicType.Name).Select(name => new HlsxCompletionItem(name, name, HlsxCompletionKind.Field, "hlsx", publicType.Name + "." + name, "Standard-library enum value.")).ToArray();
        }

        if(HlsxStandardLibraryRegistry.IsKnownNamespace(parentPath))
        {
            List<HlsxCompletionItem> members = HlsxStandardLibraryRegistry.All.Where(symbol => symbol.Kind != HlsxStandardLibrarySymbolKind.Type && string.Equals(symbol.NamespaceName, parentPath, StringComparison.Ordinal)).Select(ToStandardLibraryCompletion).ToList();
            // Engine values and library functions can share a root (for example, Rand).
            HashSet<string> seen = new(members.Select(item => item.Text), StringComparer.Ordinal);
            foreach(HlsxCompletionItem member in BuildEnginePathMembers(parentPath))
                if(seen.Add(member.Text))
                    members.Add(member);
            return members;
        }

        List<HlsxCompletionItem> engine = BuildEnginePathMembers(parentPath);
        if(engine.Count > 0)
            return engine;

        return null;
    }

    static List<HlsxCompletionItem> BuildAudioMembers()
    {
        List<HlsxCompletionItem> items = [];
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach(GlobalParamSpec spec in ShaderGlobalParamRegistry.Audio)
        {
            if(!seen.Add(spec.MemberName))
                continue;
            HlsxDocumentation documentation = HlsxMetricDocumentationSemantics.Resolve(spec, HlsxEngineDocumentationRegistry.Get(spec));
            items.Add(new HlsxCompletionItem(spec.MemberName, spec.MemberName, HlsxCompletionKind.Variable, "hlsx", spec.HlslType + " " + spec.ShaderPath, HlsxDocumentationText.ToPlainText(spec.ShaderPath, spec.HlslType, documentation)));
        }
        foreach(HlsxRuntimeAudioFunctionSpec function in HlsxRuntimeAudioFunctionRegistry.All)
        {
            if(!seen.Add(function.Name))
                continue;
            items.Add(new HlsxCompletionItem(function.Name, function.Name + "(", HlsxCompletionKind.Function, "hlsx", function.Signature, HlsxDocumentationText.ToPlainText(function.Path, function.ReturnType, function.Documentation)));
        }
        return items.OrderBy(item => item.Text, StringComparer.Ordinal).ToList();
    }

    static List<HlsxCompletionItem> BuildMetricMembers(string parentPath)
    {
        Dictionary<string, HlsxCompletionItem> children = new(StringComparer.Ordinal);
        foreach(GlobalParamSpec spec in ShaderGlobalParamRegistry.Metrics)
            AddPathChild(children, parentPath, spec.ShaderPath, spec.HlslType, false, HlsxEngineDocumentationRegistry.Get(spec));
        foreach(HlsxRuntimeMetricFunctionSpec function in HlsxRuntimeMetricFunctionRegistry.All)
            AddPathChild(children, parentPath, function.Path, function.ReturnType, true, function.Documentation, function.Signature);
        return children.Values.OrderBy(item => item.Text, StringComparer.Ordinal).ToList();
    }

    static List<HlsxCompletionItem> BuildEnginePathMembers(string parentPath)
    {
        Dictionary<string, HlsxCompletionItem> children = new(StringComparer.Ordinal);
        foreach(GlobalParamSpec spec in ShaderGlobalParamRegistry.ShaderSpecs)
            AddPathChild(children, parentPath, spec.ShaderPath, spec.HlslType, false, HlsxEngineDocumentationRegistry.Get(spec));
        foreach(DrawParamSpec spec in ShaderDrawParamRegistry.ShaderSpecs)
            AddPathChild(children, parentPath, spec.ShaderPath, spec.HlslType, false, HlsxEngineDocumentationRegistry.Get(spec));
        return children.Values.OrderBy(item => item.Text, StringComparer.Ordinal).ToList();
    }

    static void AddPathChild(Dictionary<string, HlsxCompletionItem> children, string parentPath, string fullPath, string type, bool function, HlsxDocumentation documentation, string signature = "")
    {
        if(fullPath.Length <= parentPath.Length || fullPath[parentPath.Length] != '.' || !fullPath.StartsWith(parentPath, StringComparison.Ordinal))
            return;
        string remainder = fullPath[(parentPath.Length + 1)..];
        if(remainder.Length == 0)
            return;
        int dot = remainder.IndexOf('.');
        if(dot >= 0)
        {
            string group = remainder[..dot];
            children[group] = new HlsxCompletionItem(group, group, HlsxCompletionKind.Namespace, "hlsx", parentPath + "." + group, "HLSX namespace.");
            return;
        }
        string insert = function ? remainder + "(" : remainder;
        string displaySignature = function && signature.Length > 0 ? signature : type + " " + fullPath;
        children[remainder] = new HlsxCompletionItem(remainder, insert, function ? HlsxCompletionKind.Function : HlsxCompletionKind.Variable, "hlsx", displaySignature, HlsxDocumentationText.ToPlainText(fullPath, type, documentation));
    }

    static HlsxCompletionItem ToStandardLibraryCompletion(HlsxStandardLibrarySymbol symbol)
    {
        string insert = symbol.Kind == HlsxStandardLibrarySymbolKind.Function ? symbol.Name + "(" : symbol.Name;
        HlsxCompletionKind kind = symbol.Kind switch
        {
            HlsxStandardLibrarySymbolKind.Function => HlsxCompletionKind.Function,
            HlsxStandardLibrarySymbolKind.Type => HlsxCompletionKind.Type,
            _ => HlsxCompletionKind.Variable
        };
        string documentation = HlsxDocumentationText.ToPlainText(symbol.Path, symbol.DisplaySignature, symbol.Documentation, includeExample: true);
        return new HlsxCompletionItem(symbol.Name, insert, kind, "hlsx", symbol.DisplaySignature, HlsxStandardLibraryApplicabilityText.Append(documentation, symbol));
    }

    static List<HlsxCompletionItem> BuildAttributeCompletions()
    {
        List<HlsxCompletionItem> items = [];
        foreach(string tag in HlsxSyntaxCatalog.AnnotationTags)
        {
            bool hasHint = AttributeHints.TryGetValue(tag, out string? hint);
            string insert = hasHint ? tag + "(|cursor|)]" : tag + "]";
            string signature = hasHint ? tag + "(" + hint + ")" : tag;
            items.Add(new HlsxCompletionItem(tag, insert, HlsxCompletionKind.Attribute, "hlsx", signature, "HLSX authoring metadata."));
        }
        return items;
    }

}
