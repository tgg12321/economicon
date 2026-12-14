// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The engine's own numbers as content: chunk size, the interval a store is hashed on, and the sizes of the
/// rings a world keeps commands, payload bytes and events in are a def of the base pack, read once when the
/// world is built. What the host named on the builder stands only where no loaded pack gives them, so a mod
/// that patches that def changes them without the host knowing anything about it (goal.md, T4).
/// </summary>
public class WorldSettingsContentTests
{
    private const string ModuleId = "test:world-settings";

    /// <summary>What the sample base pack's own def file writes, which no host here names.</summary>
    private const int PacksChunkSize = 64;

    private const int PacksStoreHashInterval = 3;
    private const int PacksCommandCapacity = 32;
    private const int PacksCommandPayloadByteCapacity = 512;
    private const int PacksCommandPayloadByteLimit = 48;
    private const int PacksEventCapacity = 24;

    /// <summary>What the host below names, so that every one of the six differs from the pack's.</summary>
    private const int HostsChunkSize = 16;

    private const int HostsStoreHashInterval = 1;
    private const int HostsCommandCapacity = 64;
    private const int HostsCommandPayloadByteCapacity = 1024;
    private const int HostsCommandPayloadByteLimit = 64;
    private const int HostsEventCapacity = 64;

    internal static IModule[] OneModule => [new RegisteringModule(ModuleId, _ => { })];

    internal static WorldHost Host(DefDatabase defs) =>
        new(
            chunkSize: HostsChunkSize, storeHashInterval: HostsStoreHashInterval,
            commands: HostsCommandCapacity, commandPayloadBytes: HostsCommandPayloadByteCapacity,
            commandPayloadByteLimit: HostsCommandPayloadByteLimit, eventCapacity: HostsEventCapacity)
        {
            Defs = defs,
        };

    // The bug this catches: a world built from a pack running on the host's hard-coded numbers, so a modder
    // who patches the engine's own settings sees nothing change.
    [Test]
    public void Builder_HandedTheSampleBasePack_ReadsEverySettingTheDefWritesAndNotTheOnesItsHostNamed()
    {
        using var host = Host(SampleContent.Loaded());

        var builder = host.Builder(OneModule);

        Assert.Multiple(() =>
        {
            Assert.That(builder.ChunkSize, Is.EqualTo(PacksChunkSize));
            Assert.That(builder.StoreHashInterval, Is.EqualTo(PacksStoreHashInterval));
            Assert.That(builder.CommandCapacity, Is.EqualTo(PacksCommandCapacity));
            Assert.That(builder.CommandPayloadByteCapacity, Is.EqualTo(PacksCommandPayloadByteCapacity));
            Assert.That(builder.CommandPayloadByteLimit, Is.EqualTo(PacksCommandPayloadByteLimit));
            Assert.That(builder.EventCapacity, Is.EqualTo(PacksEventCapacity));
        });
    }

    // What the world itself carries, not only what the builder read back: the two of the six a world states
    // for whoever asks it later.
    [Test]
    public void Build_AWorldHandedTheSampleBasePack_CarriesThePacksChunkSizeAndHashInterval()
    {
        using var host = Host(SampleContent.Loaded());

        var world = host.Builder(OneModule).Build();

        Assert.Multiple(() =>
        {
            Assert.That(world.ChunkSize, Is.EqualTo(PacksChunkSize));
            Assert.That(world.StoreHashInterval, Is.EqualTo(PacksStoreHashInterval));
        });
    }

    // A world whose host loaded no content: nothing in the engine has a pack to read it from, so the numbers
    // the host named are the world's. Every world the engine's own scenarios build is one of these.
    [Test]
    public void Build_AWorldHandedNoDefs_KeepsEverySettingItsHostNamed()
    {
        using var host = Host(DefDatabase.None());

        var builder = host.Builder(OneModule);

        Assert.Multiple(() =>
        {
            Assert.That(builder.ChunkSize, Is.EqualTo(HostsChunkSize));
            Assert.That(builder.StoreHashInterval, Is.EqualTo(HostsStoreHashInterval));
            Assert.That(builder.CommandCapacity, Is.EqualTo(HostsCommandCapacity));
            Assert.That(builder.CommandPayloadByteCapacity, Is.EqualTo(HostsCommandPayloadByteCapacity));
            Assert.That(builder.CommandPayloadByteLimit, Is.EqualTo(HostsCommandPayloadByteLimit));
            Assert.That(builder.EventCapacity, Is.EqualTo(HostsEventCapacity));
            Assert.That(builder.Build().ChunkSize, Is.EqualTo(HostsChunkSize));
        });
    }

    // A def file is a modder's text: a setting no world can have is refused when the world is built, saying
    // which setting and that content named it, so its author looks at the def and not at the host.
    [Test]
    public void Build_AWorldWhoseContentNamesAChunkSizeOfNone_IsRefusedSayingContentNamedIt()
    {
        using var pack = SettingsPack.Writing(0);
        using var host = Host(pack.Loaded());
        var builder = host.Builder(OneModule);

        var refused = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(refused!.Message, Does.Contain("chunkSize").And.Contain("loaded content"));
    }

    // Two world-settings defs would leave a world no way to say which of them it runs on, so content that
    // brings a second one is refused rather than one of the two quietly winning.
    [Test]
    public void Builder_HandedContentHoldingTwoWorldSettingsDefs_IsRefusedNamingBoth()
    {
        using var pack = SettingsPack.Writing(PacksChunkSize, PacksChunkSize);
        using var host = Host(pack.Loaded());

        var refused = Assert.Throws<InvalidOperationException>(() => _ = host.Builder(OneModule));

        Assert.That(refused!.Message, Does.Contain("settings:one").And.Contain("settings:two"));
    }
}
