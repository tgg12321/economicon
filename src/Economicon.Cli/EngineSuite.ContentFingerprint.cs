// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The suite's fingerprint scenario, <c>engine:content-fingerprint</c>, and the pass it runs. In a file of
/// its own, as the suite's other loads are: the suite's own file is at the length the build allows. Its size
/// and budget are written beside its load (<see cref="ContentFingerprintLoad"/>).
/// </summary>
public sealed partial class EngineSuite
{
    // The report's names for the three numbers the scenario counts: the defs the content part was taken
    // over, and the packs and modules the other two parts name.
    private const string DefsFingerprintedCountName = "defsFingerprinted";
    private const string PacksFingerprintedCountName = "packsFingerprinted";
    private const string ModulesFingerprintedCountName = "modulesFingerprinted";

    private ContentFingerprintLoad? _contentFingerprint;

    /// <summary>
    /// How many fingerprints the latest pass of <c>content-fingerprint</c> took; none until it has run. A
    /// tick takes exactly one, so the count says which ticks really ran.
    /// </summary>
    public long ContentFingerprintsTaken => _contentFingerprint?.FingerprintsTaken ?? 0;

    /// <summary>
    /// The fingerprint the latest pass of <c>content-fingerprint</c> reached; zero until it has run. It is
    /// the one number two machines can be compared by without running anything.
    /// </summary>
    public ulong ContentFingerprintValue => _contentFingerprint?.Value ?? 0;

    /// <summary>
    /// How many defs the latest pass of <c>content-fingerprint</c> covered; none until it has run. A pass
    /// that covered another number fingerprinted another content set than the one the budget is for.
    /// </summary>
    public int ContentFingerprintDefs => _contentFingerprint?.Defs ?? 0;

    // The scenario as the suite hands it over.
    private BenchmarkScenario ContentFingerprintScenario() =>
        new($"{Name}:content-fingerprint", ContentFingerprintLoad.WarmUpTicks,
            ContentFingerprintLoad.MeasuredTicks, ContentFingerprintLoad.Budget, StartContentFingerprint)
        {
            // The canonical form the content part is hashed over is written out before it is hashed, which
            // is megabytes of text for a set this size. A fingerprint is taken when a game saves, replays or
            // admits a client and never inside a tick, as a load is (docs, design section 4.2), so the
            // zero-byte rule says nothing about it and its bytes are reported alone.
            MayAllocate = true,

            // What the pass took: the fingerprints its ticks took, the defs each covered, and the number and
            // content hash they reached (ContentFingerprintLoad.Produced).
            Produced = () => _contentFingerprint?.Produced ?? "0 fingerprints of 0 defs",

            // The three parts the number is folded from, each a field of its own: a reader of the report
            // sees that the content hash really covered every def and that both packs and every module were
            // named, without reading the suite.
            Counts = ContentFingerprintCounts,
        };

    // A pass of its own for every start, as the suite's other loads have: the packs are written, read and
    // loaded in the start, so a tick fingerprints loaded content and does nothing else. The last pass's
    // packs are closed first; the rest go on dispose.
    private Action<long> StartContentFingerprint(TimeProvider time)
    {
        _contentFingerprint?.Dispose();
        var load = new ContentFingerprintLoad();
        _contentFingerprint = load;

        return _ => load.RunTick();
    }

    // Called from Dispose, in a method of its own as the suite's other packs-and-threads fields are: the
    // null check written there took Dispose past the complexity the build allows.
    private void DisposeContentFingerprint() => _contentFingerprint?.Dispose();

    // Out of the scenario above so it stays one screen, as hash-load's counts are.
    private Dictionary<string, long> ContentFingerprintCounts() =>
        new(StringComparer.Ordinal)
        {
            [DefsFingerprintedCountName] = ContentFingerprintDefs,
            [PacksFingerprintedCountName] = _contentFingerprint?.Packs ?? 0,
            [ModulesFingerprintedCountName] = _contentFingerprint?.Modules ?? 0,
        };
}
