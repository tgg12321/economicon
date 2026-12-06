// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class NewThreadTests
{
    [Test]
    public void BytesAllocatedBy_WorkThatAllocatesNothing_IsZero()
    {
        var allocated = NewThread.BytesAllocatedBy(static () => { });

        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void BytesAllocatedBy_WorkThatMakesAnArray_IsTheArraysBytes()
    {
        byte[]? made = null;

        var allocated = NewThread.BytesAllocatedBy(() => made = new byte[1_000]);

        // In a 64-bit process an array's header is 24 bytes.
        Assert.That(allocated, Is.EqualTo(1_024));
        Assert.That(made, Has.Length.EqualTo(1_000));
    }

    [Test]
    public void BytesAllocatedBy_WorkThatThrows_ThrowsItToTheCaller()
    {
        Assert.That(
            () => NewThread.BytesAllocatedBy(static () => throw new InvalidOperationException("No stock")),
            Throws.InvalidOperationException.With.Message.EqualTo("No stock"));
    }
}
