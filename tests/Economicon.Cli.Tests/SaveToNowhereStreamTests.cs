// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// Where a measured save's bytes go: counted and kept nowhere, so a pass reports the compressed size of a
/// save without holding it or paying for a disk.
/// </summary>
public class SaveToNowhereStreamTests
{
    [Test]
    public void BytesWritten_OfEveryWriteSoFar_IsTheirTotal()
    {
        using var save = new SaveToNowhereStream();

        save.Write(new byte[7]);
        save.Write(new byte[5], 1, 3);

        Assert.Multiple(() =>
        {
            Assert.That(save.BytesWritten, Is.EqualTo(10));
            Assert.That(save.Length, Is.EqualTo(10));
        });
    }

    [Test]
    public void BytesWritten_OfAStreamNothingWroteTo_IsNone()
    {
        using var save = new SaveToNowhereStream();

        Assert.That(save.BytesWritten, Is.Zero);
    }

    [Test]
    public void Seek_InASaveThatKeptNoBytes_SaysThereIsNothingToSeekIn()
    {
        using var save = new SaveToNowhereStream();
        save.Write(new byte[4]);

        Assert.Throws<NotSupportedException>(() => save.Seek(0, SeekOrigin.Begin));
    }
}
