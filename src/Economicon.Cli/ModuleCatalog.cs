// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Authority;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using IdleGame;
using SampleBasePack;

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
    /// The catalog the <c>econ</c> binary runs with: the engine's own synthetic modules, the one that brings
    /// the engine's own def types, so that every verb reading content knows a def type the engine itself
    /// declares without a game having to name it, and the sample base pack's module, so that the pack the
    /// engine ships beside the binary is one the binary can read.
    /// </summary>
    public static ModuleCatalog OfTheEngine { get; } =
        new(
            () => new DiagModule(),
            () => new ScheduleLoadModule(),
            () => new CoreLoadModule(),
            () => new AutosaveLoadModule(),
            () => new TurnOrderModule(),
            () => new EngineDefsModule(),
            // The sound and bus def types, so every verb that reads content knows the defs the engine's own
            // audio pack holds and the ones a game writes beside them (work/engine-audio/progress.md, T4).
            () => new AudioDefsModule(),
            // The engine's presentation def types, which live beside the binary rather than beside the
            // engine's other def types because those are in a simulation assembly: a theme, a style, a
            // language, a text and a screen a pack writes are read by every verb without a game naming them
            // (work/m5-themes-text/goal.md, T9; work/m5-layout-files/goal.md, *Visible*).
            () => new PresentationDefsModule(),
            () => new DesyncDemoModule(),
            // The one module of the authority tier the engine ships: the decimal load, whose scenario is kept
            // out of the lockstep folder because what it computes holds on one machine alone.
            () => new DecimalLoadModule(),
            // The sample base pack, the one real pack econ is handed: a pack's def types reach a run only
            // through a module of the catalog, so without this the sample content a scenario names, a check
            // validates or a query prints would be defs of a type nobody registered. A game's own packs join
            // a catalog of its own the same way.
            () => new SampleModule(),
            // The idle game, the sample game built on the engine: its pack travels beside the
            // binary too, so econ run, econ inspect and econ content reach the game wherever econ
            // was published (work/m7-idle-rules/goal.md, outcome 9).
            () => new IdleModule(),
            // The sample scene, the world the sample program draws: its headless scenarios are swept by the
            // multi-peer and replay jobs like any other the engine ships, and a scenario's world is built
            // from this catalog's modules alone. It brings the scene's simulation and nothing of its look,
            // which lives outside the simulation and in the drawing program's own module (questions.md, A2).
            () => new SampleSceneModule());

    /// <summary>
    /// Every module in the catalog with its version, which is the module part of the content fingerprint a
    /// run on this catalog would have. The order is the one the host handed in; the fingerprint sorts them by
    /// ID, so a host's own order cannot change the number.
    /// </summary>
    internal ImmutableArray<FingerprintedModule> IdsWithVersions =>
        [.. _modules.Select(module => new FingerprintedModule(module.Id, module.Version))];

    /// <summary>Every module in the catalog as <c>pack:name version</c>, in the order it was handed in.</summary>
    internal string NamesWithVersions => string.Join(", ", _modules.Select(module => module.ToString()));

    /// <summary>Every module ID in the catalog, in the order the modules were handed in.</summary>
    internal IReadOnlyList<NamespacedId> Ids => Array.ConvertAll(_modules, module => module.Id);

    /// <summary>
    /// Makes one module for each of <paramref name="ids"/> and for everything those depend on, however deep,
    /// returned in the order the catalog holds them: a world is built from the modules it needs and no
    /// others, and two calls with the same IDs make the same world. A module is made again for every world,
    /// so no two worlds share one.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// One of the IDs, or something a module of them depends on, is not in the catalog. Nothing is made: a
    /// world missing a module its modules need would fail to load anyway.
    /// </exception>
    internal IModule[] MadeWithWhatTheyDependOn(IReadOnlyList<NamespacedId> ids)
    {
        var made = new IModule?[_modules.Length];
        var needed = new Queue<NamespacedId>(ids);
        while (needed.Count > 0)
        {
            var id = needed.Dequeue();
            var at = Array.FindIndex(_modules, module => module.Id == id);
            if (at < 0)
            {
                throw new InvalidOperationException(
                    $"Module '{id}' is needed and this program does not have it. It has: {NamesWithVersions}.");
            }

            if (made[at] is not null)
            {
                continue;
            }

            var module = _modules[at].New();
            made[at] = module;
            foreach (var dependency in module.DependsOn)
            {
                needed.Enqueue(dependency);
            }
        }

        return Array.FindAll(made, module => module is not null)!;
    }

    /// <summary>
    /// The def types the catalog's modules bring, gathered before anything is loaded: a verb that reads
    /// content has no world, so this is where its def types come from and nothing is handed in beside it.
    /// </summary>
    internal DefTypeRegistry DefTypes() => ModuleDefTypes.Of(OneOfEach());

    /// <summary>
    /// The rule values the catalog's modules register, gathered the same way and at the same point as
    /// <see cref="DefTypes"/>: a verb that reads content runs no world, so these are the values its packs'
    /// rules may name, and a pack that names another is a fault of that pack.
    /// </summary>
    internal RuleValueCatalogue RuleValues() => ModuleRuleValues.Of(OneOfEach());

    /// <summary>
    /// One fresh instance of every module of the catalog, in the catalog's order. A verb that reads content
    /// asks for these rather than for the two registries above, because the packs it reads bring modules of
    /// their own to register beside them (<c>ContentCommand.ModulesOf</c>).
    /// </summary>
    internal IModule[] OneOfEach()
    {
        var modules = new IModule[_modules.Length];
        for (var i = 0; i < modules.Length; i++)
        {
            modules[i] = _modules[i].New();
        }

        return modules;
    }

    /// <summary>
    /// Makes the module of this ID, or answers null where the catalog has none. This is what a replay is
    /// played back against: a replay names its modules by ID and version, and the version it names is
    /// judged by the playback itself, which refuses a replay no module of the catalog answers for.
    /// </summary>
    internal IModule? New(NamespacedId id) => Array.Find(_modules, module => module.Id == id)?.New();

    /// <summary>
    /// A catalog of this one's modules and these as well, which is how a pack's own code takes part in a run.
    /// This catalog's modules stay first, so the order a pack was loaded in decides nothing a scenario's own
    /// module list does not: a module is looked up by ID either way.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// One of them makes a module of an ID this catalog already has. A caller reading a pack's code refuses
    /// that as a content fault naming the pack, before it reaches here (see <see cref="ScenarioCode"/>).
    /// </exception>
    internal ModuleCatalog With(IReadOnlyList<Func<IModule>> more)
    {
        ArgumentNullException.ThrowIfNull(more);
        return new([.. _modules.Select(module => module.New), .. more]);
    }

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

    /// <summary>
    /// Looks up every module the scenario names and makes none, so a scenario naming a module the catalog
    /// has not is refused before anything of a run exists. A world is built from modules of its own, so a
    /// host that refuses a scenario this way makes nothing it then throws away.
    /// </summary>
    /// <inheritdoc cref="Build" path="/exception"/>
    internal void RefuseWhatItHasNot(ScenarioFile scenario)
    {
        for (var i = 0; i < scenario.Modules.Count; i++)
        {
            Find(scenario, scenario.Modules[i]);
        }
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
