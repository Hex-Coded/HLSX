namespace Hlsx.Language.AutoParams;
public static class HlsxGlobalPathRewriter
{
    readonly struct RewriteRule
    {
        public string ShaderPath { get; }
        public string Replacement { get; }
        public bool AllowMemberAccess { get; }
        public bool AllowScalarSwizzle { get; }
        public RewriteRule(string shaderPath, string replacement, bool allowMemberAccess = false, bool allowScalarSwizzle = false)
        {
            ShaderPath = shaderPath ?? "";
            Replacement = replacement ?? "";
            AllowMemberAccess = allowMemberAccess;
            AllowScalarSwizzle = allowScalarSwizzle;
        }
    }
    public static string RewriteGlobalsToStorageNames(string source)
    {
        if(string.IsNullOrWhiteSpace(source))
            return source ?? "";
        List<RewriteRule> rules = BuildRewriteRules(static spec => spec.Name);
        AddDrawStorageRules(rules);
        return ApplyRules(source, rules);
    }
    public static string RewriteGlobalsToStorageNames(string source, HlsxSourceUsageIndex? usage)
    {
        if(string.IsNullOrWhiteSpace(source))
            return source ?? "";
        usage ??= HlsxSourceUsageIndex.Build(source);
        List<RewriteRule> rules = BuildRewriteRules(static spec => spec.Name, usage);
        AddDrawStorageRules(rules, usage);
        return ApplyRules(source, rules);
    }
    public static string RewriteGlobals(string source, Func<GlobalParamSpec, string> replacementFactory)
    {
        if(string.IsNullOrWhiteSpace(source))
            return source ?? "";
        if(replacementFactory == null)
            throw new ArgumentNullException(nameof(replacementFactory));
        return ApplyRules(source, BuildRewriteRules(replacementFactory));
    }
    public static string RewriteGlobals(string source, Func<GlobalParamSpec, string> replacementFactory, HlsxSourceUsageIndex? usage)
    {
        if(string.IsNullOrWhiteSpace(source))
            return source ?? "";
        if(replacementFactory == null)
            throw new ArgumentNullException(nameof(replacementFactory));
        usage ??= HlsxSourceUsageIndex.Build(source);
        return ApplyRules(source, BuildRewriteRules(replacementFactory, usage));
    }
    public static bool SourceReferencesGlobalPath(string source, string shaderPath)
    {
        if(string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(shaderPath))
            return false;
        return HlsxSourceIdentifierRewriter.SourceReferencesPath(source, shaderPath);
    }
    public static bool SourceReferencesGlobal(string source, GlobalParamSpec spec)
    {
        if(string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(spec.ShaderPath))
            return false;
        return SourceReferencesRegisteredPath(source, spec.ShaderPath, spec.HlslType);
    }
    internal static bool SourceReferencesRegisteredPath(string source, string shaderPath, string hlslType)
    {
        if(HlsxSourceIdentifierRewriter.SourceReferencesPath(source, shaderPath, HlsxEngineValuePaths.AllowsPathMemberAccess(hlslType)))
            return true;
        if(!HlsxEngineValuePaths.AllowsScalarSwizzle(hlslType))
            return false;
        IReadOnlyList<string> suffixes = HlsxEngineValuePaths.ScalarSwizzleSuffixes;
        for(int i = 0; i < suffixes.Count; i++)
            if(HlsxSourceIdentifierRewriter.SourceReferencesPath(source, shaderPath + suffixes[i]))
                return true;
        return false;
    }
    internal static bool SourceReferencesRegisteredPathInCode(string codeOnlySource, string shaderPath, string hlslType)
    {
        if(!MayContainPathRoot(codeOnlySource, shaderPath))
            return false;
        if(HlsxSourceIdentifierRewriter.SourceReferencesPathInCode(codeOnlySource, shaderPath, HlsxEngineValuePaths.AllowsPathMemberAccess(hlslType)))
            return true;
        if(!HlsxEngineValuePaths.AllowsScalarSwizzle(hlslType))
            return false;
        IReadOnlyList<string> suffixes = HlsxEngineValuePaths.ScalarSwizzleSuffixes;
        for(int i = 0; i < suffixes.Count; i++)
            if(HlsxSourceIdentifierRewriter.SourceReferencesPathInCode(codeOnlySource, shaderPath + suffixes[i], allowMemberAccess: false))
                return true;
        return false;
    }
    static bool MayContainPathRoot(string source, string shaderPath)
    {
        if(string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(shaderPath))
            return false;
        int dot = shaderPath.IndexOf('.');
        string root = dot < 0 ? shaderPath : shaderPath[..dot];
        return source.IndexOf(root, StringComparison.Ordinal) >= 0;
    }
    static void AddDrawStorageRules(List<RewriteRule> rules)
    {
        for(int i = 0; i < ShaderDrawParamRegistry.ShaderSpecs.Count; i++)
        {
            DrawParamSpec spec = ShaderDrawParamRegistry.ShaderSpecs[i];
            if(string.Equals(spec.ShaderPath, spec.Name, StringComparison.Ordinal))
                continue;
            rules.Add(new RewriteRule(spec.ShaderPath, spec.Name, HlsxEngineValuePaths.AllowsPathMemberAccess(spec.HlslType), HlsxEngineValuePaths.AllowsScalarSwizzle(spec.HlslType)));
        }
    }
    static void AddDrawStorageRules(List<RewriteRule> rules, HlsxSourceUsageIndex usage)
    {
        foreach(DrawParamId id in usage.ReferencedDrawIds)
        {
            if(!ShaderDrawParamRegistry.TryGetSpec(id, out DrawParamSpec spec))
                continue;
            if(string.Equals(spec.ShaderPath, spec.Name, StringComparison.Ordinal))
                continue;
            rules.Add(new RewriteRule(spec.ShaderPath, spec.Name, HlsxEngineValuePaths.AllowsPathMemberAccess(spec.HlslType), HlsxEngineValuePaths.AllowsScalarSwizzle(spec.HlslType)));
        }
    }
    static string ApplyRules(string source, List<RewriteRule> rules)
    {
        rules.Sort((a, b) => b.ShaderPath.Length.CompareTo(a.ShaderPath.Length));
        string result = source;
        for(int i = 0; i < rules.Count; i++)
        {
            RewriteRule rule = rules[i];
            if(rule.AllowScalarSwizzle)
                result = RewriteScalarSwizzles(result, rule.ShaderPath, rule.Replacement);
            result = HlsxSourceIdentifierRewriter.ReplacePath(result, rule.ShaderPath, rule.Replacement, rule.AllowMemberAccess);
        }
        return result;
    }
    static string RewriteScalarSwizzles(string source, string shaderPath, string replacement)
    {
        IReadOnlyList<string> suffixes = HlsxEngineValuePaths.ScalarSwizzleSuffixes;
        string result = source;
        for(int i = suffixes.Count - 1; i >= 0; i--)
            result = HlsxSourceIdentifierRewriter.ReplacePath(result, shaderPath + suffixes[i], replacement + suffixes[i]);
        return result;
    }
    static List<RewriteRule> BuildRewriteRules(Func<GlobalParamSpec, string> replacementFactory)
    {
        List<RewriteRule> rules = [];
        HashSet<string> addedPaths = new(StringComparer.Ordinal);
        for(int i = 0; i < ShaderGlobalParamRegistry.ShaderSpecs.Count; i++)
        {
            GlobalParamSpec spec = ShaderGlobalParamRegistry.ShaderSpecs[i];
            if(string.IsNullOrWhiteSpace(spec.ShaderPath))
                continue;
            string replacement = replacementFactory(spec);
            AddRewriteRule(rules, addedPaths, spec.ShaderPath, replacement, HlsxEngineValuePaths.AllowsPathMemberAccess(spec.HlslType), HlsxEngineValuePaths.AllowsScalarSwizzle(spec.HlslType));
        }
        return rules;
    }
    static List<RewriteRule> BuildRewriteRules(Func<GlobalParamSpec, string> replacementFactory, HlsxSourceUsageIndex usage)
    {
        List<RewriteRule> rules = [];
        HashSet<string> addedPaths = new(StringComparer.Ordinal);
        foreach(GlobalParamId id in usage.ReferencedGlobalIds)
        {
            if(!ShaderGlobalParamRegistry.TryGetSpec(id, out GlobalParamSpec spec) || string.IsNullOrWhiteSpace(spec.ShaderPath))
                continue;
            string replacement = replacementFactory(spec);
            AddRewriteRule(rules, addedPaths, spec.ShaderPath, replacement, HlsxEngineValuePaths.AllowsPathMemberAccess(spec.HlslType), HlsxEngineValuePaths.AllowsScalarSwizzle(spec.HlslType));
        }
        return rules;
    }
    static void AddRewriteRule(List<RewriteRule> rules, HashSet<string> addedPaths, string shaderPath, string replacement, bool allowMemberAccess = false, bool allowScalarSwizzle = false)
    {
        if(string.IsNullOrWhiteSpace(shaderPath) || string.IsNullOrWhiteSpace(replacement))
            return;
        if(string.Equals(shaderPath, replacement, StringComparison.Ordinal))
            return;
        if(!addedPaths.Add(shaderPath))
            return;
        rules.Add(new RewriteRule(shaderPath, replacement, allowMemberAccess, allowScalarSwizzle));
    }
}

