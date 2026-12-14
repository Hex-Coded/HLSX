using System.Globalization;
using System.Text.RegularExpressions;

namespace Hlsx.Language.ShaderLanguage;

internal static class HlsxRegisterSyntax
{
    public const string OptionalSpacePattern = @"(?:\s*,\s*space\s*(?<space>\d+))?";

    public static bool IsDefaultSpace(Match match)
    {
        Group spaceGroup = match.Groups["space"];
        return !spaceGroup.Success || int.TryParse(spaceGroup.Value, NumberStyles.None, CultureInfo.InvariantCulture, out int space) && space == 0;
    }

    public static bool ContainsDefaultSpaceRegister(string? source, char registerType, int slot)
    {
        if(string.IsNullOrWhiteSpace(source) || slot < 0)
            return false;
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        string codeMask = snapshot.CodeMask;
        string registerPrefix = Regex.Escape(registerType.ToString());
        string slotText = slot.ToString(CultureInfo.InvariantCulture);
        Regex pattern = new(@"\bregister\s*\(\s*" + registerPrefix + @"\s*" + Regex.Escape(slotText) + OptionalSpacePattern + @"\s*\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        MatchCollection matches = pattern.Matches(codeMask);
        for(int i = 0; i < matches.Count; i++)
        {
            Match match = matches[i];
            if(IsDefaultSpace(match) && snapshot.IsExecutableRange(match.Index, match.Length))
                return true;
        }
        return false;
    }
}
