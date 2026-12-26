// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// How a world's modules and parts register: each module in dependency order with a builder of its own, then
/// every part once every system is in. Whatever a module or a part throws is caught here and named, so a bad
/// mod fails the load loudly and the host is told which pack it came from.
/// </summary>
public sealed partial class WorldBuilder
{
    // Each module in dependency order, each with a builder of its own that carries its ID into the world's
    // load errors. The console commands they registered come back as the world's own list, in name order
    // only once every module has had its turn; the inspector views come back as the list they registered
    // into, because the engine adds its own tunables view to it after the modules and before it is ordered.
    // Nothing else a module registers is read here.
    private (WorldConsoleCommands Console, List<InspectorViewRegistration> InspectorViews) RegisterEveryModule(
        IReadOnlyList<IModule> ordered,
        List<SystemRegistration> systems, List<PartRegistration> parts,
        List<InvariantRegistration> invariants, List<StoreRegistration> stores,
        List<PublicationRegistration> publications, List<HashIntervalRegistration> hashIntervals,
        List<StoreVersionRegistration> storeVersions, List<StoreMigrationRegistration> storeMigrations,
        RegisteredCommands commands,
        WorldEvents events,
        WorldTunables tunables,
        EntityTables entities,
        WorldRules rules)
    {
        var consoleCommands = new List<ConsoleCommandRegistration>();
        var inspectorViews = new List<InspectorViewRegistration>();
        foreach (var module in ordered)
        {
            var builder = new ModuleBuilder(
                module.Id, systems, parts, invariants, stores, publications, hashIntervals,
                storeVersions, storeMigrations, consoleCommands, inspectorViews, commands, events, tunables,
                entities, Defs,
                rules, Log,
                Metrics, Profiler);
            Register(module, builder);
        }

        return (WorldConsoleCommands.Of(consoleCommands), inspectorViews);
    }

    // The load boundary for a mod's code: whatever a module throws, the host is told which module it was (the
    // moddability rule: a bad mod fails loudly at load, naming its pack).
    private static void Register(IModule module, ModuleBuilder builder)
    {
        try
        {
            module.Register(builder);
        }
        catch (Exception cause)
        {
            throw new WorldLoadException($"Module '{module.Id}' failed while it registered: {cause.Message}", cause);
        }
    }

    // Every part after every module, so a part sees every system of the world it is building for, and in the
    // order the parts were added, which the modules' dependency order already fixes.
    private static void BuildEveryPart(List<PartRegistration> parts, List<SystemRegistration> systems)
    {
        foreach (var registration in parts)
        {
            var builder = new WorldPartBuilder(SeenBy(systems), systems, registration.Module);

            // The same load boundary a module's own code gets: whatever a part throws, the host is told which
            // part it was and which module brought it.
            try
            {
                registration.Part.Build(builder);
            }
            catch (Exception cause)
            {
                throw new WorldLoadException(
                    $"Part '{registration.Part.Id}' of module '{registration.Module}' failed while it built: "
                    + cause.Message,
                    cause);
            }
        }
    }

    // A part's own copy, because a part may add steps while it reads them and a span over a growing list is
    // not safe to hold.
    private static RegisteredSystem[] SeenBy(List<SystemRegistration> systems)
    {
        var seen = new RegisteredSystem[systems.Count];
        for (var i = 0; i < systems.Count; i++)
        {
            var declaration = systems[i].Declaration;
            seen[i] = new RegisteredSystem(declaration.Id, declaration.Phase, systems[i].Module);
        }

        return seen;
    }
}
