using System.Numerics;

namespace Hlsx.Language.AutoParams;

public sealed class HlsxGlobalValueSet
{
    static readonly int SlotCount = DetermineSlotCount();
    readonly HlsxGlobalValueKind[] kinds = new HlsxGlobalValueKind[SlotCount];
    readonly float[] scalarValues = new float[SlotCount];
    readonly uint[] uintValues = new uint[SlotCount];
    readonly Vector4[] vectorValues = new Vector4[SlotCount];
    public void Clear()
    {
        Array.Clear(kinds, 0, kinds.Length);
        Array.Clear(scalarValues, 0, scalarValues.Length);
        Array.Clear(uintValues, 0, uintValues.Length);
        Array.Clear(vectorValues, 0, vectorValues.Length);
    }
    public void CopyFrom(HlsxGlobalValueSet? source)
    {
        if(ReferenceEquals(source, this))
            return;
        if(source == null)
        {
            Clear();
            return;
        }
        Array.Copy(source.kinds, kinds, SlotCount);
        Array.Copy(source.scalarValues, scalarValues, SlotCount);
        Array.Copy(source.uintValues, uintValues, SlotCount);
        Array.Copy(source.vectorValues, vectorValues, SlotCount);
    }
    public HlsxGlobalValueSet Clone()
    {
        HlsxGlobalValueSet clone = new();
        clone.CopyFrom(this);
        return clone;
    }
    public void Set(HlsxGlobalKey<float> key, float value)
    {
        int index = RequireIndex(key.Id);
        scalarValues[index] = value;
        uintValues[index] = default;
        vectorValues[index] = default;
        kinds[index] = HlsxGlobalValueKind.Float;
    }
    public void Set(HlsxGlobalKey<uint> key, uint value)
    {
        int index = RequireIndex(key.Id);
        scalarValues[index] = default;
        uintValues[index] = value;
        vectorValues[index] = default;
        kinds[index] = HlsxGlobalValueKind.UInt;
    }
    public void Set(HlsxGlobalKey<Vector2> key, Vector2 value)
    {
        int index = RequireIndex(key.Id);
        scalarValues[index] = default;
        uintValues[index] = default;
        vectorValues[index] = new Vector4(value, 0f, 0f);
        kinds[index] = HlsxGlobalValueKind.Float2;
    }
    public void Set(HlsxGlobalKey<Vector3> key, Vector3 value)
    {
        int index = RequireIndex(key.Id);
        scalarValues[index] = default;
        uintValues[index] = default;
        vectorValues[index] = new Vector4(value, 0f);
        kinds[index] = HlsxGlobalValueKind.Float3;
    }
    public void Set(HlsxGlobalKey<Vector4> key, Vector4 value)
    {
        int index = RequireIndex(key.Id);
        scalarValues[index] = default;
        uintValues[index] = default;
        vectorValues[index] = value;
        kinds[index] = HlsxGlobalValueKind.Float4;
    }
    public bool TryGet(HlsxGlobalKey<float> key, out float value)
    {
        if(TryGetIndex(key.Id, out int index) && kinds[index] == HlsxGlobalValueKind.Float)
        {
            value = scalarValues[index];
            return true;
        }
        value = default;
        return false;
    }
    public bool TryGet(HlsxGlobalKey<uint> key, out uint value)
    {
        if(TryGetIndex(key.Id, out int index) && kinds[index] == HlsxGlobalValueKind.UInt)
        {
            value = uintValues[index];
            return true;
        }
        value = default;
        return false;
    }
    public bool TryGet(HlsxGlobalKey<Vector2> key, out Vector2 value)
    {
        if(TryGetIndex(key.Id, out int index) && kinds[index] == HlsxGlobalValueKind.Float2)
        {
            Vector4 stored = vectorValues[index];
            value = new Vector2(stored.X, stored.Y);
            return true;
        }
        value = default;
        return false;
    }
    public bool TryGet(HlsxGlobalKey<Vector3> key, out Vector3 value)
    {
        if(TryGetIndex(key.Id, out int index) && kinds[index] == HlsxGlobalValueKind.Float3)
        {
            Vector4 stored = vectorValues[index];
            value = new Vector3(stored.X, stored.Y, stored.Z);
            return true;
        }
        value = default;
        return false;
    }
    public bool TryGet(HlsxGlobalKey<Vector4> key, out Vector4 value)
    {
        if(TryGetIndex(key.Id, out int index) && kinds[index] == HlsxGlobalValueKind.Float4)
        {
            value = vectorValues[index];
            return true;
        }
        value = default;
        return false;
    }
    public bool TryGetValue(GlobalParamId id, out HlsxGlobalValue value)
    {
        if(!TryGetIndex(id, out int index))
        {
            value = default;
            return false;
        }
        switch(kinds[index])
        {
            case HlsxGlobalValueKind.Float:
                value = HlsxGlobalValue.FromFloat(scalarValues[index]);
                return true;
            case HlsxGlobalValueKind.UInt:
                value = HlsxGlobalValue.FromUInt(uintValues[index]);
                return true;
            case HlsxGlobalValueKind.Float2:
            {
                Vector4 stored = vectorValues[index];
                value = HlsxGlobalValue.FromFloat2(new Vector2(stored.X, stored.Y));
                return true;
            }
            case HlsxGlobalValueKind.Float3:
            {
                Vector4 stored = vectorValues[index];
                value = HlsxGlobalValue.FromFloat3(new Vector3(stored.X, stored.Y, stored.Z));
                return true;
            }
            case HlsxGlobalValueKind.Float4:
                value = HlsxGlobalValue.FromFloat4(vectorValues[index]);
                return true;
            default:
                value = default;
                return false;
        }
    }
    static int RequireIndex(GlobalParamId id)
    {
        if(TryGetIndex(id, out int index))
            return index;
        throw new ArgumentException($"Global key '{id}' is invalid or unregistered.", nameof(id));
    }
    static bool TryGetIndex(GlobalParamId id, out int index)
    {
        index = (int)id;
        return index > (int)GlobalParamId.None && index < SlotCount && ShaderGlobalParamRegistry.TryGetSpec(id, out _);
    }
    static int DetermineSlotCount()
    {
        int max = 0;
        foreach(GlobalParamId id in Enum.GetValues(typeof(GlobalParamId)))
            max = Math.Max(max, (int)id);
        return max + 1;
    }
}
