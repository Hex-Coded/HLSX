using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

internal static class CollectWindowsDxcRelease
{
    const string EvidenceHash = "d3455e5d7b345d2ee1f4eae8143c3b50722926b20c7a968eaebd6800e7825be9";
    const string Revision = "d355aa8364d34df3f0822ba0de8d1dfc75ae6f48";
    const string NoticePrefix = "source/notices/";
    static readonly (string Path, string Hash)[] Binaries =
    {
        ("bin/dxcompiler.dll", "d6f38a6797b97f69b0dffcc7917a2a78b8af7d0b5771ed4af8c9624b888f101c"),
        ("bin/dxc.exe", "5963487f27d8a2ed1f1305c97a3650713d0c87ee0998c468ba039d3b30c41276"),
        ("bin/dxv.exe", "ec5a9188cd72c2f85f7913433fb655bb48e007d0ed31ed4ffb1896956603ac93")
    };

    public static int Main(string[] args)
    {
        try
        {
            if (args.Length != 2)
                throw new ArgumentException("Run from the HLSX root: dotnet run --file tools/CollectWindowsDxcRelease.cs -- <DXC build directory> <original Windows evidence ZIP>");

            string root = Path.GetFullPath(Environment.CurrentDirectory);
            if (!File.Exists(Path.Combine(root, "HLSX.sln")))
                throw new InvalidOperationException("Run from the HLSX repository root.");

            string build = Path.GetFullPath(args[0]);
            string evidence = Path.GetFullPath(args[1]);
            string output = Path.Combine(root, "artifacts", "native", "win-x64", "hlsx-dxc-1.9.2602.24-win-x64.zip");
            if (!output.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || File.Exists(output))
                throw new IOException("Candidate already exists; move it aside explicitly before collecting another candidate.");
            using var evidenceStream = File.OpenRead(evidence);
            RequireHash(evidenceStream, EvidenceHash, evidence);
            evidenceStream.Position = 0;
            using var source = new ZipArchive(evidenceStream, ZipArchiveMode.Read);
            using (var reader = new StreamReader(RequireEntry(source, "source/revision.txt").Open()))
                if (reader.ReadToEnd().Trim() != Revision)
                    throw new InvalidDataException("Evidence revision mismatch.");

            string temporary = output + "." + Guid.NewGuid().ToString("N") + ".partial";
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            try
            {
                using (var file = new FileStream(temporary, FileMode.CreateNew))
                using (var candidate = new ZipArchive(file, ZipArchiveMode.Create))
                {
                    foreach (var binary in Binaries)
                    {
                        string path = Path.Combine(build, binary.Path);
                        using var input = File.OpenRead(path);
                        RequireHash(input, binary.Hash, path);
                        input.Position = 0;
                        using var destination = candidate.CreateEntry(binary.Path, CompressionLevel.Optimal).Open();
                        input.CopyTo(destination);
                    }

                    foreach (var entry in source.Entries.Where(entry => entry.FullName.StartsWith(NoticePrefix, StringComparison.Ordinal) && !entry.FullName.EndsWith('/')).OrderBy(entry => entry.FullName, StringComparer.Ordinal))
                        Copy(entry, candidate, "notices/" + entry.FullName[NoticePrefix.Length..]);

                    foreach (string name in new[] { "revision.txt", "tag.txt", "submodules.txt", "status.txt" })
                        Copy(RequireEntry(source, "source/" + name), candidate, "provenance/" + name);
                    Copy(RequireEntry(source, "build/binary-hashes.tsv"), candidate, "provenance/binary-hashes.tsv");
                    Write(candidate, "provenance/evidence.sha256", EvidenceHash + "\n");
                    Write(candidate, "provenance/README.txt", "Internal release candidate from the previously qualified source-built DXC. Binary hashes match the recorded Windows evidence. dxv.exe is a qualification tool, not an approved shipping dependency. Retain the original evidence archive for private review. Redistribution is not approved by this tool.\n");
                }

                using (var candidate = ZipFile.OpenRead(temporary))
                {
                    foreach (var binary in Binaries)
                    {
                        using var entry = RequireEntry(candidate, binary.Path).Open();
                        RequireHash(entry, binary.Hash, binary.Path);
                    }
                    foreach (var notice in source.Entries.Where(entry => entry.FullName.StartsWith(NoticePrefix, StringComparison.Ordinal) && !entry.FullName.EndsWith('/')))
                    {
                        using var original = notice.Open();
                        using var copied = RequireEntry(candidate, "notices/" + notice.FullName[NoticePrefix.Length..]).Open();
                        RequireHash(copied, Hash(original), notice.FullName);
                    }
                }

                File.Move(temporary, output);
                using var result = File.OpenRead(output);
                Console.WriteLine($"Candidate: {output}");
                Console.WriteLine($"SHA256: {Hash(result)}");
                return 0;
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }

    static string Hash(Stream input) => Convert.ToHexString(SHA256.HashData(input)).ToLowerInvariant();

    static void RequireHash(Stream input, string expected, string name)
    {
        if (!string.Equals(Hash(input), expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("SHA-256 mismatch: " + name);
    }

    static ZipArchiveEntry RequireEntry(ZipArchive archive, string path) => archive.GetEntry(path) ?? throw new InvalidDataException("Missing entry: " + path);

    static void Copy(ZipArchiveEntry entry, ZipArchive destination, string path)
    {
        using var input = entry.Open();
        using var output = destination.CreateEntry(path, CompressionLevel.Optimal).Open();
        input.CopyTo(output);
    }

    static void Write(ZipArchive archive, string path, string text)
    {
        using var output = new StreamWriter(archive.CreateEntry(path, CompressionLevel.Optimal).Open(), new UTF8Encoding(false));
        output.Write(text);
    }
}
