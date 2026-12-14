using System.Text.Json;
using Hlsx.Cli;
using Xunit;

namespace Hlsx.Cli.Tests;

internal sealed class CliTestWorkspace : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory("hlsx-cli-tests-").FullName;

    public string WriteShader(string source)
    {
        string path = Path.Combine(Root, "shader.hlsx");
        File.WriteAllText(path, source);
        return path;
    }


    public static JsonDocument RunJson(int expectedExitCode, params string[] args)
    {
        using StringWriter stdout = new();
        using StringWriter stderr = new();
        int exitCode = CliApplication.Run([.. args, "--json"], stdout, stderr);
        Assert.True(exitCode == expectedExitCode, $"Expected {expectedExitCode}, got {exitCode}.\n{stdout}\n{stderr}");
        Assert.Equal("", stderr.ToString());
        JsonDocument report = JsonDocument.Parse(stdout.ToString());
        Assert.Equal(exitCode, report.RootElement.GetProperty("exitCode").GetInt32());
        Assert.Equal(exitCode == 0, report.RootElement.GetProperty("succeeded").GetBoolean());
        return report;
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
