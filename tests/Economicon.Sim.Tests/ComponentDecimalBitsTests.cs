// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// An entity component of a decimal value holds, writes and hashes the bits it was given, whatever those
/// bits mean: an entity carrying a negative zero, an infinity, a NaN with a payload or a subnormal value
/// reads back as the bits it was spawned with (work/m2-tier-a-stores/goal.md, "Saved and hashed as they lie").
/// </summary>
public class ComponentDecimalBitsTests
{
    private static readonly NamespacedId Rate = new("a:rate");
    private static readonly NamespacedId NarrowRate = new("a:narrow-rate");

    /// <summary>
    /// Catches a component that normalises what is staged or handed out: a dropped NaN payload, a negative
    /// zero turned positive or a subnormal value flushed to zero would read back as another value's bits.
    /// </summary>
    [Test]
    public void ReadAndWrite_AComponentOfEachDecimalWidthOfTheSpecialValues_GiveBackTheSameBits()
    {
        using var host = new WorldHost();
        var drifting = Drifting(host, SpecialDecimals.Binary64, SpecialDecimals.Binary32);

        Assert.Multiple(() =>
        {
            Assert.That(drifting.WideBits(), Is.EqualTo(SpecialDecimals.BitsOf(SpecialDecimals.Binary64)));
            Assert.That(drifting.NarrowBits(), Is.EqualTo(SpecialDecimals.BitsOf(SpecialDecimals.Binary32)));
        });
    }

    /// <summary>
    /// Catches a byte form that writes a decimal value as anything but its IEEE 754 bits, little-endian: the
    /// values come last in a component's bytes, after the version, the widths and each row's entity ID.
    /// </summary>
    [Test]
    public void WriteBytes_OfTheSpecialValues_EndsInTheirBitsLittleEndian()
    {
        using var host = new WorldHost();
        var drifting = Drifting(host, SpecialDecimals.Binary64, SpecialDecimals.Binary32);

        Assert.Multiple(() =>
        {
            Assert.That(
                Convert.ToHexString(BytesOf(drifting.Rate)),
                Does.EndWith(SpecialDecimals.Binary64Hex));
            Assert.That(
                Convert.ToHexString(BytesOf(drifting.NarrowRate)),
                Does.EndWith(SpecialDecimals.Binary32Hex));
        });
    }

    /// <summary>
    /// Catches a read back that reconstructs a decimal value from its bytes instead of taking the bytes as
    /// they lie, which would give a loaded world that hashes differently from the one it was saved from.
    /// </summary>
    [Test]
    public void ReadBytes_OfTheBytesOfTheSpecialValues_IsTheSameBitsAndTheSameHash()
    {
        using var savedHost = new WorldHost();
        using var loadedHost = new WorldHost();
        var saved = Drifting(savedHost, SpecialDecimals.Binary64, SpecialDecimals.Binary32);
        var loaded = Drifting(loadedHost, [], []);

        loaded.Rate.ReadBytes(BytesOf(saved.Rate));
        loaded.NarrowRate.ReadBytes(BytesOf(saved.NarrowRate));

        // The saved world's entity IDs: a component's bytes say which entity sits in which row, so the
        // loaded world holds the entities that carried the values, not entities of its own.
        var restored = loaded with { Entities = saved.Entities };

        Assert.Multiple(() =>
        {
            Assert.That(restored.WideBits(), Is.EqualTo(SpecialDecimals.BitsOf(SpecialDecimals.Binary64)));
            Assert.That(restored.NarrowBits(), Is.EqualTo(SpecialDecimals.BitsOf(SpecialDecimals.Binary32)));
            Assert.That(loaded.Rate.Hash(), Is.EqualTo(saved.Rate.Hash()));
            Assert.That(loaded.NarrowRate.Hash(), Is.EqualTo(saved.NarrowRate.Hash()));
        });
    }

    /// <summary>
    /// Catches a hash taken over values rather than bits: the two zeros compare equal as numbers, so a world
    /// whose entity carries one would hash as one whose entity carries the other.
    /// </summary>
    [Test]
    public void Hash_OfComponentsDifferingOnlyInTheSignOfAZero_Differs()
    {
        using var positiveHost = new WorldHost();
        using var negativeHost = new WorldHost();
        var positive = Drifting(positiveHost, [0.0], [0f]);
        var negative = Drifting(negativeHost, [-0.0], [-0f]);

        Assert.Multiple(() =>
        {
            Assert.That(negative.Rate.Hash(), Is.Not.EqualTo(positive.Rate.Hash()));
            Assert.That(negative.NarrowRate.Hash(), Is.Not.EqualTo(positive.NarrowRate.Hash()));
        });
    }

    /// <summary>
    /// Catches a hash taken over values rather than bits the other way round: NaN compares equal to no number
    /// at all, so a component that compared numbers could not tell two payloads apart either.
    /// </summary>
    [Test]
    public void Hash_OfComponentsDifferingOnlyInANaNsPayload_Differs()
    {
        using var oneHost = new WorldHost();
        using var otherHost = new WorldHost();
        var one = Drifting(
            oneHost,
            [BitConverter.UInt64BitsToDouble(SpecialDecimals.NaNBits)],
            [BitConverter.UInt32BitsToSingle(SpecialDecimals.NarrowNaNBits)]);
        var other = Drifting(
            otherHost,
            [BitConverter.UInt64BitsToDouble(SpecialDecimals.OtherNaNBits)],
            [BitConverter.UInt32BitsToSingle(SpecialDecimals.OtherNarrowNaNBits)]);

        Assert.Multiple(() =>
        {
            Assert.That(other.Rate.Hash(), Is.Not.EqualTo(one.Rate.Hash()));
            Assert.That(other.NarrowRate.Hash(), Is.Not.EqualTo(one.NarrowRate.Hash()));
        });
    }

    // A world whose entities each carry one of the values, spawned in the order the values are in.
    private static DriftingWorld Drifting(WorldHost host, double[] wide, float[] narrow)
    {
        Component<double> rate = null!;
        Component<float> narrowRate = null!;
        Archetype drifting = null!;
        var world = host.Build([new RegisteringModule("a:drift", builder =>
        {
            rate = builder.AddComponent<double>(Rate);
            narrowRate = builder.AddComponent<float>(NarrowRate);
            drifting = builder.AddArchetype(rate, narrowRate);
        })]);

        var staged = new StagedSpawn[wide.Length];
        for (var at = 0; at < staged.Length; at++)
        {
            staged[at] = world.EntityTables.Stage(drifting);
            rate.Stage(staged[at], wide[at]);
            narrowRate.Stage(staged[at], narrow[at]);
        }

        return new DriftingWorld(rate, narrowRate, StructuralChanges.Apply(world, [], staged));
    }

    private static byte[] BytesOf(Component component)
    {
        var writer = new ArrayBufferWriter<byte>();
        component.WriteBytes(writer);
        return writer.WrittenSpan.ToArray();
    }

    private sealed record DriftingWorld(Component<double> Rate, Component<float> NarrowRate, EntityId[] Entities)
    {
        internal ulong[] WideBits() => SpecialDecimals.BitsOf(Entities.Select(entity => Rate.Read(entity)));

        internal uint[] NarrowBits() =>
            SpecialDecimals.BitsOf(Entities.Select(entity => NarrowRate.Read(entity)));
    }
}
