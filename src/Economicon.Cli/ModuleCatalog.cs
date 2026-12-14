// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The modules a run may name: each one's ID and version, and the code that makes one for a world. A host
/// hands a catalog to <see cref="Program.Run(string[], TextWriter, TextWriter, TimeProvider, ModuleCatalog)"/>
/// - the <c>econ</c> binary hands in <see cref="OfTheEngine"/>, and a test hands in one that adds a mod's
/// module or a module of its own, which is how a mod takes part until the mod loader exists (M6). A scenario
/// naming a module the catalog does not have, or naming one at another version, is refused and nothing runs:
/// the module list of a scenario, a replay or a save means the same thing everywhere (design section 4.6).
/// </summary>
public sealed class ModuleCatalog
{
    private readonly CatalogedModule[] _modules;

    /// <summary>
    /// A catalog of the modules these make. Each is called once here, to read the module's own ID and
    /// version, and once more for every world built from the catalog.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// Two of them make modules of one ID, which no world could tell apart.
    /// </exception>
    public ModuleCatalog(params ReadOnlySpan<Func<IModule>> modules)
    {
        _modules = new CatalogedModule[modules.Length];
        for (var i = 0; i < modules.Length; i++)
        {
            var make = modules[i];
            ArgumentNullException.ThrowIfNull(make, nameof(modules));
            var module = make();
            if (Array.FindIndex(_modules, 0, i, held => held.Id == module.Id) >= 0)
            {
                throw new ArgumentException(
                    $"A catalog holds one module per ID, and '{module.Id}' is in it twice.", nameof(modules));
            }

            _modules[i] = new CatalogedModule(module.Id, module.Version, make);
        }
    }

    /// <summary>
    /// The catalog the <c>econ</c> binary runs with: the engine's own synthetic modules, and the one that
    /// brings the engine's world-settings def type, so that every verb reading content knows a def type the
    /// engine itself declares without a game having to name it.
    /// </summary>
    public static ModuleCatalog OfTheEngine { get; } =
        new(
            () => new DiagModule(),
            () => new ScheduleLoadModule(),
            () => new CoreLoadModule(),
            () => new AutosaveLoadModule(),
            () => new TurnOrderModule(),
            () => new WorldSettingsModule());

    /// <summary>Every module in the catalog as <c>pack:name version</c>, in the order it was handed in.</summary>
    internal string NamesWithVersions => string.Join(", ", _modules.Select(module => module.ToString()));

    /// <summary>
    /// The def types the catalog's modules bring, gathered before anything is loaded: a verb that reads
    /// content has no world, so this is where its def types come from and nothing is handed in beside it.
    /// </summary>
    internal DefTypeRegistry DefTypes()
    {
        var modules = new IModule[_modules.Length];
        for (var i = 0; i < modules.Length; i++)
        {
            modules[i] = _modules[i].New();
        }

        return ModuleDefTypes.Of(modules);
    }

    /// <summary>
    /// Makes the module of this ID, or answers null where the catalog has none. This is what a replay is
    /// played back against: a replay names its modules by ID and version, and the version it names is
    /// judged by the playback itself, which refuses a replay no module of the catalog answers for.
    /// </summary>
    internal IModule? New(NamespacedId id) => Array.Find(_modules, module => module.Id == id)?.New();

    /// <summary>
    /// Makes one module for each the scenario names, in the order the scenario names them. A world is built
    /// from modules of its own, so a module is made again for every world and two worlds never share one.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The scenario names a module the catalog does not have, or names one at another version than the
    /// catalog's. Nothing is made: a run on the wrong modules is not the run the scenario describes.
    /// </exception>
    internal IModule[] Build(ScenarioFile scenario)
    {
        // Every module is looked up before any is made: a run on part of the modules a scenario names is not
        // the run it describes.
        var found = new CatalogedModule[scenario.Modules.Count];
        for (var i = 0; i < found.Length; i++)
        {
            found[i] = Find(scenario, scenario.Modules[i]);
        }

        var built = new IModule[found.Length];
        for (var i = 0; i < built.Length; i++)
        {
            built[i] = found[i].New();
        }

        return built;
    }

    private CatalogedModule Find(ScenarioFile scenario, ScenarioModule named)
    {
        var held = Array.Find(_modules, module => module.Id == named.Id)
            ?? throw new InvalidOperationException(
                $"Scenario '{scenario.Name}' of '{scenario.Path}' names module '{named.Id}' {named.Version}, "
                + $"which this program does not have. It has: {NamesWithVersions}.");
        return held.Version == named.Version
            ? held
            : throw new InvalidOperationException(
                $"Scenario '{scenario.Name}' of '{scenario.Path}' names module '{named.Id}' {named.Version}, "
                + $"and this program has {held.Version}. A scenario runs on the exact version it names.");
    }
}
