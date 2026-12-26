// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

using Economicon.Content;
using Economicon.Core;
using Economicon.HotReload;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The reload <c>engine:reload-under-load</c> measures: one file of the patched content pack set saved by an
/// editor while a world ticks under load, read and validated in the background, and swapped into the world at
/// the next tick boundary. It is the whole path a modder's save takes, timed between the three instants
/// work/m3-hot-reload/progress.md fixes (T4): the save is the atomic replace returning, the content is in use
/// when the tick that applied the reload returns, and the swap is what the command step of that tick cost.
///
/// Everything but the swap happens off the tick: the save and the watch poll run on a thread of this
/// scenario's own and the load on the background seam the hot-reload assembly uses, so the tick thread does
/// no more than take the prepared candidate, stage it, submit one command and advance.
/// </summary>
internal sealed class ReloadUnderLoad : IDisposable
{
    /// <summary>The most the goal allows between the save and the new content being in use.</summary>
    public static readonly TimeSpan SaveToUseLimit = TimeSpan.FromSeconds(2);

    /// <summary>The most the goal allows the swap at the tick boundary to cost.</summary>
    public static readonly TimeSpan BoundarySwapLimit = TimeSpan.FromMicroseconds(100);

    // How long the editor thread waits for its tick or for the watch before giving up on the pass.
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromMinutes(1);

    // A folder of this scenario's own, under the prefix BenchPackFixture will rewrite beneath: the save would
    // otherwise change the fixture engine:patched-content-load measures in the same pass.
    private const string FolderPrefix = "economicon-bench-patched-content-reload";

    // The field the save changes: the first whole number of the added defs file. One value is the smallest
    // edit a modder makes, and enough for the content to load to a different fingerprint.
    private const string EditedField = "\"count\": ";

    // The command step's own ID. Economicon.Sim shows it to its own tests only, so every reader of a system's
    // times outside that assembly names it this way (BenchSystemTimesTests, DiagWorld).
    private const string CommandStep = "engine:apply-commands";

    // The reload the constructor submits so the path is warm before the measured ticks reach it.
    private const int WarmUpReloads = 1;

    // Both read once, off the tick: building the command type's ID per submit allocates, and so does a method
    // group converted to a delegate where it is used (work/m2-commands-events/progress.md, T10).
    private static readonly NamespacedId ReloadCommand = new(ContentReloads.CommandType);
    private static readonly CommandPayloadWriter<ContentReload> WriteReload = ContentReload.Write;

    private readonly World _world;
    private readonly TimeProvider _time;
    private readonly PackWatch _watch;
    private readonly ReloadPreparation _preparation;
    private readonly Thread _editor;
    private readonly string _editedPath;
    private readonly long _savesOnPassTick;
    private readonly int _commandStepOrder;

    private volatile bool _saveNow;
    private volatile bool _stopping;

    // What the collector cost the measured ticks. A reload's tick times stand or fall on it: the background
    // load is the only thing in the pass that allocates, and a collection stops all eight tick threads
    // (work/m3-hot-reload/progress.md, T4).
    private TimeSpan _pauseAt;
    private int _gen0At;
    private int _gen1At;
    private int _gen2At;

    private long _savedAt;
    private long _inUseAt;
    private long _swapTimestamps = -1;
    private long _appliedOnTick = -1;
    private long _defsInUse;
    private bool _tookAnAttempt;
    private ReloadAttemptResult _attempt = ReloadAttemptResult.Prepared;
    private bool _hadACandidate;

    // Why the attempt carried no content: the errors of a load that failed or the reasons of a refusal, so a
    // pass that measured nothing says what stopped it instead of only that it came back empty.
    private string _whyNot = string.Empty;

    /// <summary>
    /// Watches <paramref name="content"/>'s mod pack over <paramref name="world"/>, saving its edit on the
    /// pass tick <paramref name="savesOnPassTick"/> so the whole wait lies inside the measured ticks.
    /// </summary>
    public ReloadUnderLoad(World world, PatchedContentLoad content, long savesOnPassTick, TimeProvider time)
    {
        _world = world;
        _time = time;
        _savesOnPassTick = savesOnPassTick;
        _editedPath = Path.Combine(content.Folder, EditedFile);
        _commandStepOrder = OrderOfTheCommandStep(world);

        IModule[] modules = [new ContentReadModule()];
        var defTypes = ModuleDefTypes.Of(modules);
        var ruleValues = ModuleRuleValues.Of(modules);
        // The watch reads the machine's clock and not the pass's. A quiet window is real time passing with no
        // further save, so it closes only while a real clock runs: handed a pass clock that stands still (the
        // suite's own pass of the whole verb does exactly that, EngineSuiteTests), the watch would hold the
        // editor's save for a window that never closes and nothing would be measured. The pass's own numbers
        // stay on the clock the verb handed in, which on a real run is this same clock.
        _watch = PackWatch.Over(PatchedContentPack.PackId, content.Folder, TimeProvider.System);
        var inUse = ContentInUse(content, defTypes, ruleValues);
        _preparation = ReloadPreparation.Of(
            content.Sources, [], defTypes, ruleValues, modules, inUse.Defs, inUse.Rules);

        // The process's first command submit and first database swap cost one-time runtime setup: 160 bytes
        // of it on the submitting thread (work/m3-hot-reload/progress.md, T4). A game has been submitting
        // commands for its whole run by the time a modder saves a file, so the pass spends them before its
        // warm-up ticks. This reload puts the world's own database back in use and changes nothing in it.
        var warmUp = _world.StageReload(_world.Defs, ContentFingerprint.OfNoPacks(modules));
        _world.Submit(ReloadCommand, playerSlot: 0, _world.Tick, sequence: 0, warmUp, WriteReload);

        _editor = new Thread(SaveAndPrepare) { IsBackground = true, Name = "econ bench reload editor" };
        _editor.Start();
    }

