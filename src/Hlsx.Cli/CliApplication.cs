using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Hlsx.Compiler;
using Hlsx.Language.Analysis;
using ShaderUI.Core.Compilation.Slang;

namespace Hlsx.Cli;

internal static class CliApplication
{
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        IncludeFields = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        Converters = { new JsonStringEnumConverter() }
    };

    const string Help = """
        HLSX command-line tools (developer preview)

        hlsx compile <shader.hlsx> --target <hlsl|spirv|dxbc|dxil|glsl|glsl-es|metal|wgsl> [--stage pixel|vertex|compute] [--entry main] [--output <path>] [--json]
        hlsx validate <shader.hlsx> [--target <hlsl|spirv|dxbc|dxil|glsl|glsl-es|metal|wgsl>] [--stage pixel|vertex|compute] [--entry main] [--json]
        hlsx inspect <shader.hlsx>
        hlsx version [--json]
        hlsx help

        compile and validate select one ordinary shader entry point; the default stage is pixel.
        GLSL ES supports pixel only; generated geometry, meshes and multipass are not yet exported.
        validate defaults to Vulkan SPIR-V and writes no shader file.
        inspect reports source metadata as JSON, without native compilation.
        Output defaults to the input filename with .hlsl, .spv, .cso, .dxil, .glsl, .webgl.json, .metal or .wgsl extension.
        DXBC uses the Windows D3DCompiler runtime (Shader Model 5.0).
        DXIL uses DXC with validation support (Shader Model 6.0).
        GLSL exports Slang-generated desktop GLSL source (glsl_450 profile); no driver validation.
        GLSL ES exports a WebGL 2 fragment bundle (GLSL ES 3.00 and uniform block bindings).
        Metal and WGSL export native Slang-generated shader source; no driver validation.
        Existing output files are never overwritten.
        Exit codes: 0 success, 1 shader error, 2 usage error, 3 tool or I/O error.
        """;

    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        CliOptions options;
        try { options = CliOptions.Parse(args); }
        catch(ArgumentException exception)
        {
            CliReport invalid = new() { Command = args.FirstOrDefault() ?? "", ExitCode = (int)CliExitCode.UsageError };
            invalid.Diagnostics.Add(new("CLI", "Error", "CLI_USAGE", exception.Message));
            return Write(invalid, args.Contains("--json", StringComparer.Ordinal) || args.FirstOrDefault() == "inspect", stdout, stderr);
        }
        if(options.Command == CliCommand.Help)
        {
            stdout.WriteLine(Help);
            return 0;
        }
        if(options.Command == CliCommand.Version)
        {
            string version = typeof(CliApplication).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
            return Write(new() { Command = "version", Version = version, PinnedSlangVersion = SlangNativeToolchain.PinnedVersion }, options.Json, stdout, stderr);
        }

        CliReport report = new() { Command = options.Command.ToString().ToLowerInvariant(), Target = options.Target == ShaderTarget.GlslEs ? "glsl-es" : options.Target?.ToString().ToLowerInvariant(), EntryPoint = options.Command == CliCommand.Inspect ? null : options.EntryPoint, Input = options.Input, Stage = options.Command == CliCommand.Inspect ? null : options.Stage.ToString().ToLowerInvariant() };
        try
        {
            string input = Path.GetFullPath(options.Input!);
            report.Input = input;
            string source = File.ReadAllText(input);
            if(string.IsNullOrWhiteSpace(source))
            {
                report.Diagnostics.Add(new("CLI", "Error", "CLI_EMPTY_SOURCE", "The shader source is empty."));
                report.ExitCode = (int)CliExitCode.ShaderError;
            }
            else
            {
                HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
                if(options.Command == CliCommand.Inspect)
                {
                    report.Diagnostics.AddRange(document.Diagnostics.Select(CliDiagnostic.FromLanguage));
                    if(document.HasErrors)
                        report.ExitCode = (int)CliExitCode.ShaderError;
                    else
                        report.Inspection = ShaderInspection.Create(document);
                }
                else
                {
                    ShaderTarget target = options.Target!.Value;
                    string? output = options.Command == CliCommand.Compile && !document.HasErrors ? ShaderOutput.Resolve(input, target, options.Output) : null;
                    HlsxCompilationResult result = HlsxCompiler.Compile(document, target, options.EntryPoint, options.Stage);
                    report.Diagnostics.AddRange(result.Diagnostics.Select(CliDiagnostic.FromCompiler));
                    report.NativeDiagnostics = result.NativeDiagnostics;
                    report.ExitCode = result.Status switch
                    {
                        HlsxCompilationStatus.Success => (int)CliExitCode.Success,
                        HlsxCompilationStatus.ShaderError => (int)CliExitCode.ShaderError,
                        HlsxCompilationStatus.ToolError => (int)CliExitCode.ToolError,
                        _ => throw new ArgumentOutOfRangeException(nameof(result.Status))
                    };
                    if(result.Succeeded && options.Command == CliCommand.Compile)
                    {
                        output ??= ShaderOutput.Resolve(input, target, options.Output);
                        ShaderOutput.Write(output, result.Code!);
                        report.Output = output;
                    }
                }
            }
        }
        catch(Exception exception) when(exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException or DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or FormatException or System.Security.SecurityException)
        {
            report.ExitCode = (int)CliExitCode.ToolError;
            report.Diagnostics.Add(new("CLI", "Error", "CLI_TOOL_ERROR", exception.Message));
        }
        return Write(report, options.Json, stdout, stderr);
    }

    static int Write(CliReport report, bool json, TextWriter stdout, TextWriter stderr)
    {
        if(json)
            stdout.WriteLine(JsonSerializer.Serialize(report, JsonOptions));
        else
        {
            foreach(CliDiagnostic diagnostic in report.Diagnostics)
            {
                string location = diagnostic.Line is int line ? $"({line},{diagnostic.Column}) " : "";
                stderr.WriteLine($"{location}{diagnostic.Severity} {diagnostic.Code}: {diagnostic.Message}");
            }
            if(!string.IsNullOrWhiteSpace(report.NativeDiagnostics))
                stderr.WriteLine(report.NativeDiagnostics);
            if(report.Version != null)
                stdout.WriteLine($"HLSX CLI {report.Version} (pinned Slang {report.PinnedSlangVersion})");
            else if(report.Succeeded)
                stdout.WriteLine(report.Output == null ? "Shader validation succeeded." : $"Compiled shader: {report.Output}");
        }
        return report.ExitCode;
    }
}
