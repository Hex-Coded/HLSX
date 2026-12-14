using System.Collections.Generic;
using System.Linq;

namespace Hlsx.Language.Collections;

internal static class HlsxCollectionSnapshot
{
    public static IReadOnlyList<T> Freeze<T>(IEnumerable<T>? source)
    {
        if(source == null)
            return Array.Empty<T>();
        if(source is IReadOnlyList<T> list)
            return Freeze(list);

        T[] copy = source.ToArray();
        return copy.Length == 0 ? Array.Empty<T>() : Array.AsReadOnly(copy);
    }

    public static IReadOnlyList<T> Freeze<T>(IReadOnlyList<T>? source)
    {
        if(source == null || source.Count == 0)
            return Array.Empty<T>();

        T[] copy = new T[source.Count];
        for(int i = 0; i < source.Count; i++)
            copy[i] = source[i];
        return Array.AsReadOnly(copy);
    }

    public static IReadOnlyList<T>? FreezeNullable<T>(IReadOnlyList<T>? source) => source == null ? null : Freeze(source);

    public static List<T>? CloneList<T>(IReadOnlyList<T>? source) => source == null ? null : [.. source];

    public static T[] Clone<T>(IReadOnlyList<T>? source)
    {
        if(source == null || source.Count == 0)
            return Array.Empty<T>();

        T[] copy = new T[source.Count];
        for(int i = 0; i < source.Count; i++)
            copy[i] = source[i];
        return copy;
    }
}
