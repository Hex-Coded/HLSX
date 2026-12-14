using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

// Local evidence collection only. Does not install, publish, or select a production runtime.
internal static class AuditSourceBuiltDxc
{
    const string Tag = "v1.9.2602.24";
    const string RevisionPrefix = "d355aa83";

    public static int Main(string[] args)
    {
        try
        {
            if (args.Length != 3) throw new ArgumentException("Usage: AuditSourceBuiltDxc <DXC source root> <DXC build root> <output.zip>");
            string source = Path.GetFullPath(args[0]);
            string build = Path.GetFullPath(args[1]);
            string output = Path.GetFullPath(args[2]);
            if (File.Exists(output)) throw new IOException("Output already exists: " + output);
            if (!File.Exists(Path.Combine(build, "CMakeCache.txt"))) throw new FileNotFoundException("Missing CMakeCache.txt in " + build);
            string revision = Run(source, "git", "rev-parse", "HEAD").Trim();
            string tagRevision = Run(source, "git", "rev-parse", Tag + "^{commit}").Trim();
            if (revision != tagRevision || !revision.StartsWith(RevisionPrefix, StringComparison.Ordinal)) throw new InvalidOperationException("DXC checkout is not the expected release commit: " + revision);
            string status = Run(source, "git", "status", "--porcelain", "--untracked-files=no", "--ignore-submodules=none");
            if (!string.IsNullOrWhiteSpace(status)) throw new InvalidOperationException("DXC tracked source or submodules are modified:\n" + status);
            string submodules = Run(source, "git", "submodule", "status", "--recursive");
            if (submodules.Split('\n', StringSplitOptions.RemoveEmptyEntries).Any(line => line[0] is '-' or '+' or 'U')) throw new InvalidOperationException("Submodule checkout is incomplete or differs from its pin.");
            string[] tracked = Run(source, "git", "ls-files", "--recurse-submodules", "-z").Split('\0', StringSplitOptions.RemoveEmptyEntries);
            var binaries = OperatingSystem.IsWindows() ? new[] { "bin/dxcompiler.dll", "bin/dxc.exe", "bin/dxv.exe" } : OperatingSystem.IsLinux() ? new[] { "lib/libdxcompiler.so", "bin/dxc", "bin/dxv" } : throw new PlatformNotSupportedException();
            string[] optional = OperatingSystem.IsWindows() ? new[] { "bin/dxil.dll", "lib/dxil.lib" } : new[] { "lib/libdxil.so" };
            var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            string partial = output + "." + Guid.NewGuid().ToString("N") + ".partial";
            try
            {
                using (var zip = ZipFile.Open(partial, ZipArchiveMode.Create))
                {
                    void Add(string name, byte[] data)
                    {
                        if (!files.TryAdd(name, Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant())) throw new InvalidDataException("Duplicate evidence entry: " + name);
                        using Stream stream = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
                        stream.Write(data);
                    }
                    void Text(string name, string text) => Add(name, Encoding.UTF8.GetBytes(text));
                    void Copy(string name, string path) => Add(name, File.ReadAllBytes(path));
                    Text("source/revision.txt", revision + "\n");
                    Text("source/tag.txt", Tag + "\n" + tagRevision + "\n");
                    Text("source/submodules.txt", submodules);
                    Text("source/status.txt", status);
                    Text("source/tree.txt", Run(source, "git", "ls-tree", "-r", "HEAD"));
                    Text("source/tracked-files.txt", string.Join("\n", tracked));
                    foreach (string relative in tracked.Where(IsNotice))
                    {
                        string path = Path.GetFullPath(Path.Combine(source, relative));
                        if (!path.StartsWith(source.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) throw new InvalidDataException("Unsafe source path: " + relative);
                        if (File.Exists(path)) Copy("source/notices/" + relative, path);
                        else throw new FileNotFoundException("Missing tracked notice", path);
                    }
                    if (!files.ContainsKey("source/notices/LICENSE.TXT")) throw new InvalidDataException("Root DXC license not collected.");
                    Copy("build/CMakeCache.txt", Path.Combine(build, "CMakeCache.txt"));
                    Copy("build/build.ninja", Path.Combine(build, "build.ninja"));
                    if (File.Exists(Path.Combine(build, "CMakeFiles", "rules.ninja"))) Copy("build/rules.ninja", Path.Combine(build, "CMakeFiles", "rules.ninja"));
                    Text("build/cmake-version.txt", Run(build, "cmake", "--version"));
                    Text("build/ninja-version.txt", Run(build, "ninja", "--version"));
                    Text("build/link-commands.txt", Run(build, "ninja", "-t", "commands", "dxc", "dxcompiler", "dxv"));
                    Text("build/platform.txt", System.Runtime.InteropServices.RuntimeInformation.OSDescription + "\n" + System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture + "\n");
                    var hashes = new StringBuilder("Path\tBytes\tSHA256\n");
                    foreach (string relative in binaries.Concat(optional.Where(p => File.Exists(Path.Combine(build, p)))))
                    {
                        string path = Path.Combine(build, relative);
                        using (var stream = File.OpenRead(path)) hashes.AppendLine($"{relative}\t{stream.Length}\t{Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant()}");
                        string label = Path.GetFileName(path);
                        if (OperatingSystem.IsWindows()) Text("dependencies/" + label + ".txt", Run(build, "dumpbin.exe", "/DEPENDENTS", path));
                        else
                        {
                            Text("dependencies/" + label + ".txt", Run(build, "readelf", "-d", path));
                            Text("dependencies/" + label + ".versions.txt", Run(build, "readelf", "--version-info", path));
                        }
                    }
                    Text("build/binary-hashes.tsv", hashes.ToString());
                    Text("build/version.txt", Run(build, Path.Combine(build, binaries[1]), "--version"));
                    Text("README.txt", "Internal source-build evidence. Local paths and build settings may be private. This archive is not a redistributable runtime, legal clearance, or proof of bit-for-bit reproducibility. No binaries are included.\n");
                    using Stream inventory = zip.CreateEntry("inventory.json", CompressionLevel.Optimal).Open();
                    using var writer = new Utf8JsonWriter(inventory, new JsonWriterOptions { Indented = true });
                    writer.WriteStartObject();
                    foreach (var entry in files) writer.WriteString(entry.Key, entry.Value);
                    writer.WriteEndObject();
                    writer.Flush();
                }
                File.Move(partial, output);
                Console.WriteLine("Source-built DXC evidence: " + output);
                return 0;
            }
            finally { if (File.Exists(partial)) File.Delete(partial); }
        }
        catch (Exception error) { Console.Error.WriteLine(error.Message); return 1; }
    }

    static bool IsNotice(string path)
    {
        string name = Path.GetFileName(path).ToLowerInvariant();
        return name.StartsWith("license") || name.StartsWith("licence") || name.StartsWith("copying") || name.StartsWith("copyright") || name.Contains("notice") || name is "authors" or "authors.txt" or "patents" or "patents.txt";
    }

    static string Run(string directory, string executable, params string[] arguments)
    {
        var start = new ProcessStartInfo(executable) { WorkingDirectory = directory, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        using Process process = Process.Start(start) ?? throw new InvalidOperationException("Cannot start " + executable);
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(120000)) { process.Kill(entireProcessTree: true); process.WaitForExit(); throw new TimeoutException(executable); }
        Task.WaitAll(output, error);
        if (process.ExitCode != 0) throw new InvalidOperationException(executable + " failed: " + error.Result);
        return output.Result;
    }
}
