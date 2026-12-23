// SPDX-License-Identifier: AGPL-3.0-only

using System.IO.Compression;
using System.Text;

namespace Economicon.Cli.Tests;

/// <summary>
/// A new folder under the machine's temporary folder holding the test packs of one test, removed on dispose.
/// The packs are built here rather than committed, so nothing a checkout does to a file changes what
/// <c>econ content</c> reads, and they carry no game meaning: the sample base pack and the sample data mod
/// belong to later goals.
/// </summary>
internal sealed class PackFolder : IDisposable
{
    private const string Prefix = "economicon-content-cli-tests-";

    private PackFolder(string path) => Path = path;

    public string Path { get; }

    public static PackFolder Create()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"{Prefix}{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return new PackFolder(path);
    }

    /// <summary>
    /// The one assembly a pack that carries code names. A pack that says it carries code has to say which
    /// file that is, so a pack built with <c>carriesCode</c> has to hold this path too.
    /// </summary>
    public const string CodePath = "code/mod.dll";

    // What naming CodePath looks like in a manifest, as the tail of the field before it.
    private const string Carries = $$"""
        ,
          "assemblies": [{ "path": "{{CodePath}}", "runs": "simulation" }]
        """;

    /// <summary>
    /// A manifest declaring a pack, as a modder would write one. <paramref name="dependencies"/> holds the
    /// packs it needs separated by <c>;</c> (not <c>,</c>, which a version range itself writes), each either
    /// a pack ID alone or a pack ID and a range with a space between them.
    /// </summary>
    public static string Manifest(
        string id,
        string dependencies = "",
        string gameVersions = "(,)",
        bool carriesCode = false,
        string version = "1.0.0")
    {
        var needs = string.Join(", ", dependencies.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(each => Entry(each.Trim())));
        return $$"""
            {
              "id": "{{id}}",
              "version": "{{version}}",
              "gameVersions": "{{gameVersions}}",
              "dependencies": [{{needs}}],
              "carriesCode": {{(carriesCode ? "true" : "false")}}{{(carriesCode ? Carries : string.Empty)}}
            }
            """;
    }

    /// <summary>A folder pack named <paramref name="folderName"/> on disk, with no manifest when none is given.</summary>
    public string Pack(string folderName, string? manifest, params (string Path, string Text)[] files)
    {
        if (manifest is not null)
        {
            Write($"{folderName}/pack.json", manifest);
        }

        foreach (var file in files)
        {
            Write($"{folderName}/{file.Path}", file.Text);
        }

        return PathOf(folderName);
    }

    /// <summary>
    /// A folder pack of this name carrying <paramref name="code"/> as the one assembly its manifest names,
    /// which is what a pack with a mod in it looks like: the bytes are written here as any other file would
    /// be, so nothing of the test's own build decides how the loader reaches them.
    /// </summary>
    /// <param name="folderName">What the folder and the pack it holds are called.</param>
    /// <param name="code">The bytes of the one assembly the manifest names.</param>
    /// <param name="files">
    /// The content files the pack carries beside that code, which is what a mod shipping defs of its own
    /// type looks like.
    /// </param>
    public string PackCarrying(string folderName, byte[] code, params (string Path, string Text)[] files)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(files);

        Write($"{folderName}/pack.json", Manifest(folderName, carriesCode: true));
        WriteBytes($"{folderName}/{CodePath}", code);
        foreach (var file in files)
        {
            Write($"{folderName}/{file.Path}", file.Text);
        }

        return PathOf(folderName);
    }

    /// <summary>
    /// The private library a pack carries for its own mod. A library is found by the file named after its
    /// assembly, so this path is the library's own assembly name and not a name of the test's choosing.
    /// </summary>
    public const string LibraryPath = "code/TestLibrary.dll";

    /// <summary>
    /// A folder pack of this name carrying a mod and the private library that mod is built on, which is what
    /// a mod shipped with a library of its own looks like. The library is written as a plain file beside the
    /// mod: nothing of the test's own build puts it where the run's own loader would find it.
    /// </summary>
    public string PackCarryingItsOwnLibrary(string folderName, byte[] code, byte[] library)
    {
        ArgumentNullException.ThrowIfNull(library);

        PackCarrying(folderName, code);
        WriteBytes($"{folderName}/{LibraryPath}", library);
        return PathOf(folderName);
    }

    /// <summary>
    /// The folder pack of this name as an archive beside it, entry for entry. A pack built file by file and
    /// then zipped up is the one way to have a folder pack and a zip pack of exactly the same content, which
    /// is what a test comparing the two shapes of one pack needs.
    /// </summary>
    public string ZippedUp(string folderName)
    {
        var full = PathOf($"{folderName}.zip");
        ZipFile.CreateFromDirectory(PathOf(folderName), full);
        return full;
    }

    /// <summary>
    /// The presentation assembly a pack carrying both halves of a mod names. A headless host skips it, so
    /// nothing ever reads the bytes written there.
    /// </summary>
    public const string PresentationCodePath = "code/screens.dll";

    /// <summary>
    /// A folder pack of this name whose manifest names a simulation assembly and a presentation one, both
    /// holding <paramref name="code"/>: what a pack carrying a mod and its screens looks like. The same
    /// bytes stand in for both, so a tier read off the presentation half would be the simulation half's and
    /// a listing that leaves it unread is the only one that can say nothing about its tier.
    /// </summary>
    public string PackCarryingBothHalves(string folderName, byte[] code)
    {
        ArgumentNullException.ThrowIfNull(code);

        Write($"{folderName}/pack.json", $$"""
            {
              "id": "{{folderName}}",
              "version": "1.0.0",
              "gameVersions": "(,)",
              "dependencies": [],
              "carriesCode": true,
              "assemblies": [
                { "path": "{{CodePath}}", "runs": "simulation" },
                { "path": "{{PresentationCodePath}}", "runs": "presentation" }
              ]
            }
            """);
        WriteBytes($"{folderName}/{CodePath}", code);
        WriteBytes($"{folderName}/{PresentationCodePath}", code);
        return PathOf(folderName);
    }

    /// <summary>
    /// One of the presentation assemblies a pack naming more than a page of a listing holds carries, under
    /// its own number. A headless host never reads one of these, so what the file holds does not matter;
    /// what the pack is for is how many assemblies its manifest names.
    /// </summary>
    public static string ScreensPath(int at) => FormattableString.Invariant($"code/screens-{at}.dll");

    /// <summary>
    /// A folder pack of this name carrying a mod and <paramref name="screens"/> presentation assemblies
    /// beside it, which is what a pack naming more assemblies than one page of a listing holds looks like.
    /// </summary>
    public string PackCarryingManyAssemblies(string folderName, byte[] code, int screens)
    {
        ArgumentNullException.ThrowIfNull(code);

        var named = string.Join(", ", new[] { $$"""{ "path": "{{CodePath}}", "runs": "simulation" }""" }
            .Concat(Enumerable.Range(0, screens).Select(at =>
                $$"""{ "path": "{{ScreensPath(at)}}", "runs": "presentation" }""")));
        Write($"{folderName}/pack.json", $$"""
            {
              "id": "{{folderName}}",
              "version": "1.0.0",
              "gameVersions": "(,)",
              "dependencies": [],
              "carriesCode": true,
              "assemblies": [{{named}}]
            }
            """);
        WriteBytes($"{folderName}/{CodePath}", code);
        for (var at = 0; at < screens; at++)
        {
            WriteBytes($"{folderName}/{ScreensPath(at)}", "a screen this host never reads"u8.ToArray());
        }

        return PathOf(folderName);
    }

    /// <summary>The same pack as a zip archive, which loading must read exactly as it reads a folder.</summary>
    public string Zip(string name, string manifest, params (string Path, string Text)[] files)
    {
        var full = PathOf($"{name}.zip");
        (string Path, string Text)[] entries = [("pack.json", manifest), .. files];
        using var archive = ZipFile.Open(full, ZipArchiveMode.Create);
        foreach (var file in entries)
        {
            using var writing = archive.CreateEntry(file.Path, CompressionLevel.Optimal).Open();
            writing.Write(Encoding.UTF8.GetBytes(file.Text));
        }

        return full;
    }

    /// <summary>
    /// A zip pack of this name under <paramref name="manifest"/>, carrying <paramref name="code"/> as the one
    /// assembly that manifest names: a mod shipped as an archive, whose bytes a load can really read.
    /// </summary>
    public string ZipCarrying(string name, string manifest, byte[] code)
    {
        ArgumentNullException.ThrowIfNull(code);

        var full = PathOf($"{name}.zip");
        using var archive = ZipFile.Open(full, ZipArchiveMode.Create);
        WriteEntry(archive, "pack.json", Encoding.UTF8.GetBytes(manifest));
        WriteEntry(archive, CodePath, code);
        return full;
    }

    private static void WriteEntry(ZipArchive archive, string path, byte[] bytes)
    {
        using var writing = archive.CreateEntry(path, CompressionLevel.Optimal).Open();
        writing.Write(bytes);
    }

    /// <summary>A file that is not a folder and not an archive either, which loading must refuse as one.</summary>
    public string NotAnArchive(string name)
    {
        var full = PathOf($"{name}.zip");
        File.WriteAllText(full, "this is not an archive", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return full;
    }

    /// <summary>The full path of something in this folder, whether or not it is there.</summary>
    public string PathOf(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        // A recursive delete cannot be undone, so it runs only on a path this class made: under the
        // machine's temporary folder, named with this class's own prefix.
        var expected = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Prefix);
        if (!Path.StartsWith(expected, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Not deleting '{Path}': it is not a folder this test made.");
        }

        Directory.Delete(Path, recursive: true);
    }

    /// <summary>
    /// One dependency entry: a pack ID alone as the bare string a manifest has always written, and a pack ID
    /// with a range after it as the entry form that carries one.
    /// </summary>
    private static string Entry(string dependsOn)
    {
        var space = dependsOn.IndexOf(' ', StringComparison.Ordinal);
        return space < 0
            ? $"\"{dependsOn}\""
            : $"{{ \"id\": \"{dependsOn[..space]}\", \"versions\": \"{dependsOn[(space + 1)..]}\" }}";
    }

    private void WriteBytes(string relativePath, byte[] bytes)
    {
        var full = PathOf(relativePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, bytes);
    }

    private void Write(string relativePath, string text)
    {
        var full = PathOf(relativePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }
}
