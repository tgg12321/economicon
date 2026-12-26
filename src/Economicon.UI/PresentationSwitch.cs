// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Runtime.ExceptionServices;
using Economicon.Content;
using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.UI;

/// <summary>
/// Changing the look and the wording of a running game, one whole set at a time. The load and its checks run
/// off the frame thread; the glyphs the new set needs are warmed over the frames after it, a bounded share of
/// the glyph intake each; and only when they are all there does one write put the new set in use. Until then
/// a frame draws the old look and the old wording, so nothing on screen is ever half of each
/// (work/m5-themes-text/goal.md, <i>Switching</i>).
/// </summary>
/// <remarks>
/// <see cref="Begin"/> and <see cref="Advance"/> belong to the frame thread; the rest may be read from any
/// thread. A load that reported a fault changes nothing and leaves <see cref="Faults"/> to say why.
/// </remarks>
public sealed partial class PresentationSwitch
{
    /// <summary>
    /// How many glyphs one warming frame may ask for. A quarter of the <see cref="GlyphSupply"/>'s intake, so
    /// the frame's own drawing keeps three quarters of it: a warming that filled the intake would push the
    /// glyphs on screen out of it and blank the picture it is meant to be hiding behind.
    /// </summary>
    private const int GlyphsAskedPerWarmingFrame = 256;

    private readonly TextLibrary _texts;
    private readonly FontLibrary _fonts;
    private readonly GlyphSupply _glyphs;
    private readonly int _mostFramesAWarmingTakes;
    private readonly JsonLinesLogger _logger;
    private readonly Action<Action> _inTheBackground;

    // Written by the frame thread at the swap and read by every thread, so the whole set arrives at once.
    private PresentationSet? _inUse;

    private int _state;
    private int _framesTaken;

    // The frame thread's own count, and the one the bound is compared against: it starts at the first frame
    // that warms, so a load slower than the bound does not spend it before a single glyph has been asked for.
    private int _warmingFramesTaken;
    private int _glyphsToWarm;
    private int _glyphsWarmed;
    private int _refillsBefore;
    private int _refills;

    // The background thread writes these and publishes them by moving the state; the frame thread reads them
    // only after it has seen that state, so neither needs a lock.
    private PresentationSet? _loaded;
    private GlyphToWarm[] _toWarm = [];
    private ImmutableArray<ContentError> _faults = [];
    private ExceptionDispatchInfo? _failure;
    private UiScale _scale = UiScale.One;

    /// <summary>Takes what a switch reads, warms and publishes into.</summary>
    /// <param name="texts">The wordings and languages loaded, whose language this puts in use at the swap.</param>
    /// <param name="fonts">The fonts registered, whose faces turn a character into a glyph to warm.</param>
    /// <param name="glyphs">The supply the new set's glyphs are warmed into, and whose frames this follows.</param>
    /// <param name="mostFramesAWarmingTakes">
    /// How many frames a warming may take before the switch goes ahead without the glyphs that are left. A
    /// set the atlas cannot hold would otherwise keep the old look on screen for good; past this bound the
    /// new look arrives with some of its text missing for a few frames, which the frames after it fill in.
    /// Only the frames that warm count against it: the frames drawn while the load still runs warm nothing,
    /// so counting them would spend the bound on a slow load and publish a set with no glyph of it warmed.
    /// </param>
    /// <param name="logger">Where each switch, and each load that was refused, is recorded.</param>
    /// <param name="inTheBackground">
    /// How the load is run off the frame thread, or null for a thread of the pool. A test hands in a thread
    /// it can wait for.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="texts"/>, <paramref name="fonts"/>, <paramref name="glyphs"/> or
    /// <paramref name="logger"/> is null.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mostFramesAWarmingTakes"/> is not positive.</exception>
    public PresentationSwitch(
        TextLibrary texts,
        FontLibrary fonts,
        GlyphSupply glyphs,
        int mostFramesAWarmingTakes,
        JsonLinesLogger logger,
        Action<Action>? inTheBackground = null)
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(glyphs);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(mostFramesAWarmingTakes);

