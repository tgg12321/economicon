// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The load <c>engine:content-fingerprint</c> measures: the content fingerprint of the set
/// <see cref="PatchedContentLoad"/> builds - <c>content-read</c>'s 20,000 defs with a mod's 2,000 patches,
/// 1,000 replaces, 500 removes and 5,000 added defs over them - taken once a tick through the one call a
/// save, a replay or a joining client makes (<see cref="ContentFingerprint.Of(ContentLoad, PackSet, DefTypeRegistry, IReadOnlyList{FingerprintedModule}, IReadOnlyList{FingerprintedCode})"/>).
/// <para>
/// Writing the two packs, reading them and loading them happen in the scenario's start, which is not timed,
/// as <see cref="DefsLookupLoad"/>'s database is built there: what a tick measures is the fingerprint of
/// content already loaded, which is when one is ever asked for. Public so the tests and the suite can run
/// it, as the loads it builds on are.
/// </para>
/// </summary>
public sealed class ContentFingerprintLoad : IDisposable
{
    /// <summary>
    /// The ticks of a pass before the measured ones, and the measured ticks: the patched load's counts, for
    /// its reasons (<see cref="PatchedContentLoad"/>) - it is that load's content being fingerprinted - and
    /// an odd count of measured ticks puts the median on the middle tick.
    /// </summary>
    public const int WarmUpTicks = 5;

    /// <summary>The measured ticks of a pass.</summary>
    public const int MeasuredTicks = 11;

    /// <summary>
    /// What a measured tick may cost: the median of 70 ms the owner set for this set from what T6 measured
    /// on his PC (goal.md, <c>Performance</c>; questions.md, Q11).
    ///
    /// The 99th percentile and the slowest tick, which the goal does not name, are content-load's in
    /// proportion, as the patched load's tail is: 157.5 ms is the 2.25x content-load's 900 ms is of its
    /// 400 ms (<see cref="WholeContentLoad.Budget"/>, <see cref="PatchedContentLoad.Budget"/>). A budget may
    /// be tightened and never loosened.
    /// </summary>
    public static readonly TickBudget Budget = new(
        Median: TimeSpan.FromMilliseconds(70),
        Percentile99: TimeSpan.FromMilliseconds(157.5),
        Maximum: TimeSpan.FromMilliseconds(157.5));

    // The generated defs of both packs hold no modifier and no effect, so an empty catalogue is what a load
    // of them takes (ContentLoad.Of), as the trail's own load passes (ContentTrail).
    private static readonly RuleValueCatalogue NoRuleValues = new([]);

    private readonly DefTypeRegistry _defTypes;
    private readonly PackSet _packs;
    private readonly ContentLoad _content;

    // Built once here, as the def types are: the catalogue makes the array every time it is asked, and a
    // tick measures the fingerprint and not the gathering of what goes into it.
    private readonly ImmutableArray<FingerprintedModule> _modules;

    /// <summary>The machine's one bench fixture, loaded: the mod over the pack <c>content-read</c> reads.</summary>
    /// <exception cref="InvalidOperationException">
    /// The packs did not load, so there is no content to fingerprint and a tick would measure a fault.
    /// </exception>
    public ContentFingerprintLoad()
        : this(new PatchedContentLoad())
    {
    }

    /// <summary>
    /// The fingerprint of <paramref name="patched"/>'s content, for a test that must not write over the
    /// fixture a measurement on this machine reads.
    /// </summary>
    /// <param name="patched">The load whose two packs are read and fingerprinted.</param>
    /// <exception cref="InvalidOperationException">
    /// The packs did not load, so there is no content to fingerprint and a tick would measure a fault.
    /// </exception>
    public ContentFingerprintLoad(PatchedContentLoad patched)
    {
        ArgumentNullException.ThrowIfNull(patched);

        // Registered once, here in the start, as the loads this one reads register them: a tick measures the
        // fingerprint a save takes and not the registration the host does once at launch.
        _defTypes = ModuleDefTypes.Of(new ContentReadModule());
        _packs = PackSet.Open(patched.Sources);
        _content = ContentLoad.Of(_packs, _defTypes, NoRuleValues);
        if (!_content.Ok)
        {
            _packs.Dispose();
            throw new InvalidOperationException(
                $"The benchmark's own packs under '{string.Join("', '", patched.Sources)}' did not load: "
                    + $"{_content.Errors[0]}");
        }

        // The engine's own modules, as a running host's fingerprint carries them (ContentTrail): a save that
        // left them out would not know which code the content was loaded by.
        _modules = ModuleCatalog.OfTheEngine.IdsWithVersions;
        Packs = _packs.Packs.Length;
    }

    /// <summary>
    /// How many fingerprints the ticks so far took; none until one has run. A tick takes exactly one, so the
    /// count says which ticks really ran.
    /// </summary>
    public long FingerprintsTaken { get; private set; }

    /// <summary>
    /// The fingerprint the latest tick took; zero until one has run. Every tick reaches the same number -
    /// the content does not change between them - so a reader of the report can compare this machine's
    /// content with another machine's without running anything.
    /// </summary>
    public ulong Value { get; private set; }

    /// <summary>The content part of that fingerprint, the hash over the canonical form of every def.</summary>
    public ulong ContentHash { get; private set; }

    /// <summary>How many defs the fingerprint covers: all of the patched set's.</summary>
    public int Defs => _content.Defs.Length;

    /// <summary>How many packs it names, in load order: the pack and the mod over it.</summary>
    public int Packs { get; }

    /// <summary>How many modules it names: the engine's own.</summary>
    public int Modules => _modules.Length;

    /// <summary>
    /// What the pass produced, as its report line says it: the fingerprints its ticks took, the defs each
    /// covered, and the number and content hash they reached.
    /// </summary>
    public string Produced =>
        FormattableString.Invariant($"{FingerprintsTaken} fingerprints of {Defs} defs, ")
            + FormattableString.Invariant($"value 0x{Value:X16}, content hash 0x{ContentHash:X16}");

    /// <summary>
    /// Takes the fingerprint of the loaded content and keeps what it reached. The tick's own number is not
    /// part of it: a fingerprint is of content alone, and <see cref="FingerprintsTaken"/> is what says a
    /// tick ran.
    /// </summary>
    public void RunTick()
    {
        var fingerprint = ContentFingerprint.Of(
            _content, _packs, _defTypes, _modules, []);

        Value = fingerprint.Value;
        ContentHash = fingerprint.ContentHash;
        FingerprintsTaken++;
    }

    /// <summary>Closes the packs the load reads, which hold the files open.</summary>
    public void Dispose() => _packs.Dispose();
}
