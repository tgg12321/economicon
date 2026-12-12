// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// Where <c>econ bench --pictures &lt;folder&gt;</c> puts the pictures of a pass and what it calls them. The
/// folder is made before the first tick, so a pass that could not keep its pictures is not spent first, and
/// every failure reaches the verb as one <see cref="InvalidOperationException"/> naming the path, as a
/// baseline file's does (<see cref="BaselineFiles"/>).
/// </summary>
internal static class PictureFiles
{
    private const string PictureExtension = ".png";

    /// <summary>
    /// The folder as one full path, made if nothing is there yet: the option names where the owner wants the
    /// pictures, and every message and report says the same path for it whatever he typed.
    /// </summary>
    public static string Folder(string asked)
    {
        try
        {
            return Directory.CreateDirectory(asked).FullName;
        }
        catch (ArgumentException why)
        {
            throw CannotUse(asked, why);
        }
        catch (NotSupportedException why)
        {
            throw CannotUse(asked, why);
        }
        catch (IOException why)
        {
            throw CannotUse(asked, why);
        }
        catch (UnauthorizedAccessException why)
        {
            throw CannotUse(asked, why);
        }
    }

    /// <summary>
    /// The picture this scenario saved of its latest pass, or none for a scenario that draws nothing. The
    /// scenario is handed the path under <paramref name="folder"/> and answers with the path it wrote.
    /// </summary>
    public static string? SavedBy(BenchmarkScenario scenario, string folder)
    {
        if (scenario.SavePicture is not { } save)
        {
            return null;
        }

        // A scenario's name is 'pack:name', and ':' cannot be in a file's name on Windows.
        var path = Path.Combine(folder, scenario.Name.Replace(':', '-') + PictureExtension);
        try
        {
            return save(path);
        }
        catch (IOException why)
        {
            throw CannotWrite(path, why);
        }
        catch (UnauthorizedAccessException why)
        {
            throw CannotWrite(path, why);
        }
    }

    private static InvalidOperationException CannotUse(string folder, Exception why) =>
        new($"Cannot use '{folder}' as the folder for this pass's pictures: {why.Message}", why);

    private static InvalidOperationException CannotWrite(string path, Exception why) =>
        new($"Cannot write the picture '{path}': {why.Message}", why);
}
