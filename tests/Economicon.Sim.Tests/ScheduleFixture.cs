// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// Fifteen systems in three modules, with chains, a diamond, unconstrained ties and a constraint the phase
/// order already satisfies: the shape the one run order has to be proved on. The modules depend on nothing,
/// so the order the builder gets them in and the order each registered its systems in are both free to vary.
/// </summary>
internal static class ScheduleFixture
{
    internal const string Core = "a:core";
    internal const string Engine = "b:engine";
    internal const string Mod = "c:mod";

    /// <summary>
    /// The engine's own step that applies a tick's commands. Every world has it, and it runs before any
    /// module's system.
    /// </summary>
    internal const string CommandStep = "engine:apply-commands";

    /// <summary>
    /// The one order these fifteen systems may run in, worked out by hand: the phases in their fixed order,
    /// and within a phase every constraint satisfied with the lowest ID taken first wherever the constraints
    /// leave a choice.
    /// </summary>
    internal static readonly string[] ExpectedOrder =
    [
        // PreUpdate. 'b:engine's system declares itself before 'a:core's, so the higher ID runs first.
        "engine:early",
        "core:early",

        // Update. 'engine:gate' gates 'core:a', which starts the chain core:a -> core:b -> core:c ->
        // engine:late; 'mod:fork' opens the diamond mod:left, mod:right -> core:tail. 'engine:solo' and
        // 'mod:tie' are unconstrained, so each lands where its ID puts it among the systems ready at the
        // time: 'engine:solo' once the chain has run, 'mod:tie' last, because every system with a lower ID
        // is ready before the scan reaches it again.
        "engine:gate",
        "core:a",
        "core:b",
        "core:c",
        "engine:late",
        "engine:solo",
        "mod:fork",
        "mod:left",
        "mod:right",
        "core:tail",
        "mod:tie",

        // Publish. 'engine:pub' after 'core:pub'; 'core:pub' also declares itself after 'engine:solo' of
        // Update, which the phase order already satisfies.
        "core:pub",
        "engine:pub",
    ];

    /// <summary>What a world of the three modules schedules: the engine's command step, then their systems.</summary>
    internal static readonly string[] ExpectedSchedule = [CommandStep, .. ExpectedOrder];

    /// <summary>
    /// The three modules, handed over in the order named. <paramref name="run"/> is the system object every
    /// declaration carries, so a test that wants to see the systems run can give one that records.
    /// </summary>
    internal static IReadOnlyList<IModule> Modules(
        string first, string second, string third, bool inReverse = false, ISystem? run = null) =>
        [ModuleNamed(first, inReverse, run), ModuleNamed(second, inReverse, run), ModuleNamed(third, inReverse, run)];

    internal static SystemDeclaration System(
        string id, SystemPhase phase, string[]? after = null, string[]? before = null, ISystem? run = null) =>
        new(new NamespacedId(id), phase, run ?? new NothingSystem())
        {
            After = Ids(after),
            Before = Ids(before),
        };

    private static SystemsModule ModuleNamed(string id, bool inReverse, ISystem? run) => id switch
    {
        Core => new SystemsModule(Core, CoreSystems(run), inReverse),
        Engine => new SystemsModule(Engine, EngineSystems(run), inReverse),
        _ => new SystemsModule(Mod, ModSystems(run), inReverse),
    };

    private static SystemDeclaration[] CoreSystems(ISystem? run) =>
    [
        System("core:early", SystemPhase.PreUpdate, run: run),
        System("core:a", SystemPhase.Update, run: run),
        System("core:b", SystemPhase.Update, after: ["core:a"], run: run),
        System("core:c", SystemPhase.Update, after: ["core:b"], run: run),
        System("core:tail", SystemPhase.Update, after: ["mod:left", "mod:right"], run: run),
        System("core:pub", SystemPhase.Publish, after: ["engine:solo"], run: run),
    ];

    private static SystemDeclaration[] EngineSystems(ISystem? run) =>
    [
        System("engine:early", SystemPhase.PreUpdate, before: ["core:early"], run: run),
        System("engine:gate", SystemPhase.Update, before: ["core:a"], run: run),
        System("engine:late", SystemPhase.Update, after: ["core:c"], run: run),
        System("engine:solo", SystemPhase.Update, run: run),
        System("engine:pub", SystemPhase.Publish, after: ["core:pub"], run: run),
    ];

    private static SystemDeclaration[] ModSystems(ISystem? run) =>
    [
        System("mod:fork", SystemPhase.Update, after: ["engine:gate"], run: run),
        System("mod:left", SystemPhase.Update, after: ["mod:fork"], run: run),
        System("mod:right", SystemPhase.Update, after: ["mod:fork"], run: run),
        System("mod:tie", SystemPhase.Update, run: run),
    ];

    private static NamespacedId[] Ids(string[]? ids)
    {
        if (ids is null)
        {
            return [];
        }

        var namespaced = new NamespacedId[ids.Length];
        for (var i = 0; i < ids.Length; i++)
        {
            namespaced[i] = new NamespacedId(ids[i]);
        }

        return namespaced;
    }
}
