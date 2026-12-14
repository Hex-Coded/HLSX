using Hlsx.Compiler;

namespace Hlsx.Cli;

internal static class ShaderOutput
{
    public static string Resolve(string input, ShaderTarget target, string? requestedOutput)
    {
        string extension = target switch
        {
            ShaderTarget.Hlsl => ".hlsl",
            ShaderTarget.Spirv => ".spv",
            ShaderTarget.Dxbc => ".cso",
            ShaderTarget.Dxil => ".dxil",
            ShaderTarget.Glsl => ".glsl",
            ShaderTarget.GlslEs => ".webgl.json",
            ShaderTarget.Metal => ".metal",
            ShaderTarget.Wgsl => ".wgsl",
            _ => throw new ArgumentOutOfRangeException(nameof(target))
        };
        string path = Path.GetFullPath(requestedOutput ?? Path.ChangeExtension(input, extension));
        if(File.Exists(path) || Directory.Exists(path))
            throw new IOException($"Output already exists: '{path}'. Choose a new --output path.");
        return path;
    }

    public static void Write(string path, byte[] data)
    {
        string directory = Path.GetDirectoryName(path) ?? throw new IOException("Output path has no parent directory.");
        string temporary = Path.Combine(directory, $".hlsx-{Guid.NewGuid():N}.tmp");
        bool created = false;
        try
        {
            using(FileStream stream = new(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                stream.Write(data);
            }
            File.Move(temporary, path, overwrite: false);
        }
        finally
        {
            if(created && File.Exists(temporary))
                File.Delete(temporary);
        }
    }
}
