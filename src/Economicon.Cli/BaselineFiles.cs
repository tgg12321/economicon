// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Economicon.Cli;

/// <summary>
/// The file system under the baselines: reading, writing and deleting one of their files, with every failure
/// that is not about a file's contents raised as the engine error <c>econ bench</c> reports
/// (work/m1-measurement/progress.md, T22). A path nothing is at yet is not a failure: it is a machine that
/// has no baseline yet, which <see cref="BaselineFile"/> reports as no baselines at all.
/// </summary>
internal static class BaselineFiles
{
    private static readonly UTF8Encoding Utf8WithoutByteOrderMark = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>The full path of <paramref name="path"/>, which the report and every message name.</summary>
    /// <exception cref="InvalidOperationException">It is no path at all.</exception>
    // IOException covers the PathTooLongException under it; the other two are what a path the operating
    // system cannot make sense of raises.
    public static string FullPathOf(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        try
        {
            return Path.GetFullPath(path);
        }
        catch (ArgumentException noPath)
        {
            throw NoPath(path, noPath);
        }
        catch (NotSupportedException noPath)
        {
            throw NoPath(path, noPath);
        }
        catch (IOException noPath)
        {
            throw NoPath(path, noPath);
        }
    }

    /// <summary>Whether there is a file at <paramref name="path"/> to read.</summary>
    /// <exception cref="InvalidOperationException">What is there is not a file.</exception>
    public static bool Exists(string path)
    {
        if (Directory.Exists(path))
        {
            throw CannotRead(path, "it is a folder, not a file.");
        }

        return File.Exists(path);
    }

    /// <summary>The lines of the file at <paramref name="path"/>.</summary>
    /// <exception cref="InvalidOperationException">It cannot be read.</exception>
    public static string[] LinesOf(string path)
    {
        try
        {
            return File.ReadAllLines(path);
        }
        catch (IOException cannotRead)
        {
            throw CannotRead(path, cannotRead.Message);
        }
        catch (UnauthorizedAccessException cannotRead)
        {
            throw CannotRead(path, cannotRead.Message);
        }
    }

    /// <summary>
    /// Checks that the file at <paramref name="path"/> can be written, before anything is measured to put in
    /// it: a run that cannot store what it measures does not spend the measurement first. The file is opened
    /// and closed, never created, so a check that holds up leaves the folder as it found it.
    /// </summary>
    /// <exception cref="InvalidOperationException">It cannot be written.</exception>
    public static void CheckCanBeWritten(string path)
    {
        if (Directory.Exists(path))
        {
            throw CannotWrite(path, "it is a folder, not a file.");
        }

        if (Path.GetDirectoryName(path) is { Length: > 0 } folder && !Directory.Exists(folder))
        {
            throw CannotWrite(path, $"its folder '{folder}' does not exist.");
        }

        // Nothing is there to be written over, and the folder it would be written in is there.
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.Read);
        }
        catch (IOException cannotWrite)
        {
            throw CannotWrite(path, cannotWrite.Message);
        }
        catch (UnauthorizedAccessException cannotWrite)
        {
            throw CannotWrite(path, cannotWrite.Message);
        }
    }

    /// <summary>Writes <paramref name="lines"/> to <paramref name="path"/> as UTF-8 without a byte order mark.</summary>
    /// <exception cref="InvalidOperationException">It cannot be written.</exception>
    public static void Write(string path, string lines)
    {
        try
        {
            File.WriteAllText(path, lines, Utf8WithoutByteOrderMark);
        }
        catch (IOException cannotWrite)
        {
            throw CannotWrite(path, cannotWrite.Message);
        }
        catch (UnauthorizedAccessException cannotWrite)
        {
            throw CannotWrite(path, cannotWrite.Message);
        }
    }

    /// <summary>Deletes the file at <paramref name="path"/>, which may not be there.</summary>
    /// <exception cref="InvalidOperationException">It is there and cannot be deleted.</exception>
    public static void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException cannotDelete)
        {
            throw CannotWrite(path, cannotDelete.Message);
        }
        catch (UnauthorizedAccessException cannotDelete)
        {
            throw CannotWrite(path, cannotDelete.Message);
        }
    }

    // The same words the contents of a bad file are reported in (BaselineEntry.Read, BaselineFile.ReadFrom),
    // so every reason the baselines could not be used reads alike and names the file.
    private static InvalidOperationException CannotRead(string path, string why) =>
        new($"Cannot read '{path}' as baselines: {why}");

    private static InvalidOperationException CannotWrite(string path, string why) =>
        new($"Cannot write '{path}': {why}");

    private static InvalidOperationException NoPath(string path, Exception why) =>
        new($"Cannot use '{path}' as a baseline file: {why.Message}", why);
}
