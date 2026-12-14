using System;
using System.Collections.Generic;
using System.Threading;

namespace Hlsx.Language.Compilation;

internal sealed class HlsxParseCache<TResult> where TResult : class
{
    public const int DefaultCapacity = 256;

    readonly Dictionary<CacheKey, CacheEntry> cache = [];
    readonly LinkedList<CacheKey> completedLru = [];
    readonly object gate = new();
    readonly Func<TResult, TResult> snapshot;
    readonly Func<string, ulong> hashSource;

    public HlsxParseCache(Func<TResult, TResult> snapshot) : this(snapshot, DefaultCapacity, HashSource)
    {
    }

    public HlsxParseCache(Func<TResult, TResult> snapshot, int capacity) : this(snapshot, capacity, HashSource)
    {
    }

    public HlsxParseCache(Func<TResult, TResult> snapshot, Func<string, ulong> hashSource) : this(snapshot, DefaultCapacity, hashSource)
    {
    }

    public HlsxParseCache(Func<TResult, TResult> snapshot, int capacity, Func<string, ulong> hashSource)
    {
        if(capacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Parse-cache capacity must be greater than zero.");

        this.snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
        this.hashSource = hashSource ?? throw new ArgumentNullException(nameof(hashSource));
        Capacity = capacity;
    }

    public int Capacity { get; }

    public int Count
    {
        get
        {
            lock(gate)
                return cache.Count;
        }
    }

    public TResult GetOrParse(string source, Func<string, TResult> parse)
    {
        if(parse == null)
            throw new ArgumentNullException(nameof(parse));

        source ??= "";

        CacheKey key = new(hashSource(source), source);
        CacheEntry entry;

        lock(gate)
        {
            if(cache.TryGetValue(key, out entry!))
            {
                if(entry.IsCompleted)
                    TouchCompletedNoLock(entry);
            }
            else
            {
                string ownedSource = source;

                entry = new CacheEntry(
                    new Lazy<TResult>(
                        () =>
                        {
                            TResult parsed = parse(ownedSource);

                            if(parsed == null)
                                throw new InvalidOperationException("The parser returned null.");

                            return parsed;
                        },
                        LazyThreadSafetyMode.ExecutionAndPublication));

                cache.Add(key, entry);
            }
        }

        TResult canonical;

        try
        {
            canonical = entry.Value.Value;
        }
        catch
        {
            lock(gate)
                RemoveEntryIfCurrentNoLock(key, entry);

            throw;
        }

        lock(gate)
        {
            if(cache.TryGetValue(key, out CacheEntry? current) && ReferenceEquals(current, entry))
            {
                if(!entry.IsCompleted)
                {
                    entry.IsCompleted = true;
                    entry.RecencyNode = completedLru.AddLast(key);
                }
                else
                {
                    TouchCompletedNoLock(entry);
                }

                TrimCompletedNoLock();
            }
        }

        TResult result = snapshot(canonical);

        if(result == null)
            throw new InvalidOperationException("The parse-cache snapshot function returned null.");

        return result;
    }

    public void Evict()
    {
        lock(gate)
        {
            while(completedLru.First != null)
            {
                LinkedListNode<CacheKey> node = completedLru.First!;
                completedLru.RemoveFirst();

                if(cache.TryGetValue(node.Value, out CacheEntry? entry) && entry.IsCompleted && ReferenceEquals(entry.RecencyNode, node))
                {
                    entry.RecencyNode = null;
                    _ = cache.Remove(node.Value);
                }
            }
        }
    }

    void TouchCompletedNoLock(CacheEntry entry)
    {
        LinkedListNode<CacheKey>? node = entry.RecencyNode;

        if(node == null || ReferenceEquals(node, completedLru.Last))
            return;

        completedLru.Remove(node);
        completedLru.AddLast(node);
    }

    void TrimCompletedNoLock()
    {
        while(completedLru.Count > Capacity)
        {
            LinkedListNode<CacheKey> node = completedLru.First!;
            completedLru.RemoveFirst();

            if(cache.TryGetValue(node.Value, out CacheEntry? entry) && entry.IsCompleted && ReferenceEquals(entry.RecencyNode, node))
            {
                entry.RecencyNode = null;
                _ = cache.Remove(node.Value);
            }
        }
    }

    void RemoveEntryIfCurrentNoLock(CacheKey key, CacheEntry entry)
    {
        if(!cache.TryGetValue(key, out CacheEntry? current) || !ReferenceEquals(current, entry))
            return;

        if(entry.RecencyNode != null)
        {
            completedLru.Remove(entry.RecencyNode);
            entry.RecencyNode = null;
        }

        _ = cache.Remove(key);
    }

    static ulong HashSource(string source)
    {
        unchecked
        {
            ulong hash = 14695981039346656037UL;

            for(int i = 0; i < source.Length; i++)
            {
                hash ^= source[i];
                hash *= 1099511628211UL;
            }

            return hash;
        }
    }

    sealed class CacheEntry
    {
        public Lazy<TResult> Value { get; }
        public LinkedListNode<CacheKey>? RecencyNode { get; set; }
        public bool IsCompleted { get; set; }

        public CacheEntry(Lazy<TResult> value) => Value = value;
    }

    readonly struct CacheKey : IEquatable<CacheKey>
    {
        public ulong Hash { get; }
        public string Source { get; }

        public CacheKey(ulong hash, string source)
        {
            Hash = hash;
            Source = source ?? "";
        }

        public bool Equals(CacheKey other) => Hash == other.Hash && string.Equals(Source, other.Source, StringComparison.Ordinal);
        public override bool Equals(object? obj) => obj is CacheKey other && Equals(other);

        public override int GetHashCode() => Hash.GetHashCode();
    }
}
