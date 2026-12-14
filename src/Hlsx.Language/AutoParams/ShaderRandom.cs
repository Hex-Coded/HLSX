namespace Hlsx.Language.AutoParams;

public static class ShaderRandom
{
    static readonly ThreadLocal<Random> _local = new(() => new Random(unchecked((Environment.TickCount * 31) + Thread.CurrentThread.ManagedThreadId)));

    public static float Global { get; } = (float)_local.Value!.NextDouble();

    public static float NextInstance() => (float)_local.Value!.NextDouble();
}