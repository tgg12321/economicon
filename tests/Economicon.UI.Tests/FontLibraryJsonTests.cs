// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The fonts a library holds, read back from their JSON, so an agent can see which fonts the engine was
/// given and which of them it can draw with (work/m4-text/goal.md, *Visibility*).
/// </summary>
public class FontLibraryJsonTests
{
    [Test]
    public void Write_AFontRead_AFontRefusedAndAFontStillLoading_SaysWhichIsWhich()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var files = new FontFiles();
        var fonts = new FontLibrary(
            files.Read, BoxFonts.LargestFontBytes, log.CreateLogger("engine:text"));
        fonts.Register(new NamespacedId("testpack:body"), files.OfABoxFont());
        fonts.Register(new NamespacedId("testpack:damaged"), FontFiles.Damaged);
        var loading = new ThreadOfItsOwn(() => fonts.Load());
        loading.Join();
        fonts.Register(new NamespacedId("testpack:heading"), files.OfABoxFont());
        using var output = new MemoryStream();

        FontLibraryJson.Write(fonts, output);

        using var read = JsonDocument.Parse(output.ToArray());
        var written = read.RootElement.GetProperty("fonts").EnumerateArray().ToArray();
        Assert.That(written, Has.Length.EqualTo(3));
        Assert.That(Described(written[0]), Is.EqualTo((0, "testpack:body", "ready")));
        Assert.That(Described(written[1]), Is.EqualTo((1, "testpack:damaged", "unreadable")));
        Assert.That(Described(written[2]), Is.EqualTo((2, "testpack:heading", "loading")));
        Assert.That(written[1].GetProperty("microsecondsToLoad").GetInt64(), Is.Zero);

        // Nothing here came from a pack, so both fields that would name one are there and empty.
        Assert.That(From(written[0]), Is.EqualTo(("", "")));
    }

    [Test]
    public void Write_AFontRegisteredFromAPack_NamesThePackAndTheFileItCameFrom()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        using var packs = PackSet.Open([Path.Combine(AppContext.BaseDirectory, "testpacks", "testpack-base-game-fonts")]);
        var fonts = new FontLibrary(
            BoxFontFile.Read, BoxFonts.LargestFontBytes, log.CreateLogger("engine:text"));
        fonts.RegisterFromPacks(packs.Lookup, new NamespacedId("testpack.fonts-base:body"));
        using var output = new MemoryStream();

        FontLibraryJson.Write(fonts, output);

        using var read = JsonDocument.Parse(output.ToArray());
        var written = read.RootElement.GetProperty("fonts").EnumerateArray().Single();
        Assert.That(
            From(written),
            Is.EqualTo(("testpack.fonts-base", "fonts/testpack.fonts-base/body.ttf")));
    }

    [Test]
    public void Write_ALibraryWithNoFontsInIt_IsAnObjectWithAnEmptyList()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var fonts = new FontLibrary(
            new FontFiles().Read, BoxFonts.LargestFontBytes, log.CreateLogger("engine:text"));
        using var output = new MemoryStream();

        FontLibraryJson.Write(fonts, output);

        using var read = JsonDocument.Parse(output.ToArray());
        Assert.That(read.RootElement.GetProperty("fonts").EnumerateArray().ToArray(), Is.Empty);
    }

    private static (string Pack, string File) From(JsonElement font) =>
        (font.GetProperty("pack").GetString()!, font.GetProperty("file").GetString()!);

    private static (int Font, string Id, string State) Described(JsonElement font) =>
        (font.GetProperty("font").GetInt32(),
            font.GetProperty("id").GetString()!,
            font.GetProperty("state").GetString()!);
}
