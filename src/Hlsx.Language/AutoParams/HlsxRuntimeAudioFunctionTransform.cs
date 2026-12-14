using System.Text;
using Hlsx.Language.ShaderLanguage;
namespace Hlsx.Language.AutoParams;
internal static class HlsxRuntimeAudioFunctionTransform
{
    public static bool SourceReferencesAny(string? source)
    {
        if(!HlsxSourceFastPrefilter.ContainsPathRoot(source, "Audio"))
            return false;
        return HlsxQualifiedFunctionTransform.Rewrite(source ?? "", HlsxRuntimeAudioFunctionRegistry.All, null, static spec => spec.Path, static spec => spec.HelperName, replace: false, out _, out _);
    }

    public static bool SourceReferences(string? source, HlsxRuntimeAudioFunctionSpec spec)
    {
        if(spec == null || string.IsNullOrWhiteSpace(source) || !HlsxSourceFastPrefilter.ContainsPathRoot(source, "Audio"))
            return false;
        return HlsxQualifiedFunctionTransform.Rewrite(source!, HlsxRuntimeAudioFunctionRegistry.All, spec, static candidate => candidate.Path, static candidate => candidate.HelperName, replace: false, out _, out _);
    }

    internal static HashSet<string> FindReferencedPaths(string? source)
    {
        if(!HlsxSourceFastPrefilter.ContainsPathRoot(source, "Audio"))
            return new HashSet<string>(StringComparer.Ordinal);

        _ = HlsxQualifiedFunctionTransform.Rewrite(source ?? "", HlsxRuntimeAudioFunctionRegistry.All, null, static spec => spec.Path, static spec => spec.HelperName, replace: false, out _, out HashSet<HlsxRuntimeAudioFunctionSpec> usedFunctions);
        return CollectPaths(usedFunctions);
    }

    internal static void ValidateRuntimeBindings(string? source, bool requiresAudioRuntime)
    {
        if(!requiresAudioRuntime)
            return;

        string bindingSource = source ?? "";
        if(HlsxRegisterSyntax.ContainsDefaultSpaceRegister(bindingSource, 't', 125))
            throw new InvalidOperationException("The default Audio.* runtime, including Audio.Wave, reserves register(t125); move the user-declared resource to another slot.");
        if(HlsxRegisterSyntax.ContainsDefaultSpaceRegister(bindingSource, 't', 127))
            throw new InvalidOperationException("The default Audio.* runtime reserves register(t127); move the user-declared resource to another slot.");
        if(HlsxRegisterSyntax.ContainsDefaultSpaceRegister(bindingSource, 's', 15))
            throw new InvalidOperationException("The default Audio.* runtime reserves register(s15); move the user-declared sampler to another slot.");
    }

    public static string Rewrite(string? source, out bool usesAudioFunctions)
    {
        string input = source ?? "";
        if(!HlsxSourceFastPrefilter.ContainsPathRoot(input, "Audio"))
        {
            usesAudioFunctions = false;
            return input;
        }

        _ = HlsxQualifiedFunctionTransform.Rewrite(input, HlsxRuntimeAudioFunctionRegistry.All, null, static spec => spec.Path, static spec => spec.HelperName, replace: true, out string rewritten, out HashSet<HlsxRuntimeAudioFunctionSpec> usedFunctions);
        HashSet<string> usedPaths = CollectPaths(usedFunctions);
        usesAudioFunctions = usedPaths.Count > 0;

        if(!usesAudioFunctions)
            return input;

        bool usesSpectrum = HlsxRuntimeAudioFunctionRegistry.UsesSpectrum(usedPaths);
        bool usesWaveform = HlsxRuntimeAudioFunctionRegistry.UsesWaveform(usedPaths);

        if(usesSpectrum && HlsxRegisterSyntax.ContainsDefaultSpaceRegister(input, 't', 127))
            throw new InvalidOperationException("Texture-backed Audio.Sample*, Audio.Bar*, and Audio.VisualBar helpers reserve register(t127); move the user-declared resource to another slot.");
        if(usesWaveform && HlsxRegisterSyntax.ContainsDefaultSpaceRegister(input, 't', 125))
            throw new InvalidOperationException("Audio.Wave reserves register(t125); move the user-declared resource to another slot.");
        if(HlsxRegisterSyntax.ContainsDefaultSpaceRegister(input, 's', 15))
            throw new InvalidOperationException("Texture-backed Audio.* helpers reserve register(s15); move the user-declared sampler to another slot.");

        return HlsxRuntimeAudioFunctionRegistry.BuildRuntimeHlsl(usedPaths).TrimEnd() + Environment.NewLine + Environment.NewLine + rewritten;
    }

    static HashSet<string> CollectPaths(HashSet<HlsxRuntimeAudioFunctionSpec> usedFunctions)
    {
        HashSet<string> usedPaths = new(StringComparer.Ordinal);
        foreach(HlsxRuntimeAudioFunctionSpec spec in usedFunctions)
            _ = usedPaths.Add(spec.Path);
        return usedPaths;
    }
}
