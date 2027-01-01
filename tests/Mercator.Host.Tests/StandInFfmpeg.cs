// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Host.Tests;

/// <summary>
/// What this test program does when a recording runs it as the player's ffmpeg: it keeps the raw pictures it is
/// fed in the file it is told to write, or refuses them where the file's name asks it to.
/// </summary>
internal static class StandInFfmpeg
{
    internal const string NameThatIsRefused = "refused";

    internal static bool IsAskedFor(string[] arguments) => arguments.Contains("rawvideo", StringComparer.Ordinal);

    internal static int Run(string[] arguments)
    {
        var file = arguments[^1];
        if (Path.GetFileName(file).StartsWith(NameThatIsRefused, StringComparison.Ordinal))
        {
            Console.Error.WriteLine("Unknown encoder 'h264'");
            return 1;
        }

        using var pictures = Console.OpenStandardInput();
        using var output = File.Create(file);
        pictures.CopyTo(output);
        return 0;
    }
}
