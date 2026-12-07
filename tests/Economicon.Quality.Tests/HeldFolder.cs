// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// Holds a <see cref="ScratchFolder"/> against deletion the way a process that has just been killed holds the
/// working directory it was in, and lets it go when disposed. The two platform families refuse a delete for
/// different reasons, so the hold differs: Windows removes a file only once the last handle to it is closed
/// ("DeleteFile marks a file for deletion on close"), while a POSIX unlink succeeds with a handle open and
/// refuses only when the directory holding the file denies write.
/// </summary>
internal sealed class HeldFolder : IDisposable
{
    private const string HeldFile = "held.txt";
    private const UnixFileMode ReadAndSearch = UnixFileMode.UserRead | UnixFileMode.UserExecute;

    private readonly string _directory;
    private readonly FileStream? _openHandle;

    private HeldFolder(string directory, FileStream? openHandle)
    {
        _directory = directory;
        _openHandle = openHandle;
    }

    public static HeldFolder Take(ScratchFolder folder)
    {
        var held = Directory.CreateDirectory(Path.Combine(folder.Root, "held")).FullName;
        var file = Path.Combine(held, HeldFile);
        File.WriteAllText(file, "held");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(held, ReadAndSearch);
            return new HeldFolder(held, openHandle: null);
        }

        // A share mode without Delete: while this handle is open the file cannot be removed, and so neither
        // can the folder holding it.
        return new HeldFolder(held, File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read));
    }

    public void Dispose()
    {
        if (OperatingSystem.IsWindows())
        {
            _openHandle?.Dispose();
            return;
        }

        File.SetUnixFileMode(_directory, ReadAndSearch | UnixFileMode.UserWrite);
    }
}
