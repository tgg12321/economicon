// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Sim;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The load <c>engine:patched-content-load</c> measures: the whole content load of <c>content-read</c>'s pack
/// with a mod pack over it - 2,000 patches, 1,000 replaces, 500 removes and 5,000 defs of its own inheriting
/// three levels deep (goal.md, <c>Performance</c>) - read, bound, patched, inherited, resolved and built into
/// a database through the one call a game makes to load its content (<see cref="ContentLoad.Of"/>). The mod
/// lives in one folder of the machine beside the pack it changes, written the first time and read by every
/// pass after that, so a pass reads content that has been on the disk as a player's has; a pass that had to
/// write it says so (<see cref="Produced"/>). Writing and checking happen in the scenario's start, which is
/// not timed. Public so the tests and the suite can run it, as the loads it builds on are.
/// </summary>
public sealed class PatchedContentLoad
{
    /// <summary>How many defs of the pack below it the mod patches (goal.md, *Performance*).</summary>
    public const int Patches = 2_000;

    /// <summary>How many defs of that pack the mod replaces whole.</summary>
    public const int Replaces = 1_000;

    /// <summary>How many defs of that pack the mod removes.</summary>
    public const int Removes = 500;

    /// <summary>How many defs of its own the mod adds, every one of them in a chain of heirs.</summary>
    public const int AddedDefs = 5_000;

    /// <summary>How many levels of heirs a chain holds under its root.</summary>
    public const int ChainLevels = 3;

    /// <summary>
    /// How many chains those added defs make: a root and a heir per level in each, which is the shape the
    /// merge the budget was measured on runs over (progress.md, T1).
    /// </summary>
    public const int Chains = AddedDefs / (ChainLevels + 1);

    /// <summary>
    /// How many defs a tick binds: the pack's own less the ones the mod removed, and the mod's added defs.
    /// A tick binds all of them or throws, so the count after a pass says which ticks really ran.
    /// </summary>
    public const int DefsBoundPerTick = ContentReadLoad.Defs - Removes + AddedDefs;

    /// <summary>
    /// How many references a tick resolves: two from every def it binds, as the generated defs of both packs
    /// each name two others of their own type (<see cref="ContentReadLoad.ReferencesPerDef"/>).
    /// </summary>
    public const int ReferencesResolvedPerTick = DefsBoundPerTick * ContentReadLoad.ReferencesPerDef;

    /// <summary>
    /// The ticks of a pass before the measured ones, and the measured ticks: content-load's counts, for
    /// content-load's reasons (<see cref="WholeContentLoad"/>) - this tick is that tick with a mod's changes,
    /// an inheritance pass and a quarter more defs in it, so it is the most expensive in the suite, and an
    /// odd count of measured ticks puts the median on the middle tick.
    /// </summary>
    public const int WarmUpTicks = 5;

    /// <summary>The measured ticks of a pass.</summary>
    public const int MeasuredTicks = 11;

    /// <summary>
    /// What a measured tick may cost: the goal's median of 600 ms for this set
    /// (work/m3-inheritance-patching/goal.md, <c>Performance</c>), which stands.
    ///
    /// The 99th percentile and the slowest tick, which the goal does not name, are content-load's in
    /// proportion: this is that tick with more in it, so its tail is allowed no more of its own median than
    /// that tick's is of its, and 1,350 ms is the 2.25x content-load's 900 ms is of its 400 ms
    /// (<see cref="WholeContentLoad.Budget"/>). A budget may be tightened and never loosened.
    /// </summary>
    public static readonly TickBudget Budget = new(
        Median: TimeSpan.FromMilliseconds(600),
        Percentile99: TimeSpan.FromMilliseconds(1_350),
        Maximum: TimeSpan.FromMilliseconds(1_350));

    // Named after what writes it, so a folder found on a machine says where it came from, and the same name
    // on every run: one open of a file this machine wrote a second ago costs several times one of a file that
    // has been on the disk (work/m3-content-packs/progress.md, T13). A test's folder carries the same
    // prefix, which is what the load will delete under (CLAUDE.md, on deleting files).
    private const string FolderPrefix = "economicon-bench-patched-content";

