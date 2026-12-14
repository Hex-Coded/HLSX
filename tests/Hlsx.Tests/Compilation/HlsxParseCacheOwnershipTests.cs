using System.Collections.Concurrent;
using Hlsx.Language.Compilation;
using Xunit;

namespace Hlsx.Language.Tests.Compilation;

public sealed class HlsxParseCacheOwnershipTests
{
    [Fact]
    public void Constructor_RejectsNonPositiveCapacity()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new HlsxParseCache<MutableResult>(static result => result.DeepClone(), 0));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new HlsxParseCache<MutableResult>(static result => result.DeepClone(), -1));
    }

    [Fact]
    public void GetOrParse_IsCollisionSafe()
    {
        HlsxParseCache<MutableResult> cache = new(static result => result.DeepClone(), 8, static _ => 123UL);

        MutableResult first = cache.GetOrParse("first", static source => new MutableResult(source));
        MutableResult second = cache.GetOrParse("second", static source => new MutableResult(source));

        Assert.Equal("first", first.Value);
        Assert.Equal("second", second.Value);
        Assert.Equal(2, cache.Count);
    }

    [Fact]
    public void ParallelCalls_ParseIdenticalSourceOnce()
    {
        HlsxParseCache<MutableResult> cache = new(static result => result.DeepClone(), 8);
        ConcurrentBag<MutableResult> snapshots = [];
        int parseCount = 0;

        Parallel.For(0, 2000, _ =>
        {
            MutableResult snapshot = cache.GetOrParse("same-source", source =>
            {
                _ = Interlocked.Increment(ref parseCount);
                Thread.Sleep(1);
                return new MutableResult(source);
            });

            snapshots.Add(snapshot);
        });

        Assert.Equal(1, Volatile.Read(ref parseCount));
        Assert.Equal(1, cache.Count);
        Assert.Equal(2000, snapshots.Count);
    }

    [Fact]
    public void SequentialParses_AreBoundedByCapacity()
    {
        const int capacity = 16;
        HlsxParseCache<MutableResult> cache = new(static result => result.DeepClone(), capacity);

        for(int i = 0; i < 1000; i++)
            _ = cache.GetOrParse("source-" + i, static source => new MutableResult(source));

        Assert.Equal(capacity, cache.Capacity);
        Assert.Equal(capacity, cache.Count);
    }

    [Fact]
    public void CapacityEviction_RemovesLeastRecentlyUsedCompletedEntry()
    {
        HlsxParseCache<MutableResult> cache = new(static result => result.DeepClone(), 2);
        Dictionary<string, int> parseCounts = new(StringComparer.Ordinal);

        _ = cache.GetOrParse("a", Parse);
        _ = cache.GetOrParse("b", Parse);
        _ = cache.GetOrParse("a", Parse);
        _ = cache.GetOrParse("c", Parse);
        _ = cache.GetOrParse("a", Parse);
        _ = cache.GetOrParse("b", Parse);

        Assert.Equal(1, parseCounts["a"]);
        Assert.Equal(2, parseCounts["b"]);
        Assert.Equal(1, parseCounts["c"]);
        Assert.Equal(2, cache.Count);

        MutableResult Parse(string source)
        {
            parseCounts[source] = parseCounts.TryGetValue(source, out int count) ? count + 1 : 1;
            return new MutableResult(source);
        }
    }

    [Fact]
    public void InFlightEntries_AreNotEvictedOrParsedTwice()
    {
        HlsxParseCache<MutableResult> cache = new(static result => result.DeepClone(), 1);
        using ManualResetEventSlim parseEntered = new(false);
        using ManualResetEventSlim releaseParse = new(false);
        int activeParseCount = 0;

        Task<MutableResult> first = Task.Run(() => cache.GetOrParse("active", ParseActive));

        Assert.True(parseEntered.Wait(TimeSpan.FromSeconds(10)));

        MutableResult completed = cache.GetOrParse("completed", static source => new MutableResult(source));
        Assert.Equal("completed", completed.Value);
        Assert.Equal(2, cache.Count);

        Task<MutableResult> second = Task.Run(() => cache.GetOrParse("active", ParseActive));

        releaseParse.Set();
        Assert.True(Task.WaitAll([first, second], TimeSpan.FromSeconds(10)));

        Assert.Equal(1, Volatile.Read(ref activeParseCount));
        Assert.Equal("active", first.Result.Value);
        Assert.Equal("active", second.Result.Value);
        Assert.Equal(1, cache.Count);

        MutableResult ParseActive(string source)
        {
            _ = Interlocked.Increment(ref activeParseCount);
            parseEntered.Set();
            releaseParse.Wait();
            return new MutableResult(source);
        }
    }

    [Fact]
    public void Evict_PreservesInFlightEntry()
    {
        HlsxParseCache<MutableResult> cache = new(static result => result.DeepClone(), 4);
        using ManualResetEventSlim parseEntered = new(false);
        using ManualResetEventSlim releaseParse = new(false);
        int parseCount = 0;

        Task<MutableResult> first = Task.Run(() => cache.GetOrParse("active", Parse));

        Assert.True(parseEntered.Wait(TimeSpan.FromSeconds(10)));

        cache.Evict();

        Task<MutableResult> second = Task.Run(() => cache.GetOrParse("active", Parse));

        releaseParse.Set();
        Assert.True(Task.WaitAll([first, second], TimeSpan.FromSeconds(10)));

        Assert.Equal(1, Volatile.Read(ref parseCount));
        Assert.Equal(1, cache.Count);

        MutableResult Parse(string source)
        {
            _ = Interlocked.Increment(ref parseCount);
            parseEntered.Set();
            releaseParse.Wait();
            return new MutableResult(source);
        }
    }

    [Fact]
    public void ReturnedSnapshots_CannotMutateCanonicalResult()
    {
        HlsxParseCache<MutableResult> cache = new(static result => result.DeepClone(), 8);

        MutableResult first = cache.GetOrParse("source", static source => new MutableResult(source));
        first.Items.Add("MUTATED");
        first.Value = "MUTATED";

        MutableResult second = cache.GetOrParse("source", static source => new MutableResult(source));

        Assert.Equal("source", second.Value);
        Assert.Empty(second.Items);
        Assert.NotSame(first, second);
        Assert.NotSame(first.Items, second.Items);
    }

    [Fact]
    public void Evict_DoesNotInvalidateExistingSnapshots()
    {
        HlsxParseCache<MutableResult> cache = new(static result => result.DeepClone(), 8);
        int parseCount = 0;

        MutableResult first = cache.GetOrParse("source", Parse);
        cache.Evict();
        MutableResult second = cache.GetOrParse("source", Parse);

        Assert.Equal(2, parseCount);
        Assert.Equal("source", first.Value);
        Assert.Equal("source", second.Value);
        Assert.NotSame(first, second);

        MutableResult Parse(string source)
        {
            _ = Interlocked.Increment(ref parseCount);
            return new MutableResult(source);
        }
    }

    [Fact]
    public void FailedParse_IsRemovedAndRetried()
    {
        HlsxParseCache<MutableResult> cache = new(static result => result.DeepClone(), 8);
        int parseCount = 0;

        Action firstAttempt = () => _ = cache.GetOrParse("source", Parse);

        _ = Assert.Throws<InvalidOperationException>(firstAttempt);
        Assert.Equal(0, cache.Count);

        MutableResult result = cache.GetOrParse("source", Parse);

        Assert.Equal("source", result.Value);
        Assert.Equal(2, Volatile.Read(ref parseCount));
        Assert.Equal(1, cache.Count);

        MutableResult Parse(string source)
        {
            int attempt = Interlocked.Increment(ref parseCount);

            if(attempt == 1)
                throw new InvalidOperationException("First parse failed.");

            return new MutableResult(source);
        }
    }

    [Fact]
    public void ParallelReadsAndEviction_RemainSafe()
    {
        HlsxParseCache<MutableResult> cache = new(static result => result.DeepClone(), 32);
        ConcurrentQueue<Exception> errors = [];

        Parallel.For(0, 5000, i =>
        {
            try
            {
                if((i & 15) == 0)
                    cache.Evict();

                MutableResult snapshot = cache.GetOrParse("source-" + (i & 7), static source => new MutableResult(source));
                snapshot.Value = "LOCAL";
                snapshot.Items.Add(i.ToString());
            }
            catch(Exception ex)
            {
                errors.Enqueue(ex);
            }
        });

        Assert.Empty(errors);
        Assert.InRange(cache.Count, 0, cache.Capacity);

        MutableResult final = cache.GetOrParse("final", static source => new MutableResult(source));

        Assert.Equal("final", final.Value);
        Assert.Empty(final.Items);
    }

    [Fact]
    public void SnapshotFailure_DoesNotPoisonCanonicalResult()
    {
        int parseCount = 0;
        int snapshotCount = 0;

        HlsxParseCache<MutableResult> cache = new(
            result =>
            {
                if(Interlocked.Increment(ref snapshotCount) == 1)
                    throw new InvalidOperationException("Snapshot failed.");

                return result.DeepClone();
            },
            8);

        Action firstAttempt = () => _ = cache.GetOrParse("source", Parse);

        _ = Assert.Throws<InvalidOperationException>(firstAttempt);
        Assert.Equal(1, cache.Count);

        MutableResult result = cache.GetOrParse("source", Parse);

        Assert.Equal("source", result.Value);
        Assert.Equal(1, Volatile.Read(ref parseCount));
        Assert.Equal(2, Volatile.Read(ref snapshotCount));

        MutableResult Parse(string source)
        {
            _ = Interlocked.Increment(ref parseCount);
            return new MutableResult(source);
        }
    }

    sealed class MutableResult
    {
        public string Value { get; set; }
        public List<string> Items { get; } = [];

        public MutableResult(string value) => Value = value;

        public MutableResult DeepClone()
        {
            MutableResult clone = new(Value);
            clone.Items.AddRange(Items);
            return clone;
        }
    }
}
