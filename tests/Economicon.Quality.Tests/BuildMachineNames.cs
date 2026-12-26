// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Economicon.Quality.Tests;

/// <summary>
/// What a build must carry nothing of: the folder it was built in, the name of whoever was logged in there
/// and the name of that machine. A player downloads every one of these files, so a build naming a path on
/// someone's PC hands that path to everyone who downloads it, and the same commit packed on two machines
/// would not be the same download.
/// </summary>
internal static class BuildMachineNames
{
    /// <summary>How a name may be written in a file: as plain text, and as the two bytes a character takes
    /// in a Windows version resource.</summary>
    private static readonly Encoding[] AsWritten = [Encoding.UTF8, Encoding.Unicode];

    /// <summary>
    /// Every file under <paramref name="folder"/> that names the machine it was packed on, as
    /// "&lt;file&gt;: &lt;what it names&gt;". Empty is a build that could have come from anywhere.
    /// </summary>
    internal static IReadOnlyList<string> NamedUnder(string folder) =>
        NamedUnder(folder, Environment.UserName);

    /// <summary>
    /// The same, reading <paramref name="login"/> as the account that packed, so a test can scan a real
    /// build for the account name a machine other than this one would have been packed by.
    /// </summary>
    internal static IReadOnlyList<string> NamedUnder(string folder, string login) =>
        [.. WhatThePublishWrote(folder)
            .SelectMany(file => NamedIn(File.ReadAllBytes(file), login)
                .Select(name => $"{Path.GetRelativePath(folder, file).Replace('\\', '/')}: {name}"))];

    /// <summary>
    /// The files of the build this machine's compiler and the packing step wrote, which are the only ones a
    /// name of this machine can have reached: the publish copies a package's assemblies and native libraries
    /// byte for byte out of the package cache, so they hold the same bytes whoever packs. What they do hold
    /// is the machine the package itself was built on - the library .NET ships its regular expressions in
    /// names a field <c>_runner</c>, and SDL3-CS carries <c>/home/runner/work/SDL3-CS</c>, the hosted runner
    /// that built it - which is nothing this build can fix and nothing it leaks.
    /// </summary>
    internal static IEnumerable<string> WhatThePublishWrote(string folder)
    {
        var dependencies = ShippedDependencies.Of(folder);
        return Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Where(file => !dependencies.APackageBrought(Path.GetFileName(file)));
    }

    private static string[] NamedIn(byte[] bytes, string login) =>
        [.. Names(login).Where(name => Holds(bytes, name))];

    /// <summary>
    /// The account name is looked for as a folder of its own, between separators, and not as a bare word:
    /// every leak of it is a path through a folder it names - the home folder, or the checkout under it -
    /// while the word on its own is an ordinary identifier that an account called <c>runner</c> or
    /// <c>build</c> would find in half of what a build ships.
    /// </summary>
    private static IEnumerable<string> Names(string login) =>
        [Worktree.Root, Environment.MachineName, $"/{login}/"];

    /// <summary>
    /// Whether <paramref name="bytes"/> holds <paramref name="name"/> however it was written: in either
    /// encoding, and with every way of writing a separator a file may have used - as it came, with the other
    /// system's separator, and with each one doubled the way JSON escapes it.
    /// </summary>
    private static bool Holds(byte[] bytes, string name) =>
        Separations(name).Any(written => AsWritten.Any(
            encoding => bytes.AsSpan().IndexOf(encoding.GetBytes(written)) >= 0));

    private static IEnumerable<string> Separations(string name) =>
        new[]
        {
            name.Replace('\\', '/'),
            name.Replace('/', '\\'),
            name.Replace('/', '\\').Replace("\\", @"\\", StringComparison.Ordinal),
        }.Distinct(StringComparer.Ordinal);
}
