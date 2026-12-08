// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class Fixed64Tests
{
    [Test]
    public void One_Raw_IsTheScaleOfTheFormat()
    {
        Assert.That(Fixed64.One.Raw, Is.EqualTo(1L << 32));
    }

    [Test]
    public void Zero_Raw_IsNoBitsSet()
    {
        Assert.That(Fixed64.Zero.Raw, Is.Zero);
    }

    [Test]
    public void Epsilon_Raw_IsTheLowestBit()
    {
        Assert.That(Fixed64.Epsilon.Raw, Is.EqualTo(1L));
    }

    [Test]
    public void MinValue_Raw_IsTheLowestLong()
    {
        Assert.That(Fixed64.MinValue.Raw, Is.EqualTo(long.MinValue));
    }

    [Test]
    public void MaxValue_Raw_IsTheHighestLong()
    {
        Assert.That(Fixed64.MaxValue.Raw, Is.EqualTo(long.MaxValue));
    }

    [Test]
    public void FromRaw_SomeBits_KeepsThemExactly()
    {
        Assert.That(Fixed64.FromRaw(0x1234_5678_9ABC_DEF0).Raw, Is.EqualTo(0x1234_5678_9ABC_DEF0));
    }
}
