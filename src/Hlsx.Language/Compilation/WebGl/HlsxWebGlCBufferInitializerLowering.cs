using System.Text;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Compilation.WebGl;

public static class HlsxWebGlCBufferInitializerLowering
{
    public static string RemoveUserInitializers(string? source)
    {
        source ??= string.Empty;
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        if(!HlslCBufferReader.TryFindCBufferByRegister(snapshot, HlsxConventions.CBuffer.UserRegister, out HlslCBufferBody body))
            return source;

        string executable = snapshot.CodeMask;
        List<HlsxSourceReplacement> removals = [];
        foreach(HlslCBufferDeclaration declaration in HlslCBufferReader.ReadDeclarations(body))
        {
            if(!declaration.HasInitializer)
                continue;
            int equalsOffset = declaration.Statement.IndexOf('=');
            if(equalsOffset < 0 || declaration.StatementStart < 0)
                continue;
            int equalsPosition = declaration.StatementStart + equalsOffset;
            int terminatorPosition = executable.IndexOf(';', equalsPosition);
            if(equalsPosition >= body.BodyEnd || terminatorPosition < 0 || terminatorPosition >= body.BodyEnd)
                throw new FormatException($"Unable to lower initializer for '{declaration.Name}'.");
            removals.Add(new HlsxSourceReplacement(equalsPosition, terminatorPosition, ""));
        }

        if(!HlsxSourceEditWriter.TryApply(source, removals, out string rewritten))
            throw new FormatException("Overlapping user constant-buffer initializers.");
        return rewritten;
    }
}
