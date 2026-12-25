// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The folder a modder copies: the mod of the idle game as it is committed, read the way he receives it.
/// What it has to be is a pack of files and nothing else - a manifest that says it carries no code, not one
/// byte of an assembly anywhere under it - and a readme whose every path still leads somewhere, so the first
/// thing a modder reads is not out of date (work/m7-idle-mods/goal.md, "Data mod").
/// </summary>
public class IdleGameModPackTests
{
    /// <summary>The mod as it is committed, which is the folder a modder is handed.</summary>
    private static string Folder => Path.Combine(Worktree.Root, "samples", "IdleGameMod");

    /// <summary>
    /// What an assembly starts with, whatever it is called: the two bytes every Windows PE image opens with,
    /// which is what a loader would see. Checked over the bytes rather than over the name, so a renamed or
    /// extensionless assembly is found too.
    /// </summary>
    private static readonly byte[] TheBytesAnAssemblyStartsWith = [(byte)'M', (byte)'Z'];

    [Test]
    public void TheModsFolder_IsOnDiskWhereTheReadsBelowLookForIt()
    {
        // Without this the reads could pass by finding nothing to read: a moved or renamed mod folder would
        // leave them walking an empty list of files.
        Assert.That(FilesOfTheMod(), Is.Not.Empty);
    }

    [Test]
    public void Manifest_OfTheMod_SaysItCarriesNoCode()
    {
        var read = PackManifest.Read(
            "samples/IdleGameMod/pack", File.ReadAllBytes(Path.Combine(Folder, "pack", PackManifest.FileName)));

        Assert.Multiple(() =>
        {
            Assert.That(read.Error, Is.Null);
            Assert.That(read.Manifest!.CarriesCode, Is.False);
            Assert.That(read.Manifest!.Assemblies, Is.Empty);
        });
    }

    // The bug this catches: a mod held up as the files-only example quietly gaining an assembly, so the one
    // thing it is meant to prove - that this much of a game is reachable without code - stops being true.
    [Test]
    public void Files_OfTheMod_AreNoneOfThemAnAssembly()
    {
        var assemblies = FilesOfTheMod().Where(IsAnAssembly);

        Assert.That(assemblies, Is.Empty);
    }

    // The bug this catches: a readme that sends a modder to a file that has since been renamed or moved, which
    // nothing else would notice because nobody runs a readme.
    [Test]
    public void Readme_OfTheMod_NamesOnlyPathsThatExist()
    {
        var missing = PathsNamedInTheReadme().Where(path => !Exists(path));

        Assert.That(missing, Is.Empty);
    }

    // The bug this catches: a readme that never gets as far as a command, leaving a modder with files he
    // cannot check or play.
    [Test]
    public void Readme_OfTheMod_NamesTheModsOwnTwoFiles_AndTheCommandsThatCheckAndPlayIt()
    {
        var readme = File.ReadAllText(Path.Combine(Folder, "README.md"));

        Assert.Multiple(() =>
        {
            Assert.That(readme, Does.Contain("pack/pack.json"));
            Assert.That(readme, Does.Contain("pack/defs/changes.json"));
            Assert.That(readme, Does.Contain("econ content validate"));
            Assert.That(readme, Does.Contain("econ run"));
        });
    }

    // The bug this catches: the mod growing the pack that restyles a screen and adds a language while the
    // readme still says the mod is two files, leaving a modder with no idea how either was done.
    [Test]
    public void Readme_OfTheMod_SaysHowAScreenIsRestyledAndALanguageAdded()
    {
        var readme = File.ReadAllText(Path.Combine(Folder, "README.md"));

        Assert.Multiple(() =>
        {
            Assert.That(readme, Does.Contain("screens/pack.json"));
            Assert.That(readme, Does.Contain("screens/defs/look.json"));
            Assert.That(readme, Does.Contain("screens/defs/texts.json"));
            Assert.That(readme, Does.Contain("style class"), "how one screen alone is restyled");
            Assert.That(readme, Does.Contain("language"), "and how a language is added");
        });
    }

    /// <summary>
    /// Every path the readme names, as it names it: a word inside a fenced or inline code span that carries a
    /// separator, which is what a path a modder would type or open looks like. Options and bare words are not
    /// paths and are left out.
    /// </summary>
    private static string[] PathsNamedInTheReadme()
    {
        var readme = File.ReadAllText(Path.Combine(Folder, "README.md"));
        return
        [
            .. readme
                .Split('`', StringSplitOptions.None)
                .Where(static (_, at) => at % 2 == 1)
                .SelectMany(static span => span.Split(
                    [' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries))
                .Where(static word => word.Contains('/', StringComparison.Ordinal))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];
    }

    /// <summary>
    /// Whether a path the readme names leads somewhere. The readme's paths are written from the folder the
    /// commands are run in - the one holding econ, where the packs and scenarios are published under the same
    /// paths they have in a checkout - so that folder is where they are resolved from.
    /// </summary>
    private static bool Exists(string path)
    {
        var full = Path.GetFullPath(Path.Combine(Worktree.Root, path));
        return File.Exists(full) || Directory.Exists(full);
    }

    private static bool IsAnAssembly(string file)
    {
        using var stream = File.OpenRead(file);
        var opening = new byte[TheBytesAnAssemblyStartsWith.Length];
        return stream.ReadAtLeast(opening, opening.Length, throwOnEndOfStream: false) == opening.Length
            && opening.AsSpan().SequenceEqual(TheBytesAnAssemblyStartsWith);
    }

    private static string[] FilesOfTheMod() =>
        [.. Directory.EnumerateFiles(Folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];
}