    // The content of both packs carries no rule of its own kind: the generated defs hold no modifier and no
    // effect, so an empty catalogue is what a load of them takes (ContentLoad.Of).
    private static readonly RuleValueCatalogue NoRuleValues = new([]);

    private readonly ContentReadLoad _content;
    private readonly DefTypeRegistry _defTypes;

    /// <summary>The machine's one bench fixture: the mod over the pack <c>content-read</c> reads.</summary>
    public PatchedContentLoad()
        : this(new ContentReadLoad(), Path.Combine(Path.GetTempPath(), FolderPrefix))
    {
    }

    /// <summary>
    /// The same mod in <paramref name="folder"/>, over <paramref name="content"/>'s pack, for a test that
    /// must not write over the fixture a measurement on this machine reads.
    /// </summary>
    /// <param name="content">The load whose pack the mod changes.</param>
    /// <param name="folder">
    /// Where the mod pack is. Writing it removes whatever is there, so it must be a folder of this load's
    /// own: under the machine's temporary folder, named with the fixture's prefix.
    /// </param>
    public PatchedContentLoad(ContentReadLoad content, string folder)
    {
        ArgumentNullException.ThrowIfNull(content);

        _content = content;
        (Folder, WroteMod) = BenchPackFixture.Written(folder, FolderPrefix, PatchedContentPack.Files());

        // The pack it changes first and the mod after it, the order a game hands its folders in; the mod
        // names that pack as its dependency, so the loading order is the manifest's and not this list's.
        Sources = [content.Folder, Folder];

        // Registered once, here in the start, as content-read registers them: a tick measures the load a
        // game runs and not the registration it does once at launch. The mod adds defs of those same types,
        // which is what a data mod does (.claude/rules/moddability.md).
        _defTypes = ModuleDefTypes.Of(new ContentReadModule());
    }

    /// <summary>The folder the mod pack is read from, its manifest at the top of it.</summary>
    public string Folder { get; }

    /// <summary>Where both packs are, as the loading call takes them.</summary>
    public ImmutableArray<string> Sources { get; }

    /// <summary>
    /// Whether this load had to write the mod pack rather than read the one already there. A pass that wrote
    /// it read files written seconds earlier, which on a PC with a virus scanner in the path costs several
    /// times as much per open, so its time is not the load's (work/m3-content-packs/progress.md, T13).
    /// </summary>
    public bool WroteMod { get; }

    /// <summary>
    /// How many defs the ticks run so far bound; none until one has run. A tick binds every def of
    /// <see cref="DefsBoundPerTick"/> or throws, so the count says which ticks really ran.
    /// </summary>
    public long DefsBound { get; private set; }

    /// <summary>
    /// How many references those ticks resolved; none until one has run. Every def of the set refers to two
    /// others, so a tick resolves <see cref="ReferencesResolvedPerTick"/> or throws: the count says the
    /// references of a patched, replaced and inherited set really resolve and that the pass did not measure a
    /// load that reported a fault.
    /// </summary>
    public long ReferencesResolved { get; private set; }

    /// <summary>
    /// What the pass produced, as its report line says it: the defs its ticks bound and the references those
    /// ticks resolved.
    /// </summary>
    public string Produced => FormattableString.Invariant(
        $"{DefsBound} defs bound, {ReferencesResolved} references resolved");

    /// <summary>
    /// Reads both packs, applies the mod's changes, resolves the inheritance of its chains and the references
    /// of everything that stands, and builds the database, as a game's own load with a mod does.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The load reported a fault, so it bound no def, resolved no reference and built no database. A tick
    /// measuring one would measure the fault path instead of the work.
    /// </exception>
    public void RunTick()
    {
        using var packs = PackSet.Open(Sources);
        var load = ContentLoad.Of(packs, _defTypes, NoRuleValues);
        if (!load.Ok || load.Database is null)
        {
            throw new InvalidOperationException(
                $"The benchmark's own mod under '{Folder}' did not load over the pack under "
                    + $"'{_content.Folder}': "
                    + $"{(load.Ok ? "no database was built" : load.Errors[0].ToString())}");
        }

        DefsBound += load.Defs.Length;
        ReferencesResolved += load.ReferencesResolved;
    }
}
