using System.Numerics;
using Hlsx.Language.Materials;

namespace Hlsx.Language.ShaderLanguage;

public static class ShaderParameterVisibilityEvaluator
{
    public static bool ShouldShow(ShaderParameter? parameter, Func<string, float?>? lookupValue) => !ShouldHide(parameter, lookupValue);

    public static bool ShouldHide(ShaderParameter? parameter, Func<string, float?>? lookupValue) => parameter == null || ShouldHide(parameter.Hidden, parameter.HideIf, lookupValue);

    public static bool ShouldShow(bool hidden, HideIfNode? hideIf, Func<string, float?>? lookupValue) => !ShouldHide(hidden, hideIf, lookupValue);

    public static bool ShouldHide(bool hidden, HideIfNode? hideIf, Func<string, float?>? lookupValue)
    {
        if(hidden)
            return true;

        if(hideIf == null)
            return false;

        return lookupValue != null && hideIf.Evaluate(lookupValue);
    }

    public static bool ShouldShow(ShaderResourceDeclaration? resource, Func<string, float?>? lookupValue) => !ShouldHide(resource, lookupValue);

    public static bool ShouldHide(ShaderResourceDeclaration? resource, Func<string, float?>? lookupValue) => resource == null || ShouldHide(resource.Hidden, resource.HideIf, lookupValue);

    public static float? LookupParameterValue(IReadOnlyList<ShaderParameter>? parameters, string paramName)
    {
        if(parameters == null || string.IsNullOrWhiteSpace(paramName))
            return null;

        SplitPath(paramName, out string baseName, out string? component);

        for(int i = 0; i < parameters.Count; i++)
        {
            ShaderParameter parameter = parameters[i];

            if(parameter == null)
                continue;

            if(!string.Equals(parameter.Name, baseName, StringComparison.Ordinal))
                continue;

            return string.IsNullOrWhiteSpace(component)
                ? ToFloat(parameter.Value)
                : ToFloatComponent(parameter.Value, component);
        }

        return null;
    }

    public static float? LookupDictionaryValue(IReadOnlyDictionary<string, object?>? values, string paramName)
    {
        if(values == null || string.IsNullOrWhiteSpace(paramName))
            return null;

        SplitPath(paramName, out string baseName, out string? component);

        object? value = null;
        bool found = false;

        foreach(KeyValuePair<string, object?> pair in values)
        {
            if(!string.Equals(pair.Key, baseName, StringComparison.Ordinal))
                continue;

            value = pair.Value;
            found = true;
            break;
        }

        if(!found)
            return null;

        return string.IsNullOrWhiteSpace(component) ? ToFloat(value) : ToFloatComponent(value, component);
    }

    public static float? ToFloat(object? value) => value switch
    {
        float f => f,
        double d => (float)d,
        decimal m => (float)m,
        int i => i,
        uint u => u,
        long l => l,
        ulong ul => ul <= float.MaxValue ? ul : null,
        short s => s,
        ushort us => us,
        byte b8 => b8,
        sbyte sb => sb,
        bool b => b ? 1f : 0f,
        Vector2 v => v.X,
        Vector3 v => v.X,
        Vector4 v => v.X,
        _ => null
    };

    public static float? ToFloatComponent(object? value, string? component)
    {
        if(string.IsNullOrWhiteSpace(component))
            return ToFloat(value);

        string c = component.Trim();

        if(c.Length == 0)
            return ToFloat(value);

        char ch = char.ToLowerInvariant(c[0]);

        return value switch
        {
            Vector2 v => ch switch
            {
                'x' or 'r' => v.X,
                'y' or 'g' => v.Y,
                _ => null
            },

            Vector3 v => ch switch
            {
                'x' or 'r' => v.X,
                'y' or 'g' => v.Y,
                'z' or 'b' => v.Z,
                _ => null
            },

            Vector4 v => ch switch
            {
                'x' or 'r' => v.X,
                'y' or 'g' => v.Y,
                'z' or 'b' => v.Z,
                'w' or 'a' => v.W,
                _ => null
            },

            _ => null
        };
    }

    public static bool ReferencesParameter(HideIfNode? node, string parameterName)
    {
        if(node == null || string.IsNullOrWhiteSpace(parameterName))
            return false;

        string target = NormalizeReference(parameterName);
        string targetBase = GetBaseName(target);

        return ReferencesParameterCore(node, target, targetBase);
    }

    static bool ReferencesParameterCore(HideIfNode node, string target, string targetBase) => node switch
    {
        HideIfAnd andNode => ReferencesParameterCore(andNode.Left, target, targetBase) || ReferencesParameterCore(andNode.Right, target, targetBase),
        HideIfOr orNode => ReferencesParameterCore(orNode.Left, target, targetBase) || ReferencesParameterCore(orNode.Right, target, targetBase),
        HideIfCompare compareNode => OperandReferencesParameter(compareNode.Left, target, targetBase) || OperandReferencesParameter(compareNode.Right, target, targetBase),
        _ => false
    };

    static bool OperandReferencesParameter(HideIfOperand operand, string target, string targetBase)
    {
        if(string.IsNullOrWhiteSpace(operand.ParamName))
            return false;

        string reference = NormalizeReference(operand.ParamName);
        string referenceBase = GetBaseName(reference);

        return string.Equals(reference, target, StringComparison.Ordinal) || string.Equals(referenceBase, target, StringComparison.Ordinal) || string.Equals(referenceBase, targetBase, StringComparison.Ordinal);
    }

    static string NormalizeReference(string value) => value.Trim();

    static string GetBaseName(string value)
    {
        int dot = value.IndexOf('.', StringComparison.Ordinal);
        return dot < 0 ? value : value[..dot].Trim();
    }

    static void SplitPath(string name, out string baseName, out string? component)
    {
        baseName = name?.Trim() ?? "";
        component = null;

        int dot = baseName.IndexOf('.', StringComparison.Ordinal);

        if(dot < 0)
            return;

        component = dot + 1 < baseName.Length ? baseName[(dot + 1)..].Trim() : "";
        baseName = baseName[..dot].Trim();
    }
}