        _texts = texts;
        _fonts = fonts;
        _glyphs = glyphs;
        _mostFramesAWarmingTakes = mostFramesAWarmingTakes;
        _logger = logger;
        _inTheBackground = inTheBackground ?? (work => _ = Task.Run(work));
    }

    /// <summary>
    /// The look and the wording a frame draws with, or null before the first switch finished. Reading it
    /// allocates nothing.
    /// </summary>
    public PresentationSet? InUse => Volatile.Read(ref _inUse);

    /// <summary>How far the switch has got.</summary>
    public SwitchState State => (SwitchState)Volatile.Read(ref _state);

    /// <summary>
    /// How many frames the switch under way has taken so far, or how many the last one took: the number a
    /// game shows beside its other counts, and what proves a switch stays inside its bound.
    /// </summary>
    public int FramesTaken => Volatile.Read(ref _framesTaken);

    /// <summary>How many glyphs the new set needs warmed, as the load counted them.</summary>
    public int GlyphsToWarm => Volatile.Read(ref _glyphsToWarm);

    /// <summary>How many of those the last warming frame found in the atlas.</summary>
    public int GlyphsWarmed => Volatile.Read(ref _glyphsWarmed);

    /// <summary>
    /// How many times the atlas was refilled during the switch. A refill throws out the glyphs on screen as
    /// well, so a switch that caused one is a switch the atlas had no room for.
    /// </summary>
    public int Refills => Volatile.Read(ref _refills);

    /// <summary>What the last load reported, which is empty unless the last switch was refused.</summary>
    public ImmutableArray<ContentError> Faults => _faults;

    /// <summary>
    /// Starts a switch: the load runs off the frame thread and the frames after it warm what it needs.
    /// </summary>
    /// <param name="load">What builds the new set. <see cref="PresentationContent.Switching"/> is the usual one.</param>
    /// <param name="scale">The scale the frames are drawn at, which decides the pixel sizes to warm.</param>
    /// <param name="screens">
    /// The screens the new look will be drawn on. What their widgets show now and no wording says - a table's
    /// cells, a chart's labels, a field's text - is warmed as well, so the first frame of the new look draws
    /// it whole. Three things are not warmed, and their glyphs arrive over the frames after the switch: such
    /// text on a screen left out; rows a table shows only after the switch, because it was scrolled or the
    /// new look's rows are lower; and everything of a theme none of whose styles names a font, because which
    /// font the host then draws in is not the theme's to say. A theme that sets a size names its font too.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="load"/> is null.</exception>
    /// <exception cref="InvalidOperationException">A switch is under way already.</exception>
    public void Begin(PresentationLoad load, UiScale scale, params ReadOnlySpan<WidgetTree> screens)
    {
        ArgumentNullException.ThrowIfNull(load);
        if (State is SwitchState.Loading or SwitchState.Warming)
        {
            throw new InvalidOperationException(
                "A switch of the look and the wording is under way already: one at a time, so the set a "
                + "frame draws is never built from two of them.");
        }

        // Read here, on the thread that draws the screens: the load runs on another, which may not touch them.
        var shown = new ShownText();
        foreach (var screen in screens)
        {
            screen.WriteShownText(shown);
        }

        _scale = scale;
        _faults = [];
        _loaded = null;
        _toWarm = [];

        // What the load before this one threw belongs to that switch: left here it would be thrown out of
        // this switch's first frame, naming a theme the game is no longer switching to.
        Volatile.Write(ref _failure, null);
        Volatile.Write(ref _glyphsToWarm, 0);
        Volatile.Write(ref _glyphsWarmed, 0);
        Volatile.Write(ref _framesTaken, 0);
        _warmingFramesTaken = 0;
        Volatile.Write(ref _refills, 0);
        Volatile.Write(ref _refillsBefore, _glyphs.Statistics.Refills);
        Volatile.Write(ref _state, (int)SwitchState.Loading);
        _inTheBackground(() => LoadAndPlanTheWarming(load, shown));
    }

    /// <summary>
    /// Moves the switch along by one frame, on the frame thread, after the frame has asked for its own
    /// glyphs: it warms this frame's share of the new set's glyphs and, when they are all there, puts the
    /// new set in use. Answers whether that happened in this frame. Allocates nothing while warming.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Another thread opened this interface's frames, so this one draws none of them.
    /// </exception>
    public bool Advance()
    {
        RefuseAThreadThatDrawsNoFrames();
        ThrowWhatTheLoadThrew();
        var state = State;
        if (state is not (SwitchState.Loading or SwitchState.Warming))
        {
            return false;
        }

        Volatile.Write(ref _framesTaken, _framesTaken + 1);
        Volatile.Write(ref _refills, _glyphs.Statistics.Refills - Volatile.Read(ref _refillsBefore));
        if (state is SwitchState.Loading)
        {
            return false;
        }

        _warmingFramesTaken++;
        var ready = WarmThisFramesShare();
        if (!ready && _warmingFramesTaken < _mostFramesAWarmingTakes)
        {
            return false;
        }

        PutTheNewSetInUse(ready);
        return true;
    }

    // What the load threw, on the thread that asked for it. Thrown once and then forgotten, so a host whose
    // theme ID was wrong can try another one rather than throwing out of every frame from here on.
    private void ThrowWhatTheLoadThrew()
    {
        var failure = Volatile.Read(ref _failure);
        if (failure is null)
        {
            return;
        }

        Volatile.Write(ref _failure, null);
        failure.Throw();
    }

    // Warming asks the supply for glyphs, which is the frame thread's to do: another thread would write over
    // what that thread knows about the atlas, and nothing above would see it happen.
    private void RefuseAThreadThatDrawsNoFrames()
    {
        var drawing = _glyphs.FrameThread;
        if (drawing != 0 && drawing != Environment.CurrentManagedThreadId)
        {
            throw new InvalidOperationException(
                FormattableString.Invariant(
                    $"Thread {drawing} draws this interface's frames, so thread {Environment.CurrentManagedThreadId} may not move a switch along: warming asks for glyphs, and one thread does that."));
        }
    }

    // The background thread's whole job: build the new set, and then list the glyphs it will draw with, so
    // the frame thread has nothing to work out and nothing to allocate when it starts warming.
    private void LoadAndPlanTheWarming(PresentationLoad load, ShownText shown)
    {
        try
        {
            var faults = new List<ContentError>();
            var loaded = load(faults);
            if (loaded is not null)
            {
                // Checked here and not at the swap: Choose throws, and a throw between two frames would leave
                // the switch half done with no way to start another.
                RefuseALanguageNoPackDeclares(loaded.Language);
            }

            if (faults.Count > 0 || loaded is null)
            {
                _faults = [.. faults];
                Volatile.Write(ref _state, (int)SwitchState.Refused);
                LoadRefused(_logger, WhereTheFirstFaultIs(_faults), TheReasonItWasRefused(_faults), faults.Count);
                return;
            }

            _toWarm = GlyphsOf(loaded, _scale, shown);
            _loaded = loaded;
            Volatile.Write(ref _glyphsToWarm, _toWarm.Length);
            Volatile.Write(ref _state, (int)SwitchState.Warming);
        }
        catch (Exception problem)
        {
            // The top of a thread of our own: left unhandled here it would close the game with nothing to
            // read, so it is carried to the frame thread and thrown again out of Advance.
            Volatile.Write(ref _failure, ExceptionDispatchInfo.Capture(problem));
            Volatile.Write(ref _state, (int)SwitchState.Refused);
        }
    }

    private void RefuseALanguageNoPackDeclares(string language)
    {
        foreach (var declared in _texts.Languages)
        {
            if (string.Equals(declared.Code, language, StringComparison.Ordinal))
            {
                return;
            }
        }

        throw new ArgumentException(
            $"'{language}' is no language any loaded pack declares, so no switch can put it in use.",
            nameof(language));
    }

    // One write puts the whole set in use, and the language goes with it: both happen between two frames, on
    // the thread that draws them, so no frame can draw the new look with the old wording or the other way.
    private void PutTheNewSetInUse(bool warmed)
    {
        var loaded = _loaded!;

        // A reload's own wording, where the load read one: it is published here and not where it was read, so
        // a look and a wording saved together reach the screen in this one frame (TextLibrary.Prepare).
        _texts.PutWhatWasPreparedInUse();
        _texts.Choose(loaded.Language);
        Volatile.Write(ref _inUse, loaded);
        Volatile.Write(ref _state, (int)SwitchState.Settled);
        Switched(
            _logger,
            loaded.Theme.Theme.ToString(),
            loaded.Language,
            Volatile.Read(ref _framesTaken),
            Volatile.Read(ref _glyphsWarmed),
            Volatile.Read(ref _glyphsToWarm),
            Volatile.Read(ref _refills));
        if (!warmed)
        {
            WarmingRanOutOfFrames(
                _logger,
                Volatile.Read(ref _framesTaken),
                Volatile.Read(ref _glyphsToWarm) - Volatile.Read(ref _glyphsWarmed));
        }
    }

    [LogMessage(
        LogLevel.Information,
        "Switched to theme {Theme} and language {Language} after {Frames} frames, "
        + "{Warmed} of {Wanted} glyphs warmed, {Refills} atlas refills")]
    private static partial void Switched(
        JsonLinesLogger logger,
        string theme,
        string language,
        long frames,
        long warmed,
        long wanted,
        long refills);

    // The pack, the file and the line of the first fault, which is the one a modder fixes first: one line
    // says where a refused read went wrong rather than only how much did
    // (work/m5-mod-dev-mode/goal.md, <i>Done when</i>, "A mistake is safe").
    private static string WhereTheFirstFaultIs(ImmutableArray<ContentError> faults) =>
        faults.Length == 0 ? "nowhere in a file" : faults[0].Where.ToString();

    private static string TheReasonItWasRefused(ImmutableArray<ContentError> faults) =>
        faults.Length == 0
            ? "the load answered no look and wording."
            : $"{ContentError.NameOf(faults[0].Kind)}: {faults[0].Message}";

    [LogMessage(
        LogLevel.Warning,
        "A look and wording were refused at {Where}: {Reason} ({Faults} fault(s) in all)")]
    private static partial void LoadRefused(
        JsonLinesLogger logger, string where, string reason, long faults);

    [LogMessage(
        LogLevel.Warning,
        "Warming ran out of frames after {Frames}: the switch went ahead with {Missing} glyphs still to come")]
    private static partial void WarmingRanOutOfFrames(JsonLinesLogger logger, long frames, long missing);
}
