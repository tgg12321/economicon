// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The engine's set-tunable command, which is the only thing that changes a tunable (design section 9): a
/// value set for tick T is what the systems of tick T read, and a set the engine refuses changes nothing and
/// carries a reason of its own.
/// </summary>
public class WorldSetTunableTests
{
    private const long NewRate = 5;

    [Test]
    public void Advance_WithASetTunableCommand_IsWhatTheSystemsOfTheTargetTickRead()
    {
        using var host = new WorldHost();
        var module = new TunablesModule();
        var world = host.Build([module]);

        Set(world, tick: 1, slot: 0, sequence: 0, SetTunable.Of(new NamespacedId(TunablesModule.Rate), NewRate));
        Trail.AdvanceTicks(world, ticks: 3);

        // The default in tick 0, the set value in ticks 1 and 2: 2 + 5 + 5.
        Assert.Multiple(() =>
        {
            Assert.That(
                module.TallyOfTheWorld!.Read<long>(TunablesModule.Column)[0],
                Is.EqualTo(TunablesModule.DefaultRate + NewRate + NewRate));
            Assert.That(world.GetTunable(IndexOf(world, TunablesModule.Rate)).Value, Is.EqualTo(NewRate));
        });
    }

    [Test]
    public void Advance_WithASetOfAFixed64Tunable_IsWhatTheWorldReadsBack()
    {
        using var host = new WorldHost();
        var module = new TunablesModule(withASystem: false);
        var world = host.Build([module]);
        var half = Fixed64.FromRaw(Fixed64.One.Raw / 2);

        Set(world, tick: 0, slot: 0, sequence: 0, SetTunable.Of(new NamespacedId(TunablesModule.Share), half));
        world.Advance();

        Assert.That(module.ShareOfTheWorld!.Value, Is.EqualTo(half));
    }

    /// <summary>
    /// The values are world state: setting one moves the tunables store's hash at that tick and no other
    /// store's, so a replay of the same commands reaches the same state and a snapshot keeps the values.
    /// </summary>
    [Test]
    public void Advance_WithASetTunableCommand_MovesTheTunablesStoresHashAndNoOthers()
    {
        using var host = new WorldHost();
        using var twinHost = new WorldHost();
        var world = host.Build([new TunablesModule(withASystem: false)]);
        var twin = twinHost.Build([new TunablesModule(withASystem: false)]);

        Set(world, tick: 0, slot: 0, sequence: 0, SetTunable.Of(new NamespacedId(TunablesModule.Rate), NewRate));
        Trail.AdvanceInTurn(world, twin, ticks: 1);

        var untouched = Trail.EntriesOf(twin);
        var moved = Trail.EntriesOf(world)
            .Where((entry, at) => entry.Hash != untouched[at].Hash)
            .Select(static entry => entry.Store.ToString())
            .ToArray();

        Assert.That(moved, Is.EqualTo(new[] { Tunables.Store }));
    }