    /// <summary>The file of the mod pack the editor saves, relative to the pack's folder.</summary>
    public static string EditedFile { get; } = Path.Combine("defs", "added.json");

    /// <summary>The scenario's own folder for the mod pack its save writes over.</summary>
    public static string Folder => Path.Combine(Path.GetTempPath(), FolderPrefix);

    /// <summary>The save-to-use time of the pass, or zero while no reload has reached a tick.</summary>
    public TimeSpan SaveToUse => _appliedOnTick < 0 ? TimeSpan.Zero : _time.GetElapsedTime(_savedAt, _inUseAt);

    /// <summary>What the command step of the applying tick cost, or zero while none has run.</summary>
    public TimeSpan BoundarySwap =>
        _swapTimestamps < 0 ? TimeSpan.Zero : _time.GetElapsedTime(0, _swapTimestamps);

    /// <summary>What the pass measured, for the report's one line.</summary>
    public string Produced => string.Create(
        CultureInfo.InvariantCulture,
        $"in use {SaveToUse.TotalMilliseconds:F0} ms after the save, swap {BoundarySwap.TotalMicroseconds:F1} us");

    /// <summary>
    /// One tick of the world, with the reload taken, staged and submitted as a host does it. Everything here
    /// runs on the tick thread, so none of it may allocate.
    /// </summary>
    public void RunTick(long passTick)
    {
        if (passTick == _savesOnPassTick)
        {
            _pauseAt = GC.GetTotalPauseDuration();  // Read here: the measured ticks start with this one.
            _gen0At = GC.CollectionCount(0);
            _gen1At = GC.CollectionCount(1);
            _gen2At = GC.CollectionCount(2);
            _saveNow = true;
        }

        if (!_tookAnAttempt && _preparation.TryTakeAttempt(out var attempt))
        {
            Take(attempt!);
        }

        _world.Advance();

        if (_appliedOnTick < 0 && _world.Reloads > WarmUpReloads)
        {
            _inUseAt = _time.GetTimestamp();
            _swapTimestamps = _world.GetSystemTime(_commandStepOrder, _world.TimedTickCount - 1);
            _defsInUse = _world.Defs.Count;
            _appliedOnTick = _world.LastReload?.Tick ?? -1;
        }
    }

