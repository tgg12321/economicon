// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The trail <c>econ hash-trail content</c>: the two fingerprint lines CI puts side by side, one for the
/// engine's own generated pack and one for that pack with a mod pack over it. Both lines load content of
/// twenty thousand defs, which is what CI measures too, so these are slow-tier.
/// </summary>
public class ContentTrailTests
{
    // The defs each line's content hash covers: the pack's own, and the pack's less the mod's removes plus
    // the defs the mod adds. A line that covered none would still compare green between machines.
    private const int DefsOfThePack = 20_000;

    private const int DefsWithTheMod = 24_500;

    [Test]
    [Category("Slow")]
    public void HashTrailContent_WritesOneLinePerLoad_WithTheNumberAndThePartsItIsMadeOf()
    {
        var lines = Written();

        Assert.Multiple(() =>
        {
            Assert.That(lines, Has.Length.EqualTo(2));
            Assert.That(lines[0], Does.Match(
                @"^content:one-pack value=0x[0-9A-F]{16} pack=contentread/1\.0\.0( module=\S+/\S+){2,} "
                    + $@"defs={DefsOfThePack} hash=0x[0-9A-F]{{16}}$"));
            Assert.That(lines[1], Does.Match(
                @"^content:pack-and-mod value=0x[0-9A-F]{16} pack=contentread/1\.0\.0 "
                    + @"pack=contentreadmod/1\.0\.0( module=\S+/\S+){2,} "
                    + $@"defs={DefsWithTheMod} hash=0x[0-9A-F]{{16}}$"));
        });
    }

    // A line that fingerprinted the pack below the mod twice would say the same thing on both lines, and
    // compare green on every machine while the mod's patches, replaces, removes and added defs reached
    // nothing.
    [Test]
    [Category("Slow")]
    public void HashTrailContent_WithAModOverThePack_WritesAnotherNumberAndAnotherContentHash()
    {
        var lines = Written();

        Assert.Multiple(() =>
        {
            Assert.That(Field(lines[1], "value="), Is.Not.EqualTo(Field(lines[0], "value=")));
            Assert.That(Field(lines[1], "hash="), Is.Not.EqualTo(Field(lines[0], "hash=")));
        });
    }

    // Two runs in one process: the same bytes, which is what a comparison between two machines needs before
    // it can mean anything.
    [Test]
    [Category("Slow")]
    public void HashTrailContent_RunTwiceInOneProcess_WritesTheSameBytes()
    {
        using var folder = TrailFolder.Create();

        Write(folder.Trail);
        var first = File.ReadAllBytes(folder.Trail);
        Write(folder.Trail);

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllBytes(folder.Trail), Is.EqualTo(first));
            Assert.That(first, Has.None.EqualTo((byte)'\r'));
            Assert.That(first[^1], Is.EqualTo((byte)'\n'));
        });
    }

    private static string[] Written()
    {
        using var folder = TrailFolder.Create();

        Write(folder.Trail);

        return File.ReadAllText(folder.Trail).Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    private static void Write(string path)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["hash-trail", ContentTrail.Name, "--out", path], output, error);

        Assert.That(exitCode, Is.Zero, error.ToString());
    }

    // What one field of a line holds, by the name it is written under.
    private static string Field(string line, string name) =>
        line.Split(' ').Single(piece => piece.StartsWith(name, StringComparison.Ordinal));
}
