using System.Text.RegularExpressions;
using Hlsx.Language.AutoParams;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Analysis;

internal static class HlsxSourceDeclarationFinder
{
    const string IdentifierBoundaryBefore = @"(?<![A-Za-z0-9_])";
    const string IdentifierBoundaryAfter = @"(?![A-Za-z0-9_])";

    public static int FindNameIndex(string source, string name)
    {
        if(string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(name))
            return -1;

        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        MatchCollection matches = Regex.Matches(snapshot.CodeMask, IdentifierBoundaryBefore + Regex.Escape(name) + IdentifierBoundaryAfter);
        for(int i = 0; i < matches.Count; i++)
        {
            Match match = matches[i];
            if(HlsxSourceIdentifierRewriter.IsValidReferenceStart(snapshot.CodeMask, match.Index) && snapshot.IsExecutableRange(match.Index, match.Length))
                return match.Index;
        }
        return -1;
    }

    public static int FindParameterDeclarationIndex(string source, string name) => HlsxSourceDeclarationIndex.Build(source).FindParameterDeclarationIndex(name);
    public static int FindResourceDeclarationIndex(string source, string name) => HlsxSourceDeclarationIndex.Build(source).FindResourceDeclarationIndex(name);
    public static int FindTextureRegisterIndex(string source, int slot) => FindResourceRegisterIndex(source, 't', slot);
    public static int FindSamplerRegisterIndex(string source, int slot) => FindResourceRegisterIndex(source, 's', slot);
    public static int FindCBufferRegisterIndex(string source, int slot) => FindResourceRegisterIndex(source, 'b', slot);

    public static int FindResourceRegisterIndex(string source, char registerType, int slot)
    {
        if(string.IsNullOrWhiteSpace(source) || slot < 0)
            return -1;
        return HlsxSourceDeclarationIndex.Build(source).FindResourceRegisterIndex(registerType, slot);
    }
}