    [TestCase("z:nobodys", TunableValueType.Whole, 1L, Tunables.NoSuchTunable)]
    [TestCase(TunablesModule.Rate, TunableValueType.Fixed, 1L, Tunables.WrongType)]
    [TestCase(TunablesModule.Rate, TunableValueType.Whole, TunablesModule.HighestRate + 1, Tunables.OutOfRange)]
    [TestCase(TunablesModule.Rate, TunableValueType.Whole, TunablesModule.LowestRate - 1, Tunables.OutOfRange)]
    [TestCase(TunablesModule.Rate, TunableValueType.None, 1L, Tunables.WrongType)]
    public void Advance_WithASetTheEngineRefuses_ChangesNothingAndCarriesTheEnginesOwnReason(
        string tunable, TunableValueType type, long value, string reason)
    {
        var seen = new List<(long Tick, CommandRejected Rejection)>();
        using var host = new WorldHost();
        var module = new TunablesModule(withASystem: false);
        var world = host.Build([module, new RejectionsModule(seen)]);

        Set(world, tick: 0, slot: 0, sequence: 0, new SetTunable(new NamespacedId(tunable).Key, type, value));
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(module.RateOfTheWorld!.Value, Is.EqualTo(TunablesModule.DefaultRate));
            Assert.That(
                seen,
                Is.EqualTo(new[]
                {
                    (0L, new CommandRejected(
                        new NamespacedId(Tunables.CommandType).Key,
                        PlayerSlot: 0,
                        TargetTick: 0,
                        Sequence: 0,
                        new NamespacedId(reason).Key)),
                }));
        });
    }

    /// <summary>
    /// A type byte that names no type at all is bytes that are not a set, not a set of the wrong type: the
    /// payload is refused where it is read, before any tunable is looked up.
    /// </summary>
    [Test]
    public void Advance_WithASetWhoseTypeByteNamesNoType_RejectsItForTheEnginesUnreadablePayload()
    {
        var bytes = Commands.PayloadOf(
            SetTunable.Of(new NamespacedId(TunablesModule.Rate), 1L), SetTunable.Write);
        bytes[sizeof(ulong)] = (byte)TunableValueType.Fixed + 1;

        AssertIsRejectedFor(CommandRejections.UnreadablePayload, bytes);
    }

    [Test]
    public void Advance_WithASetWhoseBytesAreNotOne_RejectsItForTheEnginesUnreadablePayload()
    {
        var seen = new List<(long Tick, CommandRejected Rejection)>();
        using var host = new WorldHost();
        var module = new TunablesModule(withASystem: false);
        var world = host.Build([module, new RejectionsModule(seen)]);

        world.Submit(new Command(
            new NamespacedId(Tunables.CommandType), playerSlot: 0, targetTick: 0, sequence: 0, [1, 2, 3]));
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(module.RateOfTheWorld!.Value, Is.EqualTo(TunablesModule.DefaultRate));
            Assert.That(
                seen.ConvertAll(static entry => entry.Rejection.ReasonKey),
                Is.EqualTo(new[] { new NamespacedId(CommandRejections.UnreadablePayload).Key }));
        });
    }

    // A set the engine refuses for `reason`, submitted as the bytes a peer or an old command log hands in.
    private static void AssertIsRejectedFor(string reason, byte[] payload)
    {
        var seen = new List<(long Tick, CommandRejected Rejection)>();
        using var host = new WorldHost();
        var module = new TunablesModule(withASystem: false);
        var world = host.Build([module, new RejectionsModule(seen)]);

        world.Submit(new Command(
            new NamespacedId(Tunables.CommandType), playerSlot: 0, targetTick: 0, sequence: 0, payload));
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(module.RateOfTheWorld!.Value, Is.EqualTo(TunablesModule.DefaultRate));
            Assert.That(
                seen.ConvertAll(static entry => entry.Rejection.ReasonKey),
                Is.EqualTo(new[] { new NamespacedId(reason).Key }));
        });
    }

    /// <summary>
    /// Two sets of one tunable in one tick apply in (player slot, sequence) order, whatever order they were
    /// submitted in, so the one the order puts last is the one the tick's systems read.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public void Advance_WithTwoSetsOfOneTunableInOneTick_LeavesTheLaterOneInApplyOrder(bool theLaterOneFirst)
    {
        using var host = new WorldHost();
        var module = new TunablesModule();
        var world = host.Build([module]);
        var rate = new NamespacedId(TunablesModule.Rate);

        if (theLaterOneFirst)
        {
            Set(world, tick: 0, slot: 1, sequence: 0, SetTunable.Of(rate, NewRate));
            Set(world, tick: 0, slot: 0, sequence: 0, SetTunable.Of(rate, 1L));
        }
        else
        {
            Set(world, tick: 0, slot: 0, sequence: 0, SetTunable.Of(rate, 1L));
            Set(world, tick: 0, slot: 1, sequence: 0, SetTunable.Of(rate, NewRate));
        }

        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(module.RateOfTheWorld!.Value, Is.EqualTo(NewRate));
            Assert.That(module.TallyOfTheWorld!.Read<long>(TunablesModule.Column)[0], Is.EqualTo(NewRate));
        });
    }

    /// <summary>
    /// A pack cannot take the engine's set-tunable type over and decide what setting a tunable means: the
    /// engine registers it for every world, so a module naming that ID fails the load as any second
    /// registration does.
    /// </summary>
    [Test]
    public void Build_WithAModuleRegisteringTheEnginesSetTunableType_FailsNamingThatIdAndBothModules()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new RegisteringModule("e:claims", module =>
        {
            var action = module.AddAction(
                new ActionDeclaration<Posting>(new NamespacedId("e:set"), new TouchingAction()));
            module.AddCommandType(new NamespacedId(Tunables.CommandType), action, Posting.Read);
        })]);

        var refusal = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(
            refusal!.Message,
            Does.Contain(Tunables.CommandType).And.Contain("e:claims").And.Contain(Tunables.Module));
    }

    private static void Set(World world, long tick, int slot, long sequence, SetTunable set) =>
        world.Submit(new NamespacedId(Tunables.CommandType), slot, tick, sequence, set, SetTunable.Write);

    private static int IndexOf(World world, string tunable)
    {
        var id = new NamespacedId(tunable);
        for (var i = 0; i < world.TunableCount; i++)
        {
            if (world.GetTunable(i).Id == id)
            {
                return i;
            }
        }

        return -1;
    }
}
