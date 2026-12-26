// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// Reads a running game's look and wording out of its pack folders again, so a save a modder makes in an
/// unpacked pack shows on screen without restarting it (work/m5-mod-dev-mode/goal.md, <i>Done when</i>). The
/// whole read - opening the packs, the loading stages, the fonts the new styles name and resolving the look -
/// runs as the <see cref="PresentationLoad"/> of a <see cref="PresentationSwitch"/>, which runs it off the
/// frame thread and puts the new look and the new wording in use together, in one frame. A read that reports
/// a fault changes nothing: the look and the wording already in use stay in use, and the switch's
/// <see cref="PresentationSwitch.Faults"/> name the pack, file and line of what is wrong.
/// </summary>
/// <remarks>
/// <para>
/// Whoever watches the folders tells this that a save settled (<see cref="SomethingWasSaved"/>), from any
/// thread; the frame thread then starts the read that is due (<see cref="BeginWhatIsDue"/>). One read runs at
/// a time and the newest save wins, as a pack reload does (<c>Economicon.HotReload.ReloadPreparation</c>):
/// saves that arrive while a read runs fold into one read of the newest content on disk.
/// </para>
/// <para>
/// Fonts are registered and read as the first load registers and reads them, so a style may name a font the
/// run did not have. Nothing else is reloaded: a texture, a mesh or a sound a pack holds is read where it was
/// read before, and a style naming one is drawn with what that read gave.
/// </para>
/// </remarks>
public sealed class PresentationReload
{
    private readonly ImmutableArray<string> _folders;
    private readonly ImmutableArray<string> _order;
    private readonly DefTypeRegistry _defTypes;
    private readonly RuleValueCatalogue _values;
    private readonly ThemeLibrary _themes;
    private readonly TextLibrary _texts;
    private readonly FontLibrary _fonts;
    private readonly IconSource _icons;
    private readonly PresentationSwitch _switching;
    private readonly ImmutableArray<ContentCheck> _stages;

    private int _saves;
    private int _reads;

    // The read whose outcome has been taken, and what it left: the frame thread's own, written and read
    // there alone (TakeWhatTheReadLeft).
    private int _answered;
    private int _reloads;
    private ContentError? _fault;

    private PresentationReload(
        ImmutableArray<string> folders,
        ImmutableArray<string> order,
        DefTypeRegistry defTypes,
        RuleValueCatalogue values,
        ThemeLibrary themes,
        TextLibrary texts,
        FontLibrary fonts,
        IconSource icons,
        PresentationSwitch switching,
        ImmutableArray<ContentCheck> stages)
    {
        _folders = folders;
        _order = order;
        _defTypes = defTypes;
        _values = values;
        _themes = themes;
        _texts = texts;
        _fonts = fonts;
        _icons = icons;
        _switching = switching;
        _stages = stages;
    }

    /// <summary>How many saves have been reported, which is what a game shows beside its other counts.</summary>
    public int SavesSeen => Volatile.Read(ref _saves);

    /// <summary>How many reads have been started, one per settled save that was not folded into another.</summary>
    public int Reads => Volatile.Read(ref _reads);

    /// <summary>How many reads have reached the screen, which is what a game shows beside its other counts.</summary>
    public int Reloads => Volatile.Read(ref _reloads);

    /// <summary>
    /// What the last read that was refused reported, with its pack, file and line, or null while nothing is
    /// wrong. It stays until a read reaches the screen, so the tools go on showing a mistake while the modder
    /// saves the file again, and a read that goes into use clears it
    /// (work/m5-mod-dev-mode/goal.md, <i>Done when</i>, "A mistake is safe").
    /// </summary>
    public ContentError? TheLastFault => Volatile.Read(ref _fault);

    /// <summary>The look and the wording the frames are drawing with, which a refused read leaves as it is.</summary>
    internal PresentationSet? InUse => _switching.InUse;

