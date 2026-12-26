// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Moments;
using Microsoft.Extensions.Logging;

namespace TestMod.Presentation;

/// <summary>
/// The mod's own reason to report a moment: the floor it draws runs hot, and once a cell of it passes the
/// warmth the mod was built with, the mod asks the engine for a report of that very frame and gives it a
/// note in words of its own. Nothing of the report itself is the mod's - the picture, the copy of the world,
/// the recent log, the bundle and the manifest are the engine's - and the mod reaches it through
/// <see cref="MomentReporting.AskForAReport"/>, the surface a game's own code reaches it through
/// (goal.md, "The feature works through mods and across games").
/// </summary>
/// <remarks>
/// Both calls here belong to the thread that draws: the warmth is taken from the frame that drew it and the
/// report is asked for where a game asks the surface anything, which is its interface step. Neither
/// allocates while the floor stays cool, so a mod watching its floor costs a frame nothing until the frame
/// it reports.
/// </remarks>
public sealed partial class FloorMoment
{
    /// <summary>What the mod writes its own lines about the floor under.</summary>
    public const string LogCategory = "testmod.floor";

    private readonly MomentReporting _reporting;
    private readonly JsonLinesLogger _logger;
    private readonly float _warmthWorthReporting;
    private float _hottestDrawn;

    /// <summary>
    /// Reports a moment through <paramref name="reporting"/> once a cell of the floor is drawn at
    /// <paramref name="warmthWorthReporting"/> or warmer, saying so in the run's own
    /// <paramref name="log"/> as the mod says anything.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="reporting"/> or <paramref name="log"/> is null.</exception>
    public FloorMoment(MomentReporting reporting, JsonLinesLog log, float warmthWorthReporting)
    {
        ArgumentNullException.ThrowIfNull(reporting);
        ArgumentNullException.ThrowIfNull(log);

        _reporting = reporting;
        _logger = log.CreateLogger(LogCategory);
        _warmthWorthReporting = warmthWorthReporting;
    }

    /// <summary>The note the mod submitted with its report, or null until it has asked for one.</summary>
    public string? Note { get; private set; }

    /// <summary>
    /// The floor as a frame drew it: the warmth of its hottest cell is kept and nothing else, because that
    /// is all the mod decides by.
    /// </summary>
    public void TheFloorAsItWasDrawn(ReadOnlySpan<FloorCell> cells)
    {
        for (var cell = 0; cell < cells.Length; cell++)
        {
            if (cells[cell].Warmth > _hottestDrawn)
            {
                _hottestDrawn = cells[cell].Warmth;
            }
        }
    }

    /// <summary>
    /// Asks the engine for a report of the moment the floor got too hot and submits the mod's own note with
    /// it, and answers whether this call was the one that asked. Once is enough: a floor that stays hot is
    /// the same moment, so a mod that has reported it asks no more. A refused request (the run is closing,
    /// or a report is already being collected) leaves the mod asking again on a later frame.
    /// </summary>
    public bool ReportTheFloorIfItGotTooHot()
    {
        if (this.Note is not null || _hottestDrawn < _warmthWorthReporting)
        {
            return false;
        }

        // Before the report is asked for, so the line stands in the recent log the report carries: what the
        // reader of a report wants of the mod is why the mod thought the moment worth keeping.
        var warmth = long.CreateSaturating(_hottestDrawn);
        LogTheFloorIsTooHot(_logger, warmth);

        _reporting.AskForAReport();
        if (_reporting.Collecting is null)
        {
            return false;
        }

        var note = FormattableString.Invariant($"the floor reached {warmth} warmth at the stove");
        _reporting.Submit(note);
        this.Note = note;
        return true;
    }

    // Declared the way a mod declares one: the build writes the body as one typed call, so the mod's own
    // diagnostics cost the frame no allocation (Economicon.Core, LogMessageAttribute).
    [LogMessage(LogLevel.Information, "The floor reached {Warmth} warmth, so the mod is reporting the moment")]
    private static partial void LogTheFloorIsTooHot(JsonLinesLogger logger, long warmth);
}
