using System.Globalization;
using System.Text.RegularExpressions;
using Hlsx.Language.Compilation;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.ShaderLanguage;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;
namespace Hlsx.Language.Materials;
public static class HlsxSamplerParser
{
    const int ParseCacheCapacity = 256;
    static readonly HlsxParseCache<IReadOnlyList<HlsxSamplerDeclaration>> Cache = new(static declarations => declarations, ParseCacheCapacity);
    public static IReadOnlyList<HlsxSamplerDeclaration> GetOrParse(string? hlsl)
    {
        if(string.IsNullOrWhiteSpace(hlsl))
            return Array.Empty<HlsxSamplerDeclaration>();
        return Cache.GetOrParse(hlsl, static source => ParseCore(source, diagnostics: null));
    }
    public static IReadOnlyList<HlsxSamplerDeclaration> Parse(string? hlsl, ICollection<HlsxDiagnostic>? diagnostics = null)
    {
        if(string.IsNullOrWhiteSpace(hlsl))
            return Array.Empty<HlsxSamplerDeclaration>();
        return ParseCore(hlsl, diagnostics);
    }
    public static void EvictParseCache() => Cache.Evict();
    static IReadOnlyList<HlsxSamplerDeclaration> ParseCore(string hlsl, ICollection<HlsxDiagnostic>? diagnostics)
    {
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(hlsl);
        string codeOnly = snapshot.CodeMask;
        List<HlsxSamplerDeclaration> result = [];
        HashSet<string> names = new(StringComparer.Ordinal);
        HashSet<int> slots = [];
        MatchCollection matches = HlsxSourcePatterns.SamplerDeclRegex.Matches(codeOnly);
        for(int i = 0; i < matches.Count; i++)
        {
            Match match = matches[i];
            if(!snapshot.IsTopLevelPosition(match.Index) || !snapshot.IsExecutableRange(match.Index, match.Length) || !HlsxRegisterSyntax.IsDefaultSpace(match))
                continue;
            string name = match.Groups["name"].Value;
            if(!int.TryParse(match.Groups["slot"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int slot))
                continue;
            bool isComparisonSampler = string.Equals(match.Groups["type"].Value, "SamplerComparisonState", StringComparison.OrdinalIgnoreCase);
            string comment = snapshot.GetTrailingLineComment(match.Index + match.Length);
            if(!names.Add(name))
                AddWarning(diagnostics, HlsxDiagnosticCodes.DuplicateSamplerName, $"Duplicate sampler name '{name}'.", hlsl, match.Index, match.Length, name);
            if(!slots.Add(slot))
                AddWarning(diagnostics, HlsxDiagnosticCodes.DuplicateSamplerSlot, $"Multiple sampler declarations use register s{slot}. The last declaration wins at runtime.", hlsl, match.Index, match.Length, name);
            HlsxSamplerSettings settings = ParseSettings(comment, name, hlsl, match.Index, diagnostics);
            result.Add(new HlsxSamplerDeclaration
            {
                Name = name,
                Slot = slot,
                IsComparisonSampler = isComparisonSampler,
                Settings = settings,
                OriginalComment = comment,
                SourceOrder = match.Index
            });
        }
        return result.Count == 0 ? Array.Empty<HlsxSamplerDeclaration>() : Array.AsReadOnly(result.ToArray());
    }
    static HlsxSamplerSettings ParseSettings(string comment, string samplerName, string source, int declarationIndex, ICollection<HlsxDiagnostic>? diagnostics)
    {
        List<HlsxAnnotationTag> tags = HlsxAnnotationReader.ReadTags(comment);
        HlsxAnnotationTag samplerTag = default;
        bool found = false;
        for(int i = 0; i < tags.Count; i++)
        {
            if(!tags[i].Is(C.Annotation.Sampler))
                continue;
            samplerTag = tags[i];
            found = true;
            break;
        }
        if(!found || !samplerTag.HasArgs || string.IsNullOrWhiteSpace(samplerTag.Args))
            return HlsxSamplerSettings.Default;
        Dictionary<string, string> values = new(StringComparer.OrdinalIgnoreCase);
        List<string> items = HlsxAnnotationReader.SplitCsvItems(samplerTag.Args);
        for(int i = 0; i < items.Count; i++)
        {
            string item = items[i];
            int equalsIndex = item.IndexOf('=');
            if(equalsIndex <= 0 || equalsIndex >= item.Length - 1)
            {
                AddInvalidAnnotationWarning(diagnostics, source, declarationIndex, samplerName, $"Expected key=value but found '{item}'.");
                continue;
            }
            string key = item[..equalsIndex].Trim();
            string value = HlsxAnnotationReader.TrimOptionalQuotes(item[(equalsIndex + 1)..]);
            if(string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value))
            {
                AddInvalidAnnotationWarning(diagnostics, source, declarationIndex, samplerName, $"Invalid sampler option '{item}'.");
                continue;
            }
            if(values.ContainsKey(key))
                AddInvalidAnnotationWarning(diagnostics, source, declarationIndex, samplerName, $"Sampler option '{key}' was specified more than once. The last value wins.");
            values[key] = value;
        }
        HlsxSamplerFilter filter = HlsxSamplerSettings.Default.Filter;
        HlsxSamplerAddressMode addressU = HlsxSamplerSettings.Default.AddressU;
        HlsxSamplerAddressMode addressV = HlsxSamplerSettings.Default.AddressV;
        HlsxSamplerAddressMode addressW = HlsxSamplerSettings.Default.AddressW;
        int maxAnisotropy = HlsxSamplerSettings.Default.MaxAnisotropy;
        float mipLodBias = HlsxSamplerSettings.Default.MipLodBias;
        float minLod = HlsxSamplerSettings.Default.MinLod;
        float maxLod = HlsxSamplerSettings.Default.MaxLod;
        HlsxSamplerComparisonFunction comparison = HlsxSamplerSettings.Default.ComparisonFunction;
        if(TryGet(values, "Filter", out string filterRaw))
        {
            if(!TryParseFilter(filterRaw, out filter))
            {
                AddInvalidValueWarning(diagnostics, source, declarationIndex, samplerName, "Filter", filterRaw);
                filter = HlsxSamplerSettings.Default.Filter;
            }
        }
        if(TryGet(values, "Address", out string addressRaw))
        {
            if(TryParseAddress(addressRaw, out HlsxSamplerAddressMode address))
            {
                addressU = address;
                addressV = address;
                addressW = address;
            }
            else
            {
                AddInvalidValueWarning(diagnostics, source, declarationIndex, samplerName, "Address", addressRaw);
            }
        }
        ApplyAddressOverride(values, "AddressU", ref addressU, diagnostics, source, declarationIndex, samplerName);
        ApplyAddressOverride(values, "AddressV", ref addressV, diagnostics, source, declarationIndex, samplerName);
        ApplyAddressOverride(values, "AddressW", ref addressW, diagnostics, source, declarationIndex, samplerName);
        if(TryGetEither(values, "MaxAnisotropy", "Anisotropy", out string anisotropyRaw))
        {
            if(!int.TryParse(anisotropyRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out maxAnisotropy) || maxAnisotropy < 1 || maxAnisotropy > 16)
            {
                AddInvalidAnnotationWarning(diagnostics, source, declarationIndex, samplerName, "MaxAnisotropy must be an integer from 1 through 16.");
                maxAnisotropy = HlsxSamplerSettings.Default.MaxAnisotropy;
            }
        }
        ApplyFloat(values, "MipLodBias", "LodBias", ref mipLodBias, diagnostics, source, declarationIndex, samplerName);
        ApplyFloat(values, "MinLod", "MinLOD", ref minLod, diagnostics, source, declarationIndex, samplerName);
        ApplyFloat(values, "MaxLod", "MaxLOD", ref maxLod, diagnostics, source, declarationIndex, samplerName);
        if(TryGetEither(values, "Comparison", "ComparisonFunction", out string comparisonRaw) || TryGet(values, "ComparisonFunc", out comparisonRaw))
        {
            if(!TryParseComparison(comparisonRaw, out comparison))
            {
                AddInvalidValueWarning(diagnostics, source, declarationIndex, samplerName, "Comparison", comparisonRaw);
                comparison = HlsxSamplerSettings.Default.ComparisonFunction;
            }
        }
        foreach(string key in values.Keys)
        {
            if(!IsKnownKey(key))
                AddInvalidAnnotationWarning(diagnostics, source, declarationIndex, samplerName, $"Unknown sampler option '{key}'.");
        }
        if(maxLod < minLod)
        {
            AddInvalidAnnotationWarning(diagnostics, source, declarationIndex, samplerName, "MaxLod must be greater than or equal to MinLod.");
            maxLod = minLod;
        }
        return new HlsxSamplerSettings
        {
            Filter = filter,
            AddressU = addressU,
            AddressV = addressV,
            AddressW = addressW,
            MaxAnisotropy = maxAnisotropy,
            MipLodBias = mipLodBias,
            MinLod = minLod,
            MaxLod = maxLod,
            ComparisonFunction = comparison
        };
    }
    static void ApplyAddressOverride(Dictionary<string, string> values, string key, ref HlsxSamplerAddressMode target, ICollection<HlsxDiagnostic>? diagnostics, string source, int declarationIndex, string samplerName)
    {
        if(!TryGet(values, key, out string raw))
            return;
        if(TryParseAddress(raw, out HlsxSamplerAddressMode parsed))
            target = parsed;
        else
            AddInvalidValueWarning(diagnostics, source, declarationIndex, samplerName, key, raw);
    }
    static void ApplyFloat(Dictionary<string, string> values, string primaryKey, string alias, ref float target, ICollection<HlsxDiagnostic>? diagnostics, string source, int declarationIndex, string samplerName)
    {
        if(!TryGetEither(values, primaryKey, alias, out string raw))
            return;
        if(HlsxAnnotationReader.TryParseFloat(raw, out float parsed) && !float.IsNaN(parsed) && !float.IsInfinity(parsed))
            target = parsed;
        else
            AddInvalidValueWarning(diagnostics, source, declarationIndex, samplerName, primaryKey, raw);
    }
    static bool TryParseFilter(string value, out HlsxSamplerFilter filter)
    {
        if(string.Equals(value, "Nearest", StringComparison.OrdinalIgnoreCase))
        {
            filter = HlsxSamplerFilter.Point;
            return true;
        }
        if(string.Equals(value, "Aniso", StringComparison.OrdinalIgnoreCase))
        {
            filter = HlsxSamplerFilter.Anisotropic;
            return true;
        }
        return Enum.TryParse(value, true, out filter) && Enum.IsDefined(typeof(HlsxSamplerFilter), filter);
    }
    static bool TryParseAddress(string value, out HlsxSamplerAddressMode address)
    {
        if(string.Equals(value, "Repeat", StringComparison.OrdinalIgnoreCase))
        {
            address = HlsxSamplerAddressMode.Wrap;
            return true;
        }
        if(string.Equals(value, "MirroredRepeat", StringComparison.OrdinalIgnoreCase))
        {
            address = HlsxSamplerAddressMode.Mirror;
            return true;
        }
        if(string.Equals(value, "Edge", StringComparison.OrdinalIgnoreCase))
        {
            address = HlsxSamplerAddressMode.Clamp;
            return true;
        }
        return Enum.TryParse(value, true, out address) && Enum.IsDefined(typeof(HlsxSamplerAddressMode), address);
    }
    static bool TryParseComparison(string value, out HlsxSamplerComparisonFunction comparison)
    {
        if(string.Equals(value, "LessOrEqual", StringComparison.OrdinalIgnoreCase))
        {
            comparison = HlsxSamplerComparisonFunction.LessEqual;
            return true;
        }
        if(string.Equals(value, "GreaterOrEqual", StringComparison.OrdinalIgnoreCase))
        {
            comparison = HlsxSamplerComparisonFunction.GreaterEqual;
            return true;
        }
        return Enum.TryParse(value, true, out comparison) && Enum.IsDefined(typeof(HlsxSamplerComparisonFunction), comparison);
    }
    static bool IsKnownKey(string key)
    {
        return key.Equals("Filter", StringComparison.OrdinalIgnoreCase) || key.Equals("Address", StringComparison.OrdinalIgnoreCase) || key.Equals("AddressU", StringComparison.OrdinalIgnoreCase) || key.Equals("AddressV", StringComparison.OrdinalIgnoreCase) || key.Equals("AddressW", StringComparison.OrdinalIgnoreCase) ||
               key.Equals("MaxAnisotropy", StringComparison.OrdinalIgnoreCase) || key.Equals("Anisotropy", StringComparison.OrdinalIgnoreCase) || key.Equals("MipLodBias", StringComparison.OrdinalIgnoreCase) || key.Equals("LodBias", StringComparison.OrdinalIgnoreCase) || key.Equals("MinLod", StringComparison.OrdinalIgnoreCase) ||
               key.Equals("MinLOD", StringComparison.OrdinalIgnoreCase) || key.Equals("MaxLod", StringComparison.OrdinalIgnoreCase) || key.Equals("MaxLOD", StringComparison.OrdinalIgnoreCase) || key.Equals("Comparison", StringComparison.OrdinalIgnoreCase) || key.Equals("ComparisonFunction", StringComparison.OrdinalIgnoreCase) ||
               key.Equals("ComparisonFunc", StringComparison.OrdinalIgnoreCase);
    }
    static bool TryGet(Dictionary<string, string> values, string key, out string value) => values.TryGetValue(key, out value!);
    static bool TryGetEither(Dictionary<string, string> values, string first, string second, out string value)
    {
        if(values.TryGetValue(first, out value!))
            return true;
        return values.TryGetValue(second, out value!);
    }
    static void AddInvalidValueWarning(ICollection<HlsxDiagnostic>? diagnostics, string source, int declarationIndex, string samplerName, string option, string value)
    {
        AddInvalidAnnotationWarning(diagnostics, source, declarationIndex, samplerName, $"Invalid {option} value '{value}'.");
    }
    static void AddInvalidAnnotationWarning(ICollection<HlsxDiagnostic>? diagnostics, string source, int declarationIndex, string samplerName, string detail)
    {
        AddWarning(diagnostics, HlsxDiagnosticCodes.InvalidSamplerAnnotation, $"Invalid [Sampler] annotation on '{samplerName}'. {detail}", source, declarationIndex, samplerName.Length, samplerName);
    }
    static void AddWarning(ICollection<HlsxDiagnostic>? diagnostics, string code, string message, string source, int startIndex, int length, string targetName)
    {
        diagnostics?.Add(HlsxDiagnostic.Warning(code, message, source, startIndex, length, targetName));
    }
}

