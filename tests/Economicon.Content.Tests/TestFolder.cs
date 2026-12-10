// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text;

namespace Economicon.Content.Tests;

/// <summary>
/// A new folder under the machine's temporary folder for one test to build a pack in, removed on dispose.
/// Every file is written from its bytes here rather than committed, so nothing a checkout does to a file can
/// change what a byte-for-byte or line-end test reads.
/// </summary>
internal sealed class TestFolder : IDisposable
{
    private const string Prefix = "economicon-content-tests-";

    private readonly List<string> _links = [];

    private TestFolder(string path) => Path = path;

    public string Path { get; }

    public static TestFolder Create()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"{Prefix}{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return new TestFolder(path);
    }

    /// <summary>The full path of a file in this folder, for a test that hands a path to a pack reader.</summary>
    public string PathOf(string relativePath) => Combine(relativePath);

    /// <summary>Writes one file, making the folders above it.</summary>
    public void Write(string relativePath, string text) =>
        WriteBytes(relativePath, Encoding.UTF8.GetBytes(text));

    public void WriteBytes(string relativePath, byte[] bytes)
    {
        var full = Combine(relativePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, bytes);
    }

    /// <summary>
    /// Makes a file of the given length without writing its bytes, so a test can hand the pack a file far
    /// larger than a test should spend time producing.
    /// </summary>
    public void WriteEmptyOfLength(string relativePath, long length)
    {
        var full = Combine(relativePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        using var stream = new FileStream(full, FileMode.Create, FileAccess.Write);
        stream.SetLength(length);
    }

    /// <summary>
    /// Makes a folder link inside this folder pointing at <paramref name="targetFolder"/>: a junction on
    /// Windows, where a symbolic link needs a privilege a busy PC or a build runner may not hold, and a
    /// symbolic link everywhere else. Throws when the link cannot be made, so a test never quietly skips.
    /// </summary>
    public void LinkFolder(string relativePath, string targetFolder)
    {
        var full = Combine(relativePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        _links.Add(full);
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(full, targetFolder);
            return;
        }

        using var mklink = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", full, targetFolder])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        })!;
        var said = mklink.StandardOutput.ReadToEnd() + mklink.StandardError.ReadToEnd();
        mklink.WaitForExit();
        if (mklink.ExitCode != 0 || !Directory.Exists(full))
        {
            throw new IOException($"could not make a junction at '{full}': {said.Trim()}");
        }
    }

    /// <summary>
    /// Writes two files whose paths differ only in case and says whether the file system kept both, which
    /// only Linux does: Windows and macOS fold the second name onto the first.
    /// </summary>
    public bool HoldsBothCasesOf(string onePath, string otherPath)
    {
        Write(onePath, "{}");
        Write(otherPath, "{}");
        return Directory.GetFiles(System.IO.Path.GetDirectoryName(Combine(onePath))!).Length == 2;
    }

    /// <summary>
    /// Writes a file whose name the local file system may refuse, and says whether it kept it. Used where a
    /// name is legal on one operating system and impossible on another.
    /// </summary>
    public bool TryWriteAwkwardName(string relativePath)
    {
        // No folder is made here: the name goes to the file system exactly as given, so the file system is
        // the one that decides whether a character in it is part of a name or a separator.
        var full = Path + System.IO.Path.DirectorySeparatorChar + relativePath;
        try
        {
            File.WriteAllText(full, "{}");
        }
        catch (IOException)
        {
            return false;
        }

        return File.Exists(full);
    }

    public void Dispose()
    {
        // A recursive delete cannot be undone, so it runs only on a path this folder made: under the
        // machine's temporary folder, named with this class's own prefix. A link is removed as a link first,
        // or Windows refuses the delete and a recursive delete could reach through it.
        var expected = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Prefix);
        if (!Path.StartsWith(expected, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Not deleting '{Path}': it is not a folder this test made.");
        }

        foreach (var link in _links)
        {
            if (Directory.Exists(link))
            {
                Directory.Delete(link);
            }
        }

        Directory.Delete(Path, recursive: true);
    }

    private string Combine(string relativePath) =>
        System.IO.Path.Combine(Path, relativePath.Replace('/', System.IO.Path.DirectorySeparatorChar));
}
