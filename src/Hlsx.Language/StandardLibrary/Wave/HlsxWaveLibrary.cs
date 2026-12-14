using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;
using Docs = Hlsx.Language.StandardLibrary.HlsxStandardLibraryDocumentation;

namespace Hlsx.Language.StandardLibrary.Wave;

public static class HlsxWaveLibrary
{
    const string Namespace = "Wave";

    public static IReadOnlyList<HlsxStandardLibrarySymbol> Symbols { get; } = HlsxCollectionSnapshot.Freeze(new HlsxStandardLibrarySymbol[]
    {
        F("Sine", ["float Wave.Sine(float phase)"], D("Repeating signed sine wave.", "-1 to 1", "sin(phase * Math.Tau)"), """
float _Wave_Sine(float phase)
{
    return sin(phase * _Math_Tau);
}
""", "Math.Tau"),

        F("Sine01", ["float Wave.Sine01(float phase)"], D("Repeating sine wave normalized to 0..1.", "0 to 1", "0.5 + 0.5 * sin(phase * Math.Tau)"), """
float _Wave_Sine01(float phase)
{
    return 0.5 + 0.5 * _Wave_Sine(phase);
}
""", "Wave.Sine"),

        F("Triangle", ["float Wave.Triangle(float phase)"], D("Repeating signed triangle wave.", "-1 to 1", "Wave.Triangle01(phase) * 2 - 1"), """
float _Wave_Triangle(float phase)
{
    return (1.0 - abs(frac(phase) * 2.0 - 1.0)) * 2.0 - 1.0;
}
"""),

        F("Triangle01", ["float Wave.Triangle01(float phase)"], D("Repeating triangle wave normalized to 0..1.", "0 to 1", "1 - abs(frac(phase) * 2 - 1)"), """
float _Wave_Triangle01(float phase)
{
    return 1.0 - abs(frac(phase) * 2.0 - 1.0);
}
"""),

        F("Saw", ["float Wave.Saw(float phase)"], D("Repeating signed sawtooth wave.", "-1 to below 1", "frac(phase) * 2 - 1"), """
float _Wave_Saw(float phase)
{
    return frac(phase) * 2.0 - 1.0;
}
"""),

        F("Saw01", ["float Wave.Saw01(float phase)"], D("Repeating sawtooth wave normalized to 0..1.", "0 to below 1", "frac(phase)"), """
float _Wave_Saw01(float phase)
{
    return frac(phase);
}
"""),

        F("Square",
            ["float Wave.Square(float phase)", "float Wave.Square(float phase, float dutyCycle)"],
            SquareDocs("-1 or 1"),
            """
float _Wave_Square(float phase, float dutyCycle)
{
    float duty = saturate(dutyCycle);
    return (1.0 - step(duty, frac(phase))) * 2.0 - 1.0;
}
float _Wave_Square(float phase)
{
    return _Wave_Square(phase, 0.5);
}
"""),

        F("Square01",
            ["float Wave.Square01(float phase)", "float Wave.Square01(float phase, float dutyCycle)"],
            SquareDocs("0 or 1"),
            """
float _Wave_Square01(float phase, float dutyCycle)
{
    float duty = saturate(dutyCycle);
    return 1.0 - step(duty, frac(phase));
}
float _Wave_Square01(float phase)
{
    return _Wave_Square01(phase, 0.5);
}
""")
    });

    static HlsxDocumentation D(string summary, string range, string equivalent) => Docs.Function(summary, range, equivalent, example: "float value = Wave.Sine01(Time * frequency);", facts: [Docs.Info("Phase", "Cycles; 1.0 is one full repetition")]);

    static HlsxDocumentation SquareDocs(string range) => Docs.Function("Repeating square wave with an optional high-state duty cycle.", range, "phase is high while frac(phase) < saturate(dutyCycle)", warning: "Duty cycle is clamped to 0..1.", example: "float gate = Wave.Square01(Time * 2.0, 0.25);", facts: [Docs.Info("Phase", "Cycles"), Docs.Info("Default duty", "0.5")]);

    static HlsxStandardLibrarySymbol F(string name, IReadOnlyList<string> signatures, HlsxDocumentation documentation, string hlsl, params string[] dependencies) => new(Namespace, name, HlsxStandardLibrarySymbolKind.Function, signatures, documentation, hlsl, dependencies);
}
