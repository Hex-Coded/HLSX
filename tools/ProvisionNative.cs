using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Buffers.Binary;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

// Explicit repository setup tool; no dependency on HLSX or ShaderEditor binaries.
internal static class ProvisionNative
{
    const string SlangVersion = "2026.14.1";
    const string DxcVersion = "1.9.2602.24";
    const long MaxArchiveBytes = 256L * 1024 * 1024;
    const long MaxFileBytes = 512L * 1024 * 1024;
    const string ReceiptName = "provisioning.json";
    record Asset(string Component, string FileName, string Sha256, string? Url = null);
    internal record Receipt(string Rid, string Slang, string Dxc, string[] Archives, SortedDictionary<string, string> Files);
    record Entry(string Path, string Destination, string? Link, string? PhysicalFile);

    public static async Task<int> Main(string[] args)
    {
        try
        {
            if (args.SequenceEqual(new[] { "--self-test" })) { await SelfTest(); return 0; }
            if (args.Length == 1 && args[0] == "--help")
            {
                Console.WriteLine("Run from HLSX root: dotnet run --file tools/ProvisionNative.cs -- [--offline | --verify | --verify-archives | --replace | --self-test]");
                return 0;
            }
            if (args.Length > 1 || (args.Length == 1 && args[0] != "--offline" && args[0] != "--verify" && args[0] != "--verify-archives" && args[0] != "--replace"))
                throw new ArgumentException("Expected no argument, --offline, --verify, --verify-archives, --replace, or --self-test.");
            string rid = RuntimeInformation.ProcessArchitecture == Architecture.X64
                ? OperatingSystem.IsWindows() ? "win-x64" : OperatingSystem.IsLinux() ? "linux-x64" : ""
                : "";
            if (rid.Length == 0) throw new PlatformNotSupportedException("Provisioning supports x64 Windows and Linux only.");
            string root = Path.GetFullPath(Environment.CurrentDirectory);
            if (!File.Exists(Path.Combine(root, "HLSX.sln")) || !File.Exists(Path.Combine(root, "src", "Hlsx.Slang", "Hlsx.Slang.csproj")))
                throw new InvalidOperationException("Run the tool from the HLSX repository root.");
            string storage = Path.Combine(root, "native", "provisioned");
            string localDirectory = Path.Combine(root, "artifacts", "native", rid);
            if (args.Contains("--verify-archives"))
            {
                foreach (Asset asset in Assets(rid))
                {
                    await Obtain(asset, Path.Combine(storage, "archives"), true, localDirectory);
                    Console.WriteLine($"Verified pinned {asset.Component} archive: {asset.FileName}");
                }
                return 0;
            }
            await Install(storage, localDirectory, rid, args.Contains("--offline"), args.Contains("--verify"), args.Contains("--replace"), Path.Combine(root, "docs", "third-party", "Slang-win-x64"));
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"Native provisioning failed: {error.Message}");
            return 1;
        }
    }

    static Asset[] Assets(string rid) => rid switch
    {
        "win-x64" => new[] {
            new Asset("Slang", $"hlsx-slang-{SlangVersion}-win-x64.zip", "ad7ccbe75b688d7b0b66718980878fdf12f7a592960f848e7e3003449a835a43"),
            new Asset("DXC", $"hlsx-dxc-{DxcVersion}-win-x64.zip", "3b45774298695a7a63fd12266eae55f366fbb50518d2334c9be34c154722b5b2") },
        "linux-x64" => new[] {
            new Asset("Slang", $"hlsx-slang-{SlangVersion}-linux-x64-glibc-2.28.tar.gz", "b2799899a29c81fb07c6c4ed964bddc1098e3f5b43de54d51170691c8fd63794"),
            new Asset("DXC", $"hlsx-dxc-{DxcVersion}-linux-x64-glibc-2.28-gcc14-fix.tar.gz", "3ee0b2ce1f8631725f935e896089a81ca5e709b9b38cb7da73dabf8d13406474") },
        _ => throw new PlatformNotSupportedException(rid)
    };

    static async Task Install(string storage, string localDirectory, string rid, bool offline, bool verifyOnly, bool replace, string supplementalNotices)
    {
        string parent = Path.Combine(storage, "payloads");
        string final = Path.Combine(parent, rid);
        Asset[] assets = Assets(rid);
        if (rid == "win-x64" && !File.Exists(Path.Combine(supplementalNotices, "LICENSE")))
            throw new FileNotFoundException("Missing collected Windows Slang source notices: " + supplementalNotices);
        Directory.CreateDirectory(parent);
        using var lease = new FileStream(Path.Combine(storage, rid + ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        if (Directory.Exists(final))
        {
            try
            {
                Verify(final, rid, assets);
                VerifySupplementalNotices(final, rid, supplementalNotices);
                Console.WriteLine($"Verified existing payload: {final}");
                return;
            }
            catch (InvalidDataException) when (replace)
            {
                Console.WriteLine("Existing payload differs from the current pins or inventory. It will be retained after the new payload is verified.");
            }
        }
        if (verifyOnly) throw new DirectoryNotFoundException("No installed native payload at " + final + ". Run dotnet run --file tools/ProvisionNative.cs first.");
        string cache = Path.Combine(storage, "archives");
        Directory.CreateDirectory(cache);
        string stage = Path.Combine(parent, ".stage-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try
        {
            foreach (Asset asset in assets.OrderBy(asset => asset.Url is null ? 0 : 1))
            {
                string archive = await Obtain(asset, cache, offline, localDirectory);
                CopyPayload(archive, asset.Component, rid, stage);
            }
            if (rid == "win-x64")
            {
                string target = Path.Combine(stage, "notices", "Slang", "source-attribution");
                foreach (var entry in Inventory(supplementalNotices))
                {
                    string destination = Path.Combine(target, entry.Key);
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    File.Copy(Path.Combine(supplementalNotices, entry.Key), destination);
                }
            }
            VerifySupplementalNotices(stage, rid, supplementalNotices);
            ValidatePayload(stage, rid);
            WriteReceipt(stage, rid, assets);
            Verify(stage, rid, assets);
            PublishVerifiedPayload(stage, final, storage, rid, replace);
            Console.WriteLine($"Installed verified archives: {final}");
            Console.WriteLine("Select with -p:HlsxNativeRuntimeMode=Provisioned. Run native regression tests before deployment.");
        }
        finally { if (Directory.Exists(stage)) Directory.Delete(stage, true); }
    }

    static void VerifySupplementalNotices(string payload, string rid, string source)
    {
        if (rid != "win-x64")
            return;
        if (!File.Exists(Path.Combine(source, "LICENSE")))
            throw new InvalidDataException("Missing collected Windows Slang source notices: " + source);
        string destination = Path.Combine(payload, "notices", "Slang", "source-attribution");
        if (!Directory.Exists(destination) || !Inventory(source).SequenceEqual(Inventory(destination)))
            throw new InvalidDataException("Windows Slang source attribution is missing or changed. Run with --replace to retain the old payload.");
    }

    static void PublishVerifiedPayload(string stage, string final, string storage, string rid, bool replace)
    {
        if (!Directory.Exists(final))
        {
            Directory.Move(stage, final);
            return;
        }
        if (!replace) throw new IOException("Existing payload must be replaced explicitly.");
        string retired = Path.Combine(storage, "retired", rid + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.GetDirectoryName(retired)!);
        Directory.Move(final, retired);
        try { Directory.Move(stage, final); }
        catch
        {
            Directory.Move(retired, final);
            throw;
        }
        Console.WriteLine($"Previous payload retained: {retired}");
    }

    static async Task<string> Obtain(Asset asset, string cache, bool offline, string? localDirectory = null)
    {
        if (asset.Url is null)
        {
            if (localDirectory is null) throw new InvalidOperationException("Local archive directory was not supplied.");
            string local = Path.Combine(localDirectory, asset.FileName);
            if (!File.Exists(local)) throw new FileNotFoundException("Required source-built archive missing: " + local);
            if (new FileInfo(local).Length > MaxArchiveBytes) throw new InvalidDataException("Archive too large: " + local);
            RequireHash(local, asset.Sha256);
            return local;
        }
        string archive = Path.Combine(cache, asset.FileName);
        if (File.Exists(archive)) { RequireHash(archive, asset.Sha256); return archive; }
        if (offline) throw new FileNotFoundException("Offline archive missing: " + archive);
        string temp = archive + "." + Guid.NewGuid().ToString("N") + ".partial";
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(10));
            using var response = await client.GetAsync(asset.Url, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            response.EnsureSuccessStatusCode();
            if (response.RequestMessage?.RequestUri?.Scheme != Uri.UriSchemeHttps)
                throw new InvalidDataException("Archive was not delivered over HTTPS.");
            if (response.Content.Headers.ContentLength > MaxArchiveBytes) throw new InvalidDataException("Archive too large.");
            await using (Stream input = await response.Content.ReadAsStreamAsync(deadline.Token))
            await using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await CopyBoundedAsync(input, output, MaxArchiveBytes, deadline.Token);
            RequireHash(temp, asset.Sha256);
            File.Move(temp, archive);
            return archive;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    static async Task CopyBoundedAsync(Stream input, Stream output, long limit, CancellationToken token)
    {
        byte[] buffer = new byte[81920];
        long count = 0;
        int read;
        while ((read = await input.ReadAsync(buffer.AsMemory(), token)) != 0)
        {
            count += read;
            if (count > limit) throw new InvalidDataException("Archive exceeds size limit.");
            await output.WriteAsync(buffer.AsMemory(0, read), token);
        }
    }

    static string Hash(string file)
    {
        using var stream = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
    static void RequireHash(string file, string expected)
    {
        if (!string.Equals(Hash(file), expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"SHA-256 mismatch: {file}. Remove the corrupt archive explicitly and retry.");
    }

    // Resolve archive-relative names without ever creating filesystem symlinks or using archive paths as extraction paths.
    static string Normalize(string path, string prefix = "")
    {
        if (path.StartsWith('/') || path.Contains('\\') || path.Contains(':')) throw new InvalidDataException("Unsafe archive path: " + path);
        var parts = new List<string>();
        foreach (string part in (prefix + path).Split('/'))
        {
            if (part == "" || part == ".") continue;
            if (part == "..")
            {
                if (parts.Count == 0) throw new InvalidDataException("Archive path escapes root: " + path);
                parts.RemoveAt(parts.Count - 1);
            }
            else
            {
                if (part.Any(c => char.IsControl(c) || "<>\"|?*".Contains(c)) || part.EndsWith('.') || part.EndsWith(' '))
                    throw new InvalidDataException("Unsafe archive path: " + path);
                parts.Add(part);
            }
        }
        return string.Join('/', parts);
    }

    static bool IsOptionalCpuBackend(string name) => name.Equals("slang-llvm.dll", StringComparison.OrdinalIgnoreCase) || name.Equals("libslang-llvm.so", StringComparison.OrdinalIgnoreCase) || name.StartsWith("libslang-llvm.so.", StringComparison.OrdinalIgnoreCase);

    static string? Destination(string path, string component, string rid)
    {
        string[] parts = path.Split('/');
        string name = parts[^1];
        string lower = name.ToLowerInvariant();
        if (IsOptionalCpuBackend(name)) return null;
        if (parts.Any(part => part.Contains("license", StringComparison.OrdinalIgnoreCase) || part.Contains("notice", StringComparison.OrdinalIgnoreCase) || part.Contains("copyright", StringComparison.OrdinalIgnoreCase) || part.Equals("copying", StringComparison.OrdinalIgnoreCase)))
        {
            if (lower.EndsWith(".dll") || lower.EndsWith(".exe") || lower.Contains(".so")) return null;
            return $"notices/{component}/{path}";
        }
        bool windows = rid == "win-x64";
        bool inBin = parts.Take(parts.Length - 1).Contains("bin", StringComparer.OrdinalIgnoreCase);
        bool inLib = parts.Take(parts.Length - 1).Contains("lib", StringComparer.OrdinalIgnoreCase);
        if (component == "DXC")
        {
            if (windows && parts.Length == 2 && parts[0] == "bin" && (lower is "dxcompiler.dll" or "dxc.exe" or "dxv.exe")) return name;
            if (!windows && parts.Length == 2 && ((parts[0] == "lib" && lower == "libdxcompiler.so") || (parts[0] == "bin" && (lower is "dxc" or "dxv")))) return path;
            return null;
        }
        // The separately pinned DXC package owns these names, even if Slang bundles its own copy.
        if (lower is "dxcompiler.dll" or "dxil.dll" or "libdxcompiler.so" or "libdxil.so" or "dxc.exe" or "dxv.exe" or "dxc" or "dxv") return null;
        if (windows && parts.Length == 2 && inBin && (lower.EndsWith(".dll") || lower == "slangc.exe")) return name;
        bool sharedObject = lower.EndsWith(".so", StringComparison.Ordinal) || (lower.Contains(".so.", StringComparison.Ordinal) && lower[(lower.IndexOf(".so.", StringComparison.Ordinal) + 4)..].Split('.').All(part => part.Length > 0 && part.All(char.IsAsciiDigit)));
        if (!windows && parts.Length == 2 && ((inLib && sharedObject) || (inBin && lower == "slangc"))) return name;
        return null;
    }

    static void CopyPayload(string archive, string component, string rid, string stage)
    {
        string scratch = Path.Combine(stage, ".extract-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        var entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        int count = 0;
        try
        {
            void Add(string rawPath, Stream? stream, long size, string? link)
            {
                string path = Normalize(rawPath);
                string? destination = Destination(path, component, rid);
                if (destination is null) return;
                if (++count > 10000 || size < 0 || size > MaxFileBytes) throw new InvalidDataException("Invalid payload entry size or count.");
                string? physical = null;
                if (link is null)
                {
                    if (stream is null) throw new InvalidDataException("Missing archive data: " + path);
                    physical = Path.Combine(scratch, count.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    using var output = File.Create(physical);
                    CopyBoundedAsync(stream, output, MaxFileBytes, CancellationToken.None).GetAwaiter().GetResult();
                }
                if (!entries.TryAdd(path, new Entry(path, destination, link, physical))) throw new InvalidDataException("Duplicate archive entry: " + path);
            }
            if (archive.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                using var zip = ZipFile.OpenRead(archive);
                foreach (var entry in zip.Entries)
                {
                    if (entry.FullName.EndsWith('/')) continue;
                    if (((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000)
                        throw new InvalidDataException("ZIP symlink not supported: " + entry.FullName);
                    using Stream input = entry.Open();
                    Add(entry.FullName, input, entry.Length, null);
                }
            }
            else
            {
                using var input = File.OpenRead(archive);
                using var gzip = new GZipStream(input, CompressionMode.Decompress);
                using var tar = new TarReader(gzip);
                TarEntry? entry;
                while ((entry = tar.GetNextEntry()) is not null)
                {
                    if (entry.EntryType == TarEntryType.RegularFile || entry.EntryType == TarEntryType.V7RegularFile)
                        Add(entry.Name, entry.DataStream, entry.Length, null);
                    else if (entry.EntryType == TarEntryType.SymbolicLink || entry.EntryType == TarEntryType.HardLink)
                    {
                        string path = Normalize(entry.Name);
                        int slash = path.LastIndexOf('/');
                        string prefix = entry.EntryType == TarEntryType.SymbolicLink && slash >= 0 ? path[..(slash + 1)] : "";
                        Add(path, null, 0, Normalize(entry.LinkName, prefix));
                    }
                }
            }
            if (!entries.Values.Any(e => e.Destination.StartsWith("notices/", StringComparison.Ordinal))) throw new InvalidDataException("No distribution notices found for " + component);
            foreach (Entry entry in entries.Values)
            {
                Entry resolved = entry;
                var visited = new HashSet<string>(StringComparer.Ordinal);
                while (resolved.Link is string link)
                {
                    if (!visited.Add(resolved.Path) || !entries.TryGetValue(link, out Entry? target))
                        throw new InvalidDataException("Unresolved archive link: " + entry.Path);
                    resolved = target;
                }
                string destination = Path.Combine(stage, entry.Destination.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                if (File.Exists(destination))
                {
                    if (Hash(destination) != Hash(resolved.PhysicalFile!)) throw new InvalidDataException("Conflicting runtime file: " + destination);
                }
                else File.Copy(resolved.PhysicalFile!, destination);
                if (!entry.Destination.StartsWith("notices/", StringComparison.Ordinal))
                {
                    ValidateBinary(destination, rid);
                    if (OperatingSystem.IsLinux() && rid == "linux-x64") File.SetUnixFileMode(destination,
                        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                }
            }
        }
        finally { Directory.Delete(scratch, true); }
    }

    static void ValidateBinary(string path, string rid)
    {
        using var input = File.OpenRead(path);
        Span<byte> header = stackalloc byte[64];
        input.ReadExactly(header);
        if (rid == "win-x64")
        {
            if (header[0] != 'M' || header[1] != 'Z') throw new InvalidDataException("Not a PE binary: " + path);
            int offset = BinaryPrimitives.ReadInt32LittleEndian(header[60..]);
            if (offset < 64 || offset > input.Length - 6) throw new InvalidDataException("Invalid PE offset: " + path);
            input.Position = offset;
            input.ReadExactly(header[..6]);
            if (!header[..4].SequenceEqual("PE\0\0"u8) || BinaryPrimitives.ReadUInt16LittleEndian(header[4..]) != 0x8664)
                throw new InvalidDataException("Not an x64 PE binary: " + path);
        }
        else if (!header[..4].SequenceEqual(new byte[] { 0x7f, 0x45, 0x4c, 0x46 }) || header[4] != 2 || header[5] != 1 || BinaryPrimitives.ReadUInt16LittleEndian(header[18..]) != 62)
            throw new InvalidDataException("Not an x64 little-endian ELF binary: " + path);
    }

    static void ValidatePayload(string directory, string rid)
    {
        if (Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).Any(file => IsOptionalCpuBackend(Path.GetFileName(file))))
            throw new InvalidDataException("Optional CPU LLVM backend is not part of the shader-only HLSX distribution. Run with --replace to retain the old payload and provision the shader-only runtime.");
        string[] required = rid == "win-x64" ? new[] { "slangc.exe", "dxcompiler.dll", "dxc.exe", "dxv.exe" } : new[] { "slangc", "lib/libdxcompiler.so", "bin/dxc", "bin/dxv" };
        foreach (string name in required) ValidateBinary(Path.Combine(directory, name), rid);
        foreach (string name in new[] { "dxil.dll", "libdxil.so", "lib/libdxil.so", "libdxcompiler.so" })
            if (File.Exists(Path.Combine(directory, name))) throw new InvalidDataException("Unexpected legacy DXC runtime file: " + name);
        string[] slangNames = rid == "win-x64" ? new[] { "slang.dll", "slang-compiler.dll" } : new[] { "libslang.so", "libslang-compiler.so", $"libslang-compiler.so.{SlangVersion}", $"libslang-compiler.so.0.{SlangVersion}" };
        string[] installedSlangNames = slangNames.Where(name => File.Exists(Path.Combine(directory, name))).ToArray();
        if (installedSlangNames.Length == 0) throw new InvalidDataException("No recognized native Slang library.");
        foreach (string name in installedSlangNames) ValidateBinary(Path.Combine(directory, name), rid);
        foreach (string component in new[] { "Slang", "DXC" })
            if (!Directory.EnumerateFiles(Path.Combine(directory, "notices", component), "*", SearchOption.AllDirectories).Any()) throw new InvalidDataException("Missing notices: " + component);
    }

    static IEnumerable<string> EnumeratePayloadFiles(string directory)
    {
        if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("Payload contains a filesystem link: " + directory);
        foreach (string entry in Directory.EnumerateFileSystemEntries(directory))
        {
            FileAttributes attributes = File.GetAttributes(entry);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Payload contains a filesystem link: " + entry);
            if ((attributes & FileAttributes.Directory) != 0)
            {
                foreach (string file in EnumeratePayloadFiles(entry)) yield return file;
            }
            else yield return entry;
        }
    }
    static SortedDictionary<string, string> Inventory(string directory)
    {
        var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (string file in EnumeratePayloadFiles(directory))
        {
            string relative = Path.GetRelativePath(directory, file).Replace('\\', '/');
            if (relative != ReceiptName) files.Add(relative, Hash(file));
        }
        return files;
    }
    static void WriteReceipt(string directory, string rid, Asset[] assets)
    {
        var receipt = new Receipt(rid, SlangVersion, DxcVersion, assets.Select(a => a.Sha256).ToArray(), Inventory(directory));
        File.WriteAllText(Path.Combine(directory, ReceiptName), JsonSerializer.Serialize(receipt, ProvisioningJsonContext.Default.Receipt));
    }

    static void Verify(string directory, string rid, Asset[] assets)
    {
        var inventory = Inventory(directory);
        var receipt = JsonSerializer.Deserialize(File.ReadAllText(Path.Combine(directory, ReceiptName)), ProvisioningJsonContext.Default.Receipt) ?? throw new InvalidDataException("Missing receipt.");
        if (receipt.Rid != rid || receipt.Slang != SlangVersion || receipt.Dxc != DxcVersion || !receipt.Archives.SequenceEqual(assets.Select(a => a.Sha256)))
            throw new InvalidDataException("Existing payload has different pins. Run with --replace to preserve it and install the new verified payload.");
        if (!inventory.SequenceEqual(receipt.Files.OrderBy(p => p.Key, StringComparer.Ordinal)))
            throw new InvalidDataException("Existing payload inventory does not match its local installation receipt.");
        ValidatePayload(directory, rid);
    }

    static async Task SelfTest()
    {
        string root = Path.Combine(Path.GetTempPath(), "hlsx-native-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            void ExpectFailure(Action action)
            {
                try { action(); } catch (InvalidDataException) { return; }
                throw new Exception("Expected InvalidDataException.");
            }
            ExpectFailure(() => Normalize("../../bad"));
            ExpectFailure(() => Normalize("C:/bad"));
            if (Destination("lib/libslang-compiler.so.0.2026.14.1.dwarf", "Slang", "linux-x64") != null || Destination("lib/libslang-compiler.so.0.2026.14.1", "Slang", "linux-x64") != "libslang-compiler.so.0.2026.14.1" || Destination("bin/slang-compiler.dll", "Slang", "win-x64") != "slang-compiler.dll")
                throw new Exception("Slang runtime selection failed.");
            if (Destination("bin/slang-llvm.dll", "Slang", "win-x64") != null || Destination("lib/libslang-llvm.so", "Slang", "linux-x64") != null || Destination("lib/libslang-llvm.so.1.2", "Slang", "linux-x64") != null || Destination("bin/slang-glslang.dll", "Slang", "win-x64") != "slang-glslang.dll")
                throw new Exception("Optional CPU backend exclusion failed.");
            foreach (string rid in new[] { "win-x64", "linux-x64" })
                if (Assets(rid).Any(asset => asset.Url != null || !asset.FileName.StartsWith("hlsx-", StringComparison.Ordinal)))
                    throw new Exception("Release native assets must be frozen local candidates.");
            if (Normalize("../lib/file", "bin/") != "lib/file") throw new Exception("Relative link resolution failed.");
            string cache = Path.Combine(root, "cache");
            Directory.CreateDirectory(cache);
            string archive = Path.Combine(cache, "fixture.zip");
            byte[] pe = new byte[80]; pe[0] = (byte)'M'; pe[1] = (byte)'Z'; pe[60] = 64;
            "PE\0\0"u8.CopyTo(pe.AsSpan(64)); BinaryPrimitives.WriteUInt16LittleEndian(pe.AsSpan(68), 0x8664);
            using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
            {
                foreach (string path in new[] { "bin/dxcompiler.dll", "bin/dxc.exe", "bin/dxv.exe", "bin/x64/dxcompiler.dll", "bin/dxil.dll" })
                {
                    using var output = zip.CreateEntry(path).Open(); output.Write(path.Contains("x64/", StringComparison.Ordinal) || path.EndsWith("dxil.dll", StringComparison.Ordinal) ? new byte[80] : pe);
                }
                using var notice = zip.CreateEntry("LICENSE.txt").Open(); notice.Write("fixture"u8);
            }
            Asset asset = new("DXC", "fixture.zip", Hash(archive), "https://example.invalid/fixture.zip");
            if (await Obtain(asset, cache, true) != archive) throw new Exception("Offline cache reuse failed.");
            Asset localAsset = asset with { Url = null };
            if (await Obtain(localAsset, Path.Combine(root, "unused"), false, cache) != archive) throw new Exception("Local archive selection failed.");
            try { await Obtain(localAsset with { Sha256 = new string('0', 64) }, cache, false, cache); throw new Exception("Unverified local archive accepted."); }
            catch (InvalidDataException) { }
            try { await Obtain(localAsset with { FileName = "missing.zip" }, cache, false, cache); throw new Exception("Missing local archive accepted."); }
            catch (FileNotFoundException) { }
            ExpectFailure(() => RequireHash(archive, new string('0', 64)));
            string stage = Path.Combine(root, "stage"); Directory.CreateDirectory(stage);
            CopyPayload(archive, "DXC", "win-x64", stage);
            if (!File.Exists(Path.Combine(stage, "dxcompiler.dll")) || !File.Exists(Path.Combine(stage, "dxc.exe")) || !File.Exists(Path.Combine(stage, "dxv.exe")) || File.Exists(Path.Combine(stage, "dxil.dll")) || !File.Exists(Path.Combine(stage, "notices", "DXC", "LICENSE.txt"))) throw new Exception("ZIP payload staging failed.");
            // Complete a synthetic Windows payload and exercise the same receipt path as Install.
            File.WriteAllBytes(Path.Combine(stage, "slangc.exe"), pe);
            File.WriteAllBytes(Path.Combine(stage, "slang.dll"), pe);
            string slangNotices = Path.Combine(stage, "notices", "Slang");
            Directory.CreateDirectory(slangNotices);
            File.WriteAllText(Path.Combine(slangNotices, "LICENSE"), "fixture");
            Asset[] testAssets = new[] { asset };
            ValidatePayload(stage, "win-x64");
            WriteReceipt(stage, "win-x64", testAssets);
            Verify(stage, "win-x64", testAssets);
            ExpectFailure(() => Verify(stage, "win-x64", new[] { asset with { Sha256 = new string('0', 64) } }));
            File.AppendAllText(Path.Combine(stage, "dxcompiler.dll"), "corruption");
            ExpectFailure(() => Verify(stage, "win-x64", testAssets));
            File.WriteAllBytes(Path.Combine(stage, "dxcompiler.dll"), pe);
            Verify(stage, "win-x64", testAssets);
            string cpuBackend = Path.Combine(stage, "slang-llvm.dll");
            File.WriteAllBytes(cpuBackend, pe);
            WriteReceipt(stage, "win-x64", testAssets);
            ExpectFailure(() => Verify(stage, "win-x64", testAssets));
            File.Delete(cpuBackend);
            WriteReceipt(stage, "win-x64", testAssets);
            Verify(stage, "win-x64", testAssets);
            string extraFile = Path.Combine(stage, "unexpected.dll");
            File.WriteAllBytes(extraFile, pe);
            ExpectFailure(() => Verify(stage, "win-x64", testAssets));
            File.Delete(extraFile);
            Verify(stage, "win-x64", testAssets);
            string previous = Path.Combine(root, "previous"); Directory.CreateDirectory(previous);
            File.WriteAllText(Path.Combine(previous, "old"), "previous payload");
            PublishVerifiedPayload(stage, previous, root, "win-x64", true);
            Verify(previous, "win-x64", testAssets);
            string retired = Directory.GetDirectories(Path.Combine(root, "retired")).Single();
            if (!File.Exists(Path.Combine(retired, "old"))) throw new Exception("Previous payload was lost.");
            string linuxStage = Path.Combine(root, "linux-stage");
            Directory.CreateDirectory(linuxStage);
            string tarPath = Path.Combine(root, "fixture.tar.gz");
            byte[] elf = new byte[64]; new byte[] { 0x7f, 0x45, 0x4c, 0x46, 2, 1 }.CopyTo(elf, 0); elf[18] = 62;
            using (var file = File.Create(tarPath))
            using (var gzip = new GZipStream(file, CompressionMode.Compress))
            using (var writer = new TarWriter(gzip))
            {
                writer.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "lib/libslang-compiler.so.0.2026.14.1") { DataStream = new MemoryStream(elf) });
                writer.WriteEntry(new PaxTarEntry(TarEntryType.SymbolicLink, "lib/libslang.so") { LinkName = "libslang-compiler.so.0.2026.14.1" });
                writer.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "LICENSE") { DataStream = new MemoryStream("fixture"u8.ToArray()) });
            }
            CopyPayload(tarPath, "Slang", "linux-x64", linuxStage);
            if (Hash(Path.Combine(linuxStage, "libslang.so")) != Hash(Path.Combine(linuxStage, "libslang-compiler.so.0.2026.14.1"))) throw new Exception("TAR link materialization failed.");
            string linuxDxc = Path.Combine(root, "dxc-fixture.tar.gz");
            using (var file = File.Create(linuxDxc))
            using (var gzip = new GZipStream(file, CompressionMode.Compress))
            using (var writer = new TarWriter(gzip))
            {
                foreach (string path in new[] { "lib/libdxcompiler.so", "bin/dxc", "bin/dxv", "lib/libdxil.so" })
                    writer.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, path) { DataStream = new MemoryStream(elf) });
                writer.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "notices/LICENSE") { DataStream = new MemoryStream("fixture"u8.ToArray()) });
            }
            CopyPayload(linuxDxc, "DXC", "linux-x64", linuxStage);
            File.WriteAllBytes(Path.Combine(linuxStage, "slangc"), elf);
            ValidatePayload(linuxStage, "linux-x64");
            if (File.Exists(Path.Combine(linuxStage, "lib/libdxil.so")) || File.Exists(Path.Combine(linuxStage, "libdxcompiler.so"))) throw new Exception("External validator was copied.");
            Console.WriteLine("Native provisioner offline self-test passed (local archive pins, synthetic source-built DXC ZIP/TAR fixtures, receipt round-trip, replacement and inventory checks; no compiler execution).");
        }
        finally { Directory.Delete(root, true); }
    }
}

// Compile-time metadata for both receipt serialization and deserialization.
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(ProvisionNative.Receipt), TypeInfoPropertyName = "Receipt")]
internal partial class ProvisioningJsonContext : JsonSerializerContext
{
}
