using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.Text;

namespace Hlsx.Cli;

internal static class ShaderInspection
{
    // Source metadata, not native reflection. In particular, the binding map
    // and offsets are the language's source/DX layout, not target descriptors.
    public static object Create(HlsxDocument document)
    {
        HlsxSourceUsageIndex usage = document.Usage;
        return new
        {
            MetadataKind = "source",
            ConventionalPixelEntryPoint = HlsxConventions.Shader.EntryPoint,
            document.ValidFor,
            Parameters = document.Parameters.Select(p => new { p.Name, p.Type, DefaultValue = p.Value, p.IsColor, p.IsBool, p.IsAutomatic, p.Role, p.ByteOffset, p.SizeInBytes, p.HasExplicitRangeHint, p.MinValue, p.MaxValue, p.Step, p.EnumOptions, p.EnumOptionValues, p.Group, p.Hidden, p.IsUsed, p.Unit }).ToArray(),
            Resources = document.Resources.Select(r => new { r.Name, r.Slot, r.Kind, r.DisplayName, r.DefaultAssetPath, r.Hidden }).ToArray(),
            Samplers = document.Samplers.Select(s => new { s.Name, s.Slot, s.IsComparisonSampler, s.Settings }).ToArray(),
            EngineRequirements = new
            {
                Globals = ShaderGlobalParamRegistry.StorageSpecs.Where(s => usage.ReferencesGlobal(s.Id)).Select(s => new { s.Id, s.ShaderPath, StorageName = s.Name, s.HlslType }).ToArray(),
                Draw = ShaderDrawParamRegistry.StorageSpecs.Where(s => usage.ReferencesDraw(s.Id)).Select(s => new { s.Id, s.ShaderPath, StorageName = s.Name, s.HlslType }).ToArray(),
                usage.RuntimeMetrics,
                usage.RequiresAudioRuntime,
                usage.RequiresContinuousRendering,
                AudioFunctions = usage.ReferencedAudioFunctionPaths.OrderBy(s => s, StringComparer.Ordinal).ToArray(),
                MetricFunctions = usage.ReferencedRuntimeMetricFunctionSignatures.OrderBy(s => s, StringComparer.Ordinal).ToArray()
            },
            document.Features,
            document.VertexStage,
            document.MeshStage,
            document.PassGraph.Passes,
            PassTextures = document.PassGraph.Textures,
            TextRequests = HlsxTextPlan.Create(document.Source).Requests
        };
    }
}
