using Hlsx.Compiler;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Cli;

internal sealed record CliOptions(CliCommand Command, string? Input = null, ShaderTarget? Target = null, string EntryPoint = HlsxConventions.Shader.EntryPoint, string? Output = null, bool Json = false, ShaderStage Stage = ShaderStage.Pixel)
{
    public static CliOptions Parse(string[] args)
    {
        if(args.Length == 0 || args.Length == 1 && (args[0] is "help" or "--help" or "-h"))
            return new(CliCommand.Help);

        CliCommand command = args[0] switch
        {
            "compile" => CliCommand.Compile,
            "validate" => CliCommand.Validate,
            "inspect" => CliCommand.Inspect,
            "version" or "--version" => CliCommand.Version,
            _ => throw new ArgumentException($"Unknown command '{args[0]}'.")
        };
        if(command == CliCommand.Version)
        {
            if(args.Length == 1 || args.Length == 2 && args[1] == "--json")
                return new(command, Json: args.Length == 2);
            throw new ArgumentException("version accepts only --json.");
        }
        if(args.Length < 2 || args[1].StartsWith("-", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(args[1]))
            throw new ArgumentException("Specify the input shader immediately after the command.");

        ShaderTarget? target = null;
        string entryPoint = HlsxConventions.Shader.EntryPoint;
        ShaderStage stage = ShaderStage.Pixel;
        string? output = null;
        bool json = command == CliCommand.Inspect;
        HashSet<string> seen = new(StringComparer.Ordinal);
        for(int i = 2; i < args.Length; i++)
        {
            string option = args[i];
            if(!seen.Add(option))
                throw new ArgumentException($"Duplicate option '{option}'.");
            switch(option)
            {
                case "--json":
                    json = true;
                    break;
                case "--target" when command is CliCommand.Compile or CliCommand.Validate:
                    target = ReadValue(args, ref i) switch
                    {
                        "hlsl" => ShaderTarget.Hlsl,
                        "spirv" => ShaderTarget.Spirv,
                        "dxbc" => ShaderTarget.Dxbc,
                        "dxil" => ShaderTarget.Dxil,
                        "glsl" => ShaderTarget.Glsl,
                        "glsl-es" => ShaderTarget.GlslEs,
                        "metal" => ShaderTarget.Metal,
                        "wgsl" => ShaderTarget.Wgsl,
                        string value => throw new ArgumentException($"Unsupported target '{value}'. Use hlsl, spirv, dxbc, dxil, glsl, glsl-es, metal or wgsl.")
                    };
                    break;
                case "--stage" when command is CliCommand.Compile or CliCommand.Validate:
                    stage = ReadValue(args, ref i) switch
                    {
                        "pixel" => ShaderStage.Pixel,
                        "vertex" => ShaderStage.Vertex,
                        "compute" => ShaderStage.Compute,
                        string value => throw new ArgumentException($"Unsupported stage '{value}'. Use pixel, vertex or compute.")
                    };
                    break;
                case "--entry" when command is CliCommand.Compile or CliCommand.Validate:
                    entryPoint = ReadValue(args, ref i);
                    break;
                case "--output" when command == CliCommand.Compile:
                    output = ReadValue(args, ref i);
                    break;
                default:
                    throw new ArgumentException($"Option '{option}' is not supported by {args[0]}.");
            }
        }
        if(command == CliCommand.Compile && target == null)
            throw new ArgumentException("compile requires --target hlsl, spirv, dxbc, dxil, glsl, glsl-es, metal or wgsl.");
        if(command == CliCommand.Validate)
            target ??= ShaderTarget.Spirv;
        return new(command, args[1], target, entryPoint, output, json, stage);
    }

    static string ReadValue(string[] args, ref int index)
    {
        string option = args[index++];
        if(index >= args.Length || string.IsNullOrWhiteSpace(args[index]) || args[index].StartsWith("--", StringComparison.Ordinal))
            throw new ArgumentException($"Option '{option}' requires a value.");
        return args[index];
    }
}
