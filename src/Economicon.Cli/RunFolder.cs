// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;

namespace Economicon.Cli;

/// <summary>
/// A folder of its own for one run under the runs folder a verb was given (<c>--runs</c>): the ID it is
/// named by and the files it holds. An ID is never reused and a file is never written over, so a run can
/// only ever add to what the runs folder holds (<c>econ diag</c> and <c>econ run</c> both go through this).
/// </summary>
internal sealed record RunFolder(string RunId, string Path)
{
    // Six hex digits: 16.7 million names in a second, which is what keeps two runs started in the same
    // second apart with nothing for them to coordinate.
    private const int RandomIdDigits = 6;

    /// <summary>
    /// Makes a new folder under <paramref name="runsFolder"/>, named by an ID of the second it started and
    /// random digits, so run folders sort by time and two runs started in the same second - by this process
    /// or another - still get folders of their own.
    /// </summary>
    /// <exception cref="IOException">The runs folder cannot be made or written in.</exception>
    public static RunFolder New(string runsFolder, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(runsFolder);
        ArgumentNullException.ThrowIfNull(time);

        var started = time.GetUtcNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var id = $"{started}-{RandomNumberGenerator.GetHexString(RandomIdDigits, lowercase: true)}";
        return new RunFolder(id, Directory.CreateDirectory(System.IO.Path.Combine(runsFolder, id)).FullName);
    }

    /// <summary>
    /// A folder of its own for one world of a sweep, under this one and named by it: the sweep's report and
    /// each world's own report then live in one tree, and a world's ID says which sweep it was part of.
    /// </summary>
    /// <exception cref="IOException">The folder cannot be made.</exception>
    public RunFolder Under(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return new RunFolder(
            $"{RunId}/{name}", Directory.CreateDirectory(System.IO.Path.Combine(Path, name)).FullName);
    }

    /// <summary>The path a file of this name has in the folder, whether it was written or not.</summary>
    public string PathOf(string file) => System.IO.Path.Combine(Path, file);

    /// <summary>
    /// Makes a file of this name in the folder, for writing, and for reading too where the run reads back
    /// what it wrote (<see cref="RunFiles.Hitches"/>).
    /// </summary>
    /// <exception cref="IOException">
    /// The folder already holds a file of that name: a run never writes over another run's file, whatever
    /// the ID.
    /// </exception>
    public FileStream CreateFile(string file, FileAccess access = FileAccess.Write) =>
        new(PathOf(file), FileMode.CreateNew, access);
}
