// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Registering a font by its <c>pack:name</c> ID and reading its file into a face: registering is cheap and
/// happens wherever a game sets its text up, and the reading is heavy one-off work that runs on a thread of
/// the caller's (design section 4.2), so a font the engine has been given is not a font it can draw with yet.
/// </summary>
public class FontLibraryTests
{
    [Test]
    public void Register_AFontFile_GivesBackTheNumberItsGlyphsAreAskedForBy()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var files = new FontFiles();
        var fonts = Library(files, log);

        var body = fonts.Register(new NamespacedId("testpack:body"), files.OfABoxFont());
        var heading = fonts.Register(new NamespacedId("testpack:heading"), files.OfABoxFont());

        Assert.That(body, Is.Zero);
        Assert.That(heading, Is.EqualTo(1));
        Assert.That(fonts.Count, Is.EqualTo(2));
        Assert.That(fonts.Registered(body).Id, Is.EqualTo(new NamespacedId("testpack:body")));
        Assert.That(fonts.Registered(heading).Id, Is.EqualTo(new NamespacedId("testpack:heading")));
    }

    [Test]
    public void TryFace_AFontRegisteredAndNotReadYet_IsFalseAndTheFontIsStillLoading()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var files = new FontFiles();
        var fonts = Library(files, log);
        var font = fonts.Register(new NamespacedId("testpack:body"), files.OfABoxFont());

        Assert.That(fonts.TryFace(font, out var face), Is.False);
        Assert.That(face, Is.Null);
        Assert.That(fonts.Registered(font).State, Is.EqualTo(FontState.Loading));
        Assert.That(fonts.Registered(font).MicrosecondsToLoad, Is.Zero);
    }

    [Test]
    public void Load_OnAThreadOfItsOwn_ReadsEveryFontRegisteredAndNotReadYet()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var files = new FontFiles();
        var fonts = Library(files, log);
        var body = fonts.Register(new NamespacedId("testpack:body"), files.OfABoxFont());
        var heading = fonts.Register(new NamespacedId("testpack:heading"), files.OfABoxFont());

        var read = 0;
        var loading = new ThreadOfItsOwn(() => read = fonts.Load());
        loading.Join();

        Assert.That(read, Is.EqualTo(2));
        Assert.That(fonts.TryFace(body, out var bodyFace), Is.True);
        Assert.That(bodyFace, Is.Not.Null);
        Assert.That(fonts.TryFace(heading, out _), Is.True);
        Assert.That(fonts.Registered(body).State, Is.EqualTo(FontState.Ready));
        Assert.That(files.Reads, Is.EqualTo(2));
    }

    [Test]
    public void Load_AFontItHasAlreadyRead_ReadsItNoSecondTime()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var files = new FontFiles();
        var fonts = Library(files, log);
        fonts.Register(new NamespacedId("testpack:body"), files.OfABoxFont());
        LoadOffThisThread(fonts);

        var readAgain = 0;
        var loading = new ThreadOfItsOwn(() => readAgain = fonts.Load());
        loading.Join();

        Assert.That(readAgain, Is.Zero);
        Assert.That(files.Reads, Is.EqualTo(1));
    }

    [Test]
    public void Load_AFontFile_RecordsItsIdAndHowLongItTook()
    {
        var lines = new MemoryStream();
        using (var log = new JsonLinesLog(lines, world: 1, LogLevel.Information))
        {
            var files = new FontFiles();
            var fonts = Library(files, log);
            fonts.Register(new NamespacedId("testpack:body"), files.OfABoxFont());
            LoadOffThisThread(fonts);
        }

        var line = LoggedLines.Of(lines).Single();

        Assert.That(line, Does.Match("\"message\":\"Read font testpack:body in [0-9]+ us\""));
    }

    [Test]
    public void Load_AFileTheReaderRejects_LeavesTheFontUnreadableAndNeverThrows()
    {
        var lines = new MemoryStream();
        FontLibrary fonts;
        int font;
        using (var log = new JsonLinesLog(lines, world: 1, LogLevel.Information))
        {
            fonts = Library(new FontFiles(), log);
            font = fonts.Register(new NamespacedId("testpack:damaged"), FontFiles.Damaged);
            LoadOffThisThread(fonts);
        }

        Assert.That(fonts.Registered(font).State, Is.EqualTo(FontState.Unreadable));
        Assert.That(fonts.TryFace(font, out _), Is.False);
        Assert.That(
            LoggedLines.Of(lines),
            Has.One.Contains("testpack:damaged").And.One.Contains(FontFiles.Refusal));
    }

    [Test]
    public void Load_AFileTheReaderRejects_ReadsTheFontsAfterItAllTheSame()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var files = new FontFiles();
        var fonts = Library(files, log);
        fonts.Register(new NamespacedId("testpack:damaged"), FontFiles.Damaged);
        var body = fonts.Register(new NamespacedId("testpack:body"), files.OfABoxFont());

        LoadOffThisThread(fonts);

        Assert.That(fonts.TryFace(body, out _), Is.True);
    }

    [Test]
    public void Load_AFontItHasRejected_ReadsItNoSecondTime()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var files = new FontFiles();
        var fonts = Library(files, log);
        fonts.Register(new NamespacedId("testpack:damaged"), FontFiles.Damaged);
        LoadOffThisThread(fonts);

        LoadOffThisThread(fonts);

        Assert.That(files.Reads, Is.EqualTo(1));
    }

    [Test]
    public void Register_AFontFileOverTheSizeLimit_ThrowsNamingTheFontAndTheSizes()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var fonts = new FontLibrary(
            new FontFiles().Read, largestFontBytes: 16, log.CreateLogger("engine:text"));

        var threw = Assert.Throws<ArgumentException>(
            () => fonts.Register(new NamespacedId("testpack:huge"), new byte[17]));

        Assert.That(threw.Message, Does.Contain("testpack:huge").And.Contain("17").And.Contain("16"));
        Assert.That(fonts.Count, Is.Zero, "a font it refused is not a font it knows");
    }

    [Test]
    public void Register_AFontFileOfTheSizeLimitExactly_IsRegistered()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var fonts = new FontLibrary(
            new FontFiles().Read, largestFontBytes: 16, log.CreateLogger("engine:text"));

        Assert.That(fonts.Register(new NamespacedId("testpack:exact"), new byte[16]), Is.Zero);
    }

    [Test]
    public void Register_AFontFileWithNoBytesInIt_ThrowsNamingTheFont()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var fonts = Library(new FontFiles(), log);

        var threw = Assert.Throws<ArgumentException>(
            () => fonts.Register(new NamespacedId("testpack:empty"), ReadOnlyMemory<byte>.Empty));

        Assert.That(threw.Message, Does.Contain("testpack:empty"));
    }

    [Test]
    public void Register_AnIdAlreadyRegistered_ThrowsNamingTheFont()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var files = new FontFiles();
        var fonts = Library(files, log);
        fonts.Register(new NamespacedId("testpack:body"), files.OfABoxFont());

        var threw = Assert.Throws<ArgumentException>(
            () => fonts.Register(new NamespacedId("testpack:body"), files.OfABoxFont()));

        Assert.That(threw.Message, Does.Contain("testpack:body"));
    }

    [Test]
    public void TryFace_ANumberNoFontWasRegisteredUnder_Throws()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var files = new FontFiles();
        var fonts = Library(files, log);
        fonts.Register(new NamespacedId("testpack:body"), files.OfABoxFont());

        Assert.Throws<ArgumentOutOfRangeException>(() => fonts.TryFace(1, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => fonts.TryFace(-1, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => fonts.Registered(1));
    }

    [Test]
    public void Load_WhileAnotherThreadIsReadingFonts_Refuses()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var files = new FontFiles();
        var fonts = Library(files, log);
        fonts.Register(new NamespacedId("testpack:body"), files.OfABoxFont());
        files.Hold();
        var loading = new ThreadOfItsOwn(() => fonts.Load());
        files.WaitUntilHolding();

        var refused = Assert.Throws<InvalidOperationException>(() => fonts.Load());

        files.Release();
        loading.Join();
        Assert.That(refused.Message, Does.Contain("One thread at a time"));
    }

    [Test]
    public void Register_WhileAnotherThreadIsReadingFonts_KeepsEveryFontAndIsReadByTheNextLoad()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var files = new FontFiles();
        var fonts = Library(files, log);

        // Four, so the registration below is the one that has to make the entries longer: it builds a new
        // array while the load is reading the old one, which is the moment the two could tread on each other.
        for (var number = 0; number < 4; number++)
        {
            fonts.Register(new NamespacedId(FormattableString.Invariant($"testpack:font-{number}")), files.OfABoxFont());
        }

        files.Hold();
        var loading = new ThreadOfItsOwn(() => fonts.Load());
        files.WaitUntilHolding();

        var fifth = fonts.Register(new NamespacedId("testpack:font-4"), files.OfABoxFont());

        files.Release();
        loading.Join();
        LoadOffThisThread(fonts);
        Assert.Multiple(() =>
        {
            Assert.That(fifth, Is.EqualTo(4), "the next number, with the four before it where they were");
            Assert.That(fonts.Count, Is.EqualTo(5));
            for (var number = 0; number <= fifth; number++)
            {
                Assert.That(
                    fonts.TryFace(number, out _),
                    Is.True,
                    FormattableString.Invariant($"font {number} was read"));
                Assert.That(
                    fonts.Registered(number).Id.ToString(),
                    Is.EqualTo(FormattableString.Invariant($"testpack:font-{number}")),
                    "and is still the font that number was given to");
            }
        });
    }

    private static FontLibrary Library(FontFiles files, JsonLinesLog log) =>
        new(files.Read, BoxFonts.LargestFontBytes, log.CreateLogger("engine:text"));

    // Reading a font never happens on the thread that draws the frames, so no test reads one on its own.
    private static void LoadOffThisThread(FontLibrary fonts)
    {
        var loading = new ThreadOfItsOwn(() => fonts.Load());
        loading.Join();
    }
}