    /// <summary>The numbers the report carries beside the tick times.</summary>
    public IReadOnlyDictionary<string, long> Counts() =>
        new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["saveToUseNanoseconds"] = (long)SaveToUse.TotalNanoseconds,
            ["boundarySwapNanoseconds"] = (long)BoundarySwap.TotalNanoseconds,
            ["reloadAppliedOnTick"] = _appliedOnTick,
            ["defsInUseAfterTheSwap"] = _defsInUse,
            ["reloadsApplied"] = _world.Reloads - WarmUpReloads,
            ["pauseMicroseconds"] = (long)(GC.GetTotalPauseDuration() - _pauseAt).TotalMicroseconds,
            ["gen0"] = GC.CollectionCount(0) - _gen0At,
            ["gen1"] = GC.CollectionCount(1) - _gen1At,
            ["gen2"] = GC.CollectionCount(2) - _gen2At,
        };

    /// <summary>Every way the pass failed to be the reload it claims to measure, one line each.</summary>
    public IReadOnlyList<string> Faults()
    {
        var faults = new List<string>();
        if (!_tookAnAttempt)
        {
            faults.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"The save on pass tick {_savesOnPassTick} never came back as a candidate; nothing was measured."));
            return faults;
        }

        if (_attempt != ReloadAttemptResult.Prepared || !_hadACandidate)
        {
            faults.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"The prepared reload came back {_attempt}, with no content to use. {_whyNot}"));
        }

        if (_appliedOnTick < 0)
        {
            faults.Add("The reload reached no tick boundary before the pass ran out of ticks.");
        }
        else
        {
            AddTimeFaults(faults);
        }

        if (_world.Reloads != WarmUpReloads + 1)
        {
            faults.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"The world applied {_world.Reloads - WarmUpReloads} reloads, not the pass's one."));
        }

        return faults;
    }

    public void Dispose()
    {
        _stopping = true;
        _editor.Join(TimeSpan.FromSeconds(5));
        _watch.Dispose();
    }

    /// <summary>
    /// The same file with its first count one higher: the one value the editor's save changes. It fails
    /// loudly on a file without that field, because a save that changed nothing would be measured all the
    /// same and read as a reload that worked.
    /// </summary>
    internal static string TheEditedTextOf(string text)
    {
        var field = text.IndexOf(EditedField, StringComparison.Ordinal);
        var from = field < 0 ? text.Length : field + EditedField.Length;
        var to = from;
        while (to < text.Length && char.IsAsciiDigit(text[to]))
        {
            to++;
        }

        if (to == from)
        {
            throw new InvalidOperationException(
                $"The def file to edit holds no {EditedField.Trim()} field with a whole number to raise.");
        }

        var raised = long.Parse(text.AsSpan(from, to - from), CultureInfo.InvariantCulture) + 1;
        return string.Concat(
            text.AsSpan(0, from), raised.ToString(CultureInfo.InvariantCulture), text.AsSpan(to));
    }

    // The content the host has in use when the editor saves: the pack set as it stands before the edit. A
    // reload is refused unless the candidate holds the same def IDs and the same world settings and tunable
    // defaults (T5), and this pass's world is a core-load world whose stores read no defs, so its own
    // database is empty and all 24500 defs of the pack set would read as content a reload may not add. Read
    // once here, before the warm-up ticks, so the load is off the measured ticks.
    private static (DefDatabase Defs, CompiledRules Rules) ContentInUse(
        PatchedContentLoad content, DefTypeRegistry defTypes, RuleValueCatalogue ruleValues)
    {
        using var packs = PackSet.Open(content.Sources);
        var load = ContentLoad.Of(packs, defTypes, ruleValues);
        if (!load.Ok || load.Database is null)
        {
            throw new InvalidOperationException(
                $"The benchmark's pack set under '{content.Folder}' did not load before the pass edited it: "
                    + $"{(load.Ok ? "no database was built" : load.Errors[0].ToString())}");
        }

        return (load.Database, load.Rules);
    }

    private static int OrderOfTheCommandStep(World world)
    {
        var step = new NamespacedId(CommandStep);
        for (var order = 0; order < world.SystemCount; order++)
        {
            if (world.GetSystem(order) == step)
            {
                return order;
            }
        }

        throw new InvalidOperationException($"The world runs no {CommandStep}, so no swap can be timed.");
    }

    private void AddTimeFaults(List<string> faults)
    {
        var saveToUse = SaveToUse;
        if (saveToUse > SaveToUseLimit)
        {
            faults.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"In use {saveToUse.TotalMilliseconds:F0} ms after the save, over {SaveToUseLimit.TotalSeconds:F0} s."));
        }

        var swap = BoundarySwap;
        if (swap > BoundarySwapLimit)
        {
            faults.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"The boundary swap took {swap.TotalMicroseconds:F1} us, over {BoundarySwapLimit.TotalMicroseconds:F0} us."));
        }

        if (_defsInUse != PatchedContentLoad.DefsBoundPerTick)
        {
            faults.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{_defsInUse} defs in use after the swap, not the {PatchedContentLoad.DefsBoundPerTick} expected."));
        }
    }

    private void Take(ReloadAttempt attempt)
    {
        _tookAnAttempt = true;
        _attempt = attempt.Result;
        var candidate = attempt.Candidate;
        if (candidate is null)
        {
            _whyNot = string.Join(
                " ",
                attempt.Refusals.Select(refusal => refusal.Message)
                    .Concat(attempt.Errors.Select(error => error.ToString())));
            return;
        }

        _hadACandidate = true;
        var staged = _world.StageReload(candidate.Defs, candidate.Fingerprint);
        _world.Submit(ReloadCommand, playerSlot: 0, _world.Tick, sequence: 0, staged, WriteReload);
    }

    // The editor: the text is built before the wait so that the save itself is one write and one replace, as
    // an editor's is, and the instant the replace returns is what save-to-use is measured from.
    private void SaveAndPrepare()
    {
        var edited = TheEditedTextOf(File.ReadAllText(_editedPath));
        var temporary = _editedPath + ".tmp";
        if (!WaitUntil(() => _saveNow))
        {
            return;
        }

        File.WriteAllText(temporary, edited);
        File.Move(temporary, _editedPath, overwrite: true);
        _savedAt = _time.GetTimestamp();

        PackEdit edit = default;
        if (WaitUntil(() => _watch.TryTakeEdit(out edit)))
        {
            // One peer: the pass measures a game reloading on its own machine, which is where a modder
            // saves a file. A session of several peers refuses a reload outright and measures nothing.
            _preparation.Begin(edit, peers: 1);
        }
    }

    // The repo's wait on a file the rest of the machine is still writing (ConnectionFile): it yields rather
    // than holding a core, which matters here because eight worker threads are ticking beside it. The bound is
    // far longer than a pass, so it only ends a thread whose pass has gone wrong; the fault lines say which.
    private bool WaitUntil(Func<bool> ready) =>
        SpinWait.SpinUntil(() => ready() || _stopping, GiveUpAfter) && !_stopping;
}
