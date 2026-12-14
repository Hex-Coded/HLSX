using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Editor;

/// <summary>One shared source scan for the inline color and literal providers.</summary>
public static class HlsxInlineSourceEditors
{
    public static (IReadOnlyList<HlsxColorEditTarget> Colors, IReadOnlyList<HlsxInlineValueEditTarget> Values) FindTargets(string source)
    {
        if(source == null)
            throw new ArgumentNullException(nameof(source));
        var snapshot = HlsxSourceScanner.CreateSnapshot(source);
        if(!HlslCBufferReader.TryFindCBufferByRegister(snapshot, HlsxConventions.CBuffer.UserRegister, out var body))
            return ([], []);
        var declarations = HlslCBufferReader.ReadDeclarations(body);
        return (HlsxColorSourceEditor.FindTargets(source, snapshot, declarations), HlsxInlineValueSourceEditor.FindTargets(source, snapshot, declarations));
    }
}
