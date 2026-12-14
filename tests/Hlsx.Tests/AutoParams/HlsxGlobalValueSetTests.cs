using System.Numerics;
using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Language.Tests.AutoParams;

public sealed class HlsxGlobalValueSetTests
{
    [Fact]
    public void TypedSetAndTryGet_RoundTripRegisteredKinds()
    {
        HlsxGlobalValueSet values = new();
        Vector2 size = new(1920f, 1080f);
        values.Set(HlsxGlobalKeys.Time, 12.5f);
        values.Set(HlsxGlobalKeys.HostSize, size);
        values.Set(HlsxGlobalKeys.Frame, 42u);

        Assert.True(values.TryGet(HlsxGlobalKeys.Time, out float time));
        Assert.True(values.TryGet(HlsxGlobalKeys.HostSize, out Vector2 actualSize));
        Assert.True(values.TryGet(HlsxGlobalKeys.Frame, out uint frame));

        Assert.Equal(12.5f, time);
        Assert.Equal(size, actualSize);
        Assert.Equal(42u, frame);
    }

    [Fact]
    public void DefaultKey_IsRejectedForWritesAndMissesForReads()
    {
        HlsxGlobalValueSet values = new();
        HlsxGlobalKey<float> invalid = default;

        _ = Assert.Throws<ArgumentException>(() => values.Set(invalid, 1f));
        Assert.False(values.TryGet(invalid, out _));
    }

    [Fact]
    public void Clear_RemovesAllValues()
    {
        HlsxGlobalValueSet values = new();

        values.Set(HlsxGlobalKeys.Time, 1f);
        values.Set(HlsxGlobalKeys.HostSize, Vector2.One);
        values.Set(HlsxGlobalKeys.Frame, 7u);

        values.Clear();

        Assert.False(values.TryGet(HlsxGlobalKeys.Time, out _));
        Assert.False(values.TryGet(HlsxGlobalKeys.HostSize, out _));
        Assert.False(values.TryGet(HlsxGlobalKeys.Frame, out _));
    }

    [Fact]
    public void CopyFrom_CopiesAllValues()
    {
        HlsxGlobalValueSet source = new();
        source.Set(HlsxGlobalKeys.Time, 3f);
        source.Set(HlsxGlobalKeys.HostSize, new Vector2(10f, 20f));
        source.Set(HlsxGlobalKeys.Frame, 9u);

        HlsxGlobalValueSet destination = new();
        destination.CopyFrom(source);

        Assert.True(destination.TryGet(HlsxGlobalKeys.Time, out float time));
        Assert.True(destination.TryGet(HlsxGlobalKeys.HostSize, out Vector2 size));
        Assert.True(destination.TryGet(HlsxGlobalKeys.Frame, out uint frame));

        Assert.Equal(3f, time);
        Assert.Equal(new Vector2(10f, 20f), size);
        Assert.Equal(9u, frame);
    }

    [Fact]
    public void CopyFrom_NullClearsDestination()
    {
        HlsxGlobalValueSet destination = new();
        destination.Set(HlsxGlobalKeys.Time, 3f);

        destination.CopyFrom(null);

        Assert.False(destination.TryGet(HlsxGlobalKeys.Time, out _));
    }

    [Fact]
    public void CopyFrom_SelfPreservesValues()
    {
        HlsxGlobalValueSet values = new();
        values.Set(HlsxGlobalKeys.Time, 7f);

        values.CopyFrom(values);

        Assert.True(values.TryGet(HlsxGlobalKeys.Time, out float time));
        Assert.Equal(7f, time);
    }

    [Fact]
    public void Clone_DoesNotAliasSource()
    {
        HlsxGlobalValueSet source = new();
        source.Set(HlsxGlobalKeys.Time, 1f);
        source.Set(HlsxGlobalKeys.HostSize, new Vector2(10f, 20f));

        HlsxGlobalValueSet clone = source.Clone();

        source.Set(HlsxGlobalKeys.Time, 2f);
        source.Set(HlsxGlobalKeys.HostSize, new Vector2(30f, 40f));

        Assert.True(clone.TryGet(HlsxGlobalKeys.Time, out float time));
        Assert.True(clone.TryGet(HlsxGlobalKeys.HostSize, out Vector2 size));

        Assert.Equal(1f, time);
        Assert.Equal(new Vector2(10f, 20f), size);
    }

    [Fact]
    public void DynamicRead_ReturnsIdBackedValueUnion()
    {
        HlsxGlobalValueSet values = new();
        values.Set(HlsxGlobalKeys.HostSize, new Vector2(800f, 600f));

        Assert.True(values.TryGetValue(GlobalParamId.HostSize, out HlsxGlobalValue value));
        Assert.Equal(HlsxGlobalValueKind.Float2, value.Kind);
        Assert.Equal(new Vector2(800f, 600f), value.Float2Value);
        Assert.Equal(new Vector2(800f, 600f), Assert.IsType<Vector2>(value.BoxedValue));
    }

    [Fact]
    public void TypedKeys_ExposeRegisteredIdentity()
    {
        Assert.Equal(GlobalParamId.Time, HlsxGlobalKeys.Time.Id);
        Assert.Equal("_time", HlsxGlobalKeys.Time.StorageName);

        Assert.Equal(GlobalParamId.HostSize, HlsxGlobalKeys.HostSize.Id);
        Assert.Equal("_hostSize", HlsxGlobalKeys.HostSize.StorageName);

        Assert.Equal(GlobalParamId.RandomG, HlsxGlobalKeys.RandomG.Id);
        Assert.Equal("_randomG", HlsxGlobalKeys.RandomG.StorageName);
    }
}
