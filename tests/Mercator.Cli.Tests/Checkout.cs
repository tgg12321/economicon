// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Cli.Tests;

/// <summary>The checkout these tests were built in, for a test that has to read what was committed.</summary>
internal static class Checkout
{
    public static string Root { get; } = FindRoot();

    private static string FindRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Mercator.slnx")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException($"No Mercator.slnx above {AppContext.BaseDirectory}.");
    }
}
