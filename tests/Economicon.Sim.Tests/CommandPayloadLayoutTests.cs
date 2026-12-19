// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Content;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// Where a load looks for the content references of a command's payload (work/m3-save-pack-changes/goal.md,
/// "Command log remapped"): the input's fields in the order they are declared, which is the order its payload
/// is written in, each adding what it is in the byte format. What the walk cannot work out, it refuses when
/// the command is registered rather than guessing at load (questions.md, A7).
/// </summary>
public class CommandPayloadLayoutTests
{
    /// <summary>The bytes a number of the byte format's own kinds comes to, in declaration order.</summary>
    private const int AfterTheRow = sizeof(int);

    /// <summary>Where a reference lies in a payload that is nothing but the reference.</summary>
    private static readonly int[] AtTheFirstByte = [0];

    /// <summary>Where the reference of an input whose row comes first lies.</summary>
    private static readonly int[] AfterARow = [AfterTheRow];

    [Test]
    public void WhyItsContentReferencesCannotBeFound_OfAReferenceItself_FindsItAtTheFirstByte()
    {
        var refused = CommandPayloadLayout.WhyItsContentReferencesCannotBeFound(
            typeof(ContentRef), out var referencesAt);

        Assert.Multiple(() =>
        {
            Assert.That(refused, Is.Null);
            Assert.That(referencesAt, Is.EqualTo(AtTheFirstByte));
        });
    }

    // The bug this catches is a walk that reports every reference at the start of the payload, which would
    // read a row as a reference and write this run's numbering over both.
    [Test]
    public void WhyItsContentReferencesCannotBeFound_OfAnInputWhoseReferenceFollowsANumber_FindsItAfterThatNumber()
    {
        var refused = CommandPayloadLayout.WhyItsContentReferencesCannotBeFound(
            typeof(Stocking), out var referencesAt);

        Assert.Multiple(() =>
        {
            Assert.That(refused, Is.Null);
            Assert.That(referencesAt, Is.EqualTo(AfterARow));
        });
    }

    [Test]
    public void WhyItsContentReferencesCannotBeFound_OfAnInputHoldingNoReference_FindsNone()
    {
        var refused = CommandPayloadLayout.WhyItsContentReferencesCannotBeFound(
            typeof(Posting), out var referencesAt);

        Assert.Multiple(() =>
        {
            Assert.That(refused, Is.Null);
            Assert.That(referencesAt, Is.Empty);
        });
    }

    // The engine's own set-tunable input, which carries an enum the byte format has no size for and no
    // reference at all: a world would not build if the walk refused it.
    [Test]
    public void WhyItsContentReferencesCannotBeFound_OfAnInputHoldingAnEnumAndNoReference_FindsNone()
    {
        var refused = CommandPayloadLayout.WhyItsContentReferencesCannotBeFound(
            typeof(SetTunable), out var referencesAt);

        Assert.Multiple(() =>
        {
            Assert.That(refused, Is.Null);
            Assert.That(referencesAt, Is.Empty);
        });
    }

    // A payload struct inside a payload struct: the walk reads an input a field deep, so a reference under
    // another struct would go unremapped. Refused where the command type is registered, not at load.
    [Test]
    public void WhyItsContentReferencesCannotBeFound_OfAnInputHoldingAStructOfItsOwn_SaysWhichFieldItIs()
    {
        var refused = CommandPayloadLayout.WhyItsContentReferencesCannotBeFound(
            typeof(Restocking), out var referencesAt);

        Assert.Multiple(() =>
        {
            Assert.That(refused, Does.Contain("Each").And.Contain("a field deep"));
            Assert.That(referencesAt, Is.Empty);
        });
    }

    // A reference whose byte in the payload nothing can work out: the field before it has no size in the
    // byte format, so the walk would have to read the bytes themselves to find the reference.
    [Test]
    public void WhyItsContentReferencesCannotBeFound_OfAnInputWhoseReferenceFollowsAnEnum_SaysWhatIsNotFixed()
    {
        var refused = CommandPayloadLayout.WhyItsContentReferencesCannotBeFound(
            typeof(Marking), out var referencesAt);

        Assert.Multiple(() =>
        {
            Assert.That(refused, Does.Contain("Good").And.Contain("fixed number of bytes"));
            Assert.That(referencesAt, Is.Empty);
        });
    }

    /// <summary>An input that holds another input: the one shape the walk refuses outright.</summary>
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct Restocking(int Row, Stocking Each);

    /// <summary>An input whose reference lies behind a field the byte format gives no size.</summary>
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct Marking(TunableValueType Type, ContentRef Good);
}