    /// <summary>
    /// A reload over the same pack folders, def types and rule values the game's own load used, reading into
    /// the same libraries: a reload that was not made the same way would not read the same content.
    /// </summary>
    /// <param name="folders">The pack folders, as the game's own load was given them.</param>
    /// <param name="playerOrder">
    /// The order the player chose, as pack IDs, exactly as the game's own <see cref="PackSet.Open"/> was
    /// given it; empty where it was given none. A reload that read the packs in another order would resolve
    /// another look out of the same files, because two styles of one slot settle in load order.
    /// </param>
    /// <param name="defTypes">The def types the game's modules registered.</param>
    /// <param name="values">The values the rules of this content may name.</param>
    /// <param name="themes">The library the themes and styles are read into again.</param>
    /// <param name="texts">The library the languages and wordings are read into again.</param>
    /// <param name="fonts">The fonts registered, which a new style naming a new font adds to.</param>
    /// <param name="icons">Where a texture of a style's icon comes from.</param>
    /// <param name="switching">The switch the read runs as a load of, and which puts it in use.</param>
    /// <param name="stages">
    /// The loading stages after binding that belong to the game rather than to the look and the wording, in
    /// the order they run. The theme and the text stages are this reload's own and are not among them.
    /// </param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static PresentationReload Of(
        IReadOnlyList<string> folders,
        IReadOnlyList<string> playerOrder,
        DefTypeRegistry defTypes,
        RuleValueCatalogue values,
        ThemeLibrary themes,
        TextLibrary texts,
        FontLibrary fonts,
        IconSource icons,
        PresentationSwitch switching,
        params ReadOnlySpan<ContentCheck> stages)
    {
        ArgumentNullException.ThrowIfNull(folders);
        ArgumentNullException.ThrowIfNull(playerOrder);
        ArgumentNullException.ThrowIfNull(defTypes);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(themes);
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(icons);
        ArgumentNullException.ThrowIfNull(switching);

        return new PresentationReload(
            [.. folders], [.. playerOrder], defTypes, values, themes, texts, fonts, icons, switching,
            [.. stages]);
    }

    /// <summary>
    /// Reports that a save in one of the watched folders has settled. Any thread may call it, it allocates
    /// nothing, and saves that arrive while a read is running fold into the one read after it.
    /// </summary>
    public void SomethingWasSaved() => Interlocked.Increment(ref _saves);

    /// <summary>
    /// Starts the read a settled save is waiting for, as a switch to <paramref name="theme"/> and
    /// <paramref name="language"/>, and answers whether it started one. The frame thread calls this once a
    /// frame, before it moves the switch along; it allocates nothing on a frame with no save to read and
    /// starts nothing while a switch is under way, so the frame never waits on the file system.
    /// </summary>
    /// <param name="theme">The ID of the theme in use, which the new content is resolved for.</param>
    /// <param name="language">The code of the language in use, which the new wording is read in.</param>
    /// <param name="scale">The scale the frames are drawn at, which decides the pixel sizes to warm.</param>
    /// <exception cref="ArgumentNullException"><paramref name="language"/> is null.</exception>
    public bool BeginWhatIsDue(NamespacedId theme, string language, UiScale scale)
    {
        ArgumentNullException.ThrowIfNull(language);

        var saves = Volatile.Read(ref _saves);
        if (saves == Volatile.Read(ref _reads)
            || _switching.State is SwitchState.Loading or SwitchState.Warming)
        {
            return false;
        }

        // Every save seen so far counts as read by this one: the read opens the packs itself, so it reads
        // whatever is on disk when it runs, which is what those saves left there.
        Volatile.Write(ref _reads, saves);
        _switching.Begin(Reading(theme, language), scale);
        return true;
    }

    /// <summary>
    /// Takes what the read that has finished left behind and answers whether <see cref="TheLastFault"/>
    /// moved, so a caller writes the message into its tools only on the frame it changed. The frame thread
    /// calls this once a frame, after it has moved the switch along; it allocates nothing, and it answers
    /// false while a read is still running, so a mistake stays on show until the read that fixes it is in use.
    /// </summary>
    public bool TakeWhatTheReadLeft()
    {
        var reads = Volatile.Read(ref _reads);
        if (reads == Volatile.Read(ref _answered)
            || _switching.State is SwitchState.Loading or SwitchState.Warming)
        {
            return false;
        }

        Volatile.Write(ref _answered, reads);
        var refused = _switching.State is SwitchState.Refused;
        if (!refused)
        {
            Volatile.Write(ref _reloads, _reloads + 1);
        }

        // The first of them: the load stops at the stage that found one, so the faults of one read are all
        // of that stage, and the one to fix first is the one it names first. A read refused with no fault is
        // one whose load threw, which the frame thread is given as the exception itself.
        var faults = _switching.Faults;
        var fault = refused && faults.Length > 0 ? faults[0] : null;
        var moved = !ReferenceEquals(fault, Volatile.Read(ref _fault));
        Volatile.Write(ref _fault, fault);
        return moved;
    }

    private PresentationLoad Reading(NamespacedId theme, string language) =>
        faults => Read(theme, language, faults);

    // The order matters, and it is the order of what a failure would leave behind. The themes publish first,
    // because no frame reads that library - a frame draws the resolved look the swap puts in use - so a fault
    // after this point leaves the screen as it was. The wording is read last and published by the swap, which
    // is what makes a look and a wording saved together arrive together (TextLibrary.Prepare).
    private PresentationSet? Read(NamespacedId theme, string language, ICollection<ContentError> faults)
    {
        var reported = faults.Count;
        using var packs = PackSet.Open(_folders, playerOrder: _order);
        var load = ContentLoad.Of(packs, _defTypes, _values, [_themes.Load, .. _stages]);
        if (!load.Ok)
        {
            foreach (var fault in load.Errors)
            {
                faults.Add(fault);
            }

            return null;
        }

        var content = new PresentationContent(_themes, _fonts, packs.Lookup, _icons);
        if (content.RegisterTheFontsTheStylesName(faults) > 0)
        {
            // On this thread, which is the switch's own and not the frame's: reading a font file into a face
            // is heavy one-off work (FontLibrary.Load).
            _fonts.Load();
        }

        if (!DeclaresTheTheme(theme, faults) || faults.Count > reported)
        {
            return null;
        }

        var set = content.Switching(theme, language)(faults);
        if (faults.Count > reported)
        {
            return null;
        }

        // Last of all, once nothing left can report a fault: a prepared wording is published by the frame
        // that takes this set, so one left behind by a read that was refused would arrive with a later
        // switch the modder never asked for.
        _texts.Prepare(load.Defs, faults);
        return faults.Count > reported ? null : set;
    }

    // A pack that no longer declares the theme in use is a modder's edit and not a mistake of the game's, so
    // it is a fault of the packs rather than the exception ThemeLibrary.Resolve throws for a theme nothing
    // declares. The theme's own ID names the pack it belonged to; no file can be named, because what the
    // fault is about is a def that is no longer in one.
    private bool DeclaresTheTheme(NamespacedId theme, ICollection<ContentError> faults)
    {
        foreach (var declared in _themes.Themes)
        {
            if (declared.Id == theme)
            {
                return true;
            }
        }

        faults.Add(new ContentError(
            ContentErrorKind.MissingReference,
            ContentStage.References,
            new ContentLocation(theme.Pack, string.Empty, 0, 0),
            $"'{theme}' is the theme in use and no reloaded pack declares it any more, so the look cannot be "
            + "read again. The themes there are now: "
            + $"{string.Join(", ", _themes.Themes.Select(static each => each.Id))}."));
        return false;
    }
}
