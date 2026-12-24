// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Platform.Tests;

/// <summary>
/// The clipboard a test holds: one of its own, so that no test reads or writes the clipboard the person at
/// this PC shares with the rest of their work (work/m5-keyboard-text-entry/goal.md, *Risks*).
/// </summary>
public class ClipboardTests
{
    private const string Copied = "a province of its own";

    [Test]
    public void ReadText_BeforeAnythingIsCopied_IsEmpty()
    {
        Clipboard clipboard = new InMemoryClipboard();

        Assert.That(clipboard.ReadText(), Is.Empty);
    }

    [Test]
    public void ReadText_AfterWriteText_IsWhatWasWritten()
    {
        Clipboard clipboard = new InMemoryClipboard();

        clipboard.WriteText(Copied);

        Assert.That(clipboard.ReadText(), Is.EqualTo(Copied));
    }

    [Test]
    public void WriteText_Twice_LeavesOnlyTheSecond()
    {
        Clipboard clipboard = new InMemoryClipboard();
        clipboard.WriteText(Copied);

        clipboard.WriteText("Fenwick");

        Assert.That(clipboard.ReadText(), Is.EqualTo("Fenwick"));
    }

    [Test]
    public void WriteText_WithNoText_Throws()
    {
        Clipboard clipboard = new InMemoryClipboard();

        Assert.Throws<ArgumentNullException>(() => clipboard.WriteText(null!));
    }
}
