// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Benchmarks.Tests;

/// <summary>
/// The font check CI runs in the native build. Its whole worth is that two builds of it print the same
/// bytes, so these tests hold it to printing the font's own numbers and nothing a machine or a run decides.
/// </summary>
internal sealed class FontLoadCheckTests
{
    private static string TheTestFont() =>
        Path.Combine(AppContext.BaseDirectory, "testfonts", "syncopate", "Syncopate-Regular.ttf");

    [Test]
    public void Run_OnTheTestFont_DrawsEveryGlyphOfItsSampleAndSucceeds()
    {
        var output = new StringWriter();
        var error = new StringWriter();

        var exitCode = FontLoadCheck.Run(TheTestFont(), output, error);

        Assert.That(exitCode, Is.Zero, error.ToString());
        Assert.That(output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries),
            Has.Length.EqualTo(FontLoadCheck.Sample.Length + 1), "one line of face metrics and one per glyph");
        Assert.That(error.ToString(), Does.StartWith("font-load: "));
    }

    // The comparison the NativeAOT job makes rests on this: a line that held a time, a path or a machine's
    // line end would differ between the two builds and the job would be reporting noise.
    [Test]
    public void Run_Twice_PrintsTheSameBytes()
    {
        var first = new StringWriter();
        var second = new StringWriter();

        _ = FontLoadCheck.Run(TheTestFont(), first, new StringWriter());
        _ = FontLoadCheck.Run(TheTestFont(), second, new StringWriter());

        Assert.That(second.ToString(), Is.EqualTo(first.ToString()));
        Assert.That(first.ToString(), Does.Not.Contain(AppContext.BaseDirectory).And.Not.Contain("\r"));
    }

    [Test]
    public void Run_OnTheTestFont_PrintsCoverageForEveryGlyphOfItsSample()
    {
        var output = new StringWriter();

        _ = FontLoadCheck.Run(TheTestFont(), output, new StringWriter());

        Assert.That(output.ToString(), Does.Not.Contain("ink 0 "), "every letter of the sample has ink");
    }

    [Test]
    public void ExitCodeFor_AGlyphOfTheSampleThatDrewNothing_Fails()
    {
        Assert.That(FontLoadCheck.ExitCodeFor(drawn: FontLoadCheck.Sample.Length - 1), Is.EqualTo(1));
        Assert.That(FontLoadCheck.ExitCodeFor(drawn: FontLoadCheck.Sample.Length), Is.Zero);
    }

    [Test]
    public void Run_OnBytesThatAreNoFont_SaysSoAndDoesNotCrash()
    {
        var noFont = Path.Combine(TestContext.CurrentContext.WorkDirectory, "no-font.ttf");
        File.WriteAllBytes(noFont, [1, 2, 3, 4]);

        Assert.That(() => FontLoadCheck.Run(noFont, new StringWriter(), new StringWriter()),
            Throws.InstanceOf<InvalidDataException>());
    }
}
