// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports.Tests;

/// <summary>
/// Holds a run's marker so that nothing may replace it, and lets it go when disposed. Windows refuses to give
/// the name of an open file to another. Linux and macOS replace a file whoever has it open, and refuse only
/// when the folder denies write, so there the folder does; the name a marker is written under is made
/// beforehand, because a file that is already there can still be written to.
/// </summary>
internal sealed class HeldMarker : IDisposable
{
    /// <summary>What the engine adds to a marker's name while it writes one, before it is moved into place.</summary>
    private const string BeingWritten = ".writing";

    private const UnixFileMode ReadAndSearch = UnixFileMode.UserRead | UnixFileMode.UserExecute;

    // Longer than one write of a marker takes from its first byte to its last, and shorter than the engine
    // waits before it tries a refused write again.
    private static readonly TimeSpan WithinOneWrite = TimeSpan.FromMilliseconds(100);

    private readonly string _marker;
    private readonly FileStream? _open;

    private HeldMarker(string marker, FileStream? open)
    {
        _marker = marker;
        _open = open;
    }

    private string Folder => Path.GetDirectoryName(_marker)!;

    /// <summary>
    /// Holds <paramref name="marker"/>; <paramref name="how"/> is what the hold still allows on Windows.
    /// </summary>
    internal static HeldMarker Take(string marker, FileShare how)
    {
        if (OperatingSystem.IsWindows())
        {
            return new HeldMarker(marker, new FileStream(marker, FileMode.Open, FileAccess.Read, how));
        }

        File.WriteAllText(marker + BeingWritten, string.Empty);
        var held = new HeldMarker(marker, open: null);
        File.SetUnixFileMode(held.Folder, ReadAndSearch);
        return held;
    }

    /// <summary>
    /// Waits until a marker was written and this hold refused it. On Windows the written file appears and is
    /// taken away again. Where the folder denies write it cannot be taken away, so there the sign is that it
    /// is written a second time: only a refused write is tried again.
    /// </summary>
    internal bool RefusesAWriteWithin(TimeSpan patience)
    {
        var beingWritten = new FileInfo(_marker + BeingWritten);
        if (OperatingSystem.IsWindows())
        {
            return SpinWait.SpinUntil(() => File.Exists(beingWritten.FullName), patience)
                && SpinWait.SpinUntil(() => !File.Exists(beingWritten.FullName), patience);
        }

        return SpinWait.SpinUntil(() => LengthNow(beingWritten) > 0, patience)
            && ItIsWrittenAgain(beingWritten, beingWritten.LastWriteTimeUtc + WithinOneWrite, patience);
    }

    public void Dispose()
    {
        _open?.Dispose();
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(Folder, ReadAndSearch | UnixFileMode.UserWrite);
        }
    }

    private static bool ItIsWrittenAgain(FileInfo file, DateTime after, TimeSpan patience) =>
        SpinWait.SpinUntil(() => LengthNow(file) > 0 && file.LastWriteTimeUtc > after, patience);

    private static long LengthNow(FileInfo file)
    {
        file.Refresh();
        return file.Length;
    }
}
