using Hlsx.Language.Analysis;
using Xunit;

namespace Hlsx.Language.Tests.Analysis;

public sealed class HlsxSourceReferenceIndexTests
{
    [Fact]
    public void Build_FindsBareAndDottedEngineValuesInParameterExpression()
    {
        const string source = """
cbuffer ShaderParams : register(b0)
{
    float reactivity = 2.0;
};

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float value = (Time + Audio.Bass) * reactivity;
    return float4(value.xxx, 1.0);
}
""";

        HlsxSourceReferenceIndex index = HlsxSourceReferenceIndex.Build(source);

        Assert.True(index.TryGetParameter("reactivity", out HlsxParameterReference parameter));
        HlsxParameterUsage usage = Assert.Single(parameter.Usages);
        HlsxEngineValueReference time = Assert.Single(usage.EngineValues, value => value.Source.Path == "Time");
        HlsxEngineValueReference bass = Assert.Single(usage.EngineValues, value => value.Source.Path == "Audio.Bass");
        Assert.Equal("Time", source.Substring(time.Span.Start, time.Span.Length));
        Assert.Equal("Audio.Bass", source.Substring(bass.Span.Start, bass.Span.Length));
    }

    [Fact]
    public void Build_DoesNotTreatUnregisteredBareIdentifierAsEngineValue()
    {
        const string source = """
cbuffer ShaderParams : register(b0)
{
    float reactivity = 2.0;
};

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float localValue = 0.5;
    float value = (localValue + Time) * reactivity;
    return float4(value.xxx, 1.0);
}
""";

        HlsxSourceReferenceIndex index = HlsxSourceReferenceIndex.Build(source);

        Assert.True(index.TryGetParameter("reactivity", out HlsxParameterReference parameter));
        HlsxParameterUsage usage = Assert.Single(parameter.Usages);
        Assert.DoesNotContain(usage.EngineValues, value => value.Source.Path == "localValue");
        Assert.Contains(usage.EngineValues, value => value.Source.Path == "Time");
    }

    [Fact]
    public void Build_IndexesEveryEngineValueUsageAcrossDocument()
    {
        const string source = """
float A() { return Audio.Bass; }
float B() { return Audio.Bass * 2.0; }
float C() { return saturate(Audio.Bass + Audio.Flux); }
""";

        HlsxSourceReferenceIndex index = HlsxSourceReferenceIndex.Build(source);
        IReadOnlyList<HlsxEngineValueUsage> bass = index.GetEngineValueUsages("Audio.Bass");

        Assert.Equal(3, bass.Count);
        Assert.Equal(new[] { 1, 2, 3 }, bass.Select(usage => usage.LineNumber).ToArray());
        Assert.All(bass, usage => Assert.Equal("Audio.Bass", source.Substring(usage.Span.Start, usage.Span.Length)));
    }

    [Fact]
    public void TryGetEngineValueAtOffset_ResolvesExactHoveredSourceOccurrence()
    {
        const string source = "float value = Audio.Bass + Audio.Flux;";
        HlsxSourceReferenceIndex index = HlsxSourceReferenceIndex.Build(source);
        int offset = source.IndexOf("Bass", StringComparison.Ordinal);

        Assert.True(index.TryGetEngineValueAtOffset(offset, out HlsxEngineValueUsage usage));
        Assert.Equal("Audio.Bass", usage.Source.Path);
        Assert.Equal("Audio.Bass", source.Substring(usage.Span.Start, usage.Span.Length));
    }

    [Fact]
    public void Build_DoesNotIndexEngineValueTextInsideCommentsOrStrings()
    {
        const string source = """
// Audio.Bass
float value = Time;
const char* text = "Audio.Bass";
""";

        HlsxSourceReferenceIndex index = HlsxSourceReferenceIndex.Build(source);

        Assert.Empty(index.GetEngineValueUsages("Audio.Bass"));
        Assert.Single(index.GetEngineValueUsages("Time"));
    }

    [Fact]
    public void Build_IndexesSameSourceTwiceOnOneLineAsSeparateOccurrences()
    {
        const string source = "float value = Audio.Bass + Audio.Bass;";

        HlsxSourceReferenceIndex index = HlsxSourceReferenceIndex.Build(source);
        IReadOnlyList<HlsxEngineValueUsage> usages = index.GetEngineValueUsages("Audio.Bass");

        Assert.Equal(2, usages.Count);
        Assert.NotEqual(usages[0].Span.Start, usages[1].Span.Start);
        Assert.All(usages, usage => Assert.Equal("Audio.Bass", source.Substring(usage.Span.Start, usage.Span.Length)));
    }

    [Fact]
    public void Build_RecognizesWhitespaceAroundDottedSourcePath()
    {
        const string source = "float value = Audio . Bass;";

        HlsxSourceReferenceIndex index = HlsxSourceReferenceIndex.Build(source);
        HlsxEngineValueUsage usage = Assert.Single(index.GetEngineValueUsages("Audio.Bass"));

        Assert.Equal("Audio . Bass", source.Substring(usage.Span.Start, usage.Span.Length));
    }
}
