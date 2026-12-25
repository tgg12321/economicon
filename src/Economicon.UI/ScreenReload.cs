// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.ExceptionServices;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// Builds an open screen again out of a layout file that was saved while it was open, so an edit a modder
/// makes to a widget shows in the screen they are looking at without restarting the game
/// (work/m5-mod-dev-mode/goal.md, <i>Done when</i>). The widgets are built off the frame thread, into a tree
/// of their own, and one frame binds that tree and hands it over as the tree to draw from then on, with the
/// focus, the scroll positions and the typed lines of the widgets the edit left alone put back into it.
/// </summary>
/// <remarks>
/// <para>
/// It builds nothing of its own accord. A game calls <see cref="Begin"/> on the frame a reload of the look and
/// the wording went into use (<c>PresentationSwitch.Advance</c> answering true), which is the frame from which
/// the library holds the layout that read published, and calls <see cref="PutOnViewWhatWasBuilt"/> on every
/// frame after it. A read that reported a fault publishes nothing and never reaches that frame, so a layout
/// with a mistake in it leaves the screen exactly as it was.
/// </para>
/// <para>
/// The tree a frame draws is the caller's to hold: <see cref="PutOnViewWhatWasBuilt"/> answers the new one and
/// whoever drew the old one draws that from then on. The old tree is left as it was, so a frame that was half
/// way through drawing it is not reading a tree being emptied.
/// </para>
/// </remarks>
public sealed class ScreenReload
{
    private readonly ScreenLibrary _screens;
    private readonly NamespacedId _screen;
    private readonly Action<Action> _inTheBackground;

    private BuiltScreen? _built;
    private ExceptionDispatchInfo? _failure;
    private int _building;
    private int _reloads;

    /// <summary>
    /// A reload of <paramref name="screen"/>, built again out of whatever <paramref name="screens"/> last
    /// published.
    /// </summary>
    /// <param name="screens">The library the layout files are read into, and read into again.</param>
    /// <param name="screen">The <c>pack:name</c> of the screen being built again.</param>
    /// <param name="inTheBackground">
    /// How the build is run off the frame thread, or null for a thread of the pool. A test hands in a thread
    /// it can wait for.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="screens"/> is null.</exception>
    public ScreenReload(ScreenLibrary screens, NamespacedId screen, Action<Action>? inTheBackground = null)
    {
        ArgumentNullException.ThrowIfNull(screens);
        _screens = screens;
        _screen = screen;
        _inTheBackground = inTheBackground ?? (work => _ = Task.Run(work));
    }

    /// <summary>How many trees built again have gone on view, which is what a game shows beside its counts.</summary>
    public int Reloads => Volatile.Read(ref _reloads);

    /// <summary>Whether a build is under way, so that a frame starts no second one.</summary>
    public bool IsBuilding => Volatile.Read(ref _building) != 0;

    /// <summary>
    /// Whether a tree built again is waiting for a frame to bind it. A game asks this before it makes the
    /// bindings that frame will bind through, because making them costs the heap and a frame with nothing
    /// waiting pays nothing.
    /// </summary>
    public bool IsWaitingToGoOnView => Volatile.Read(ref _built) is not null;

    /// <summary>
    /// Takes what the widgets of <paramref name="showing"/> are keeping and starts building the screen again
    /// off the frame thread, and answers whether it started one. The frame thread calls this on the frame a
    /// read of the packs went into use. Nothing is started while a build is under way, or when the last read
    /// published no screen of this ID - a layout that renamed or removed the open screen leaves it on view.
    /// </summary>
    /// <param name="showing">The tree the frames are drawing, read on this thread and left as it is.</param>
    /// <param name="face">The font the screen's text is measured and drawn in.</param>
    /// <param name="pixelSize">That font's size, in logical pixels.</param>
    /// <exception cref="ArgumentNullException"><paramref name="showing"/> or <paramref name="face"/> is null.</exception>
    public bool Begin(WidgetTree showing, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(showing);
        ArgumentNullException.ThrowIfNull(face);
        if (IsBuilding || IsWaitingToGoOnView || !PublishesTheScreen())
        {
            return false;
        }

        var kept = KeptWidgets.Of(showing);
        var tree = new WidgetTree(_screens.Kinds);
        Volatile.Write(ref _building, 1);
        _inTheBackground(() => BuildItAgain(tree, kept, face, pixelSize));
        return true;
    }

    /// <summary>
    /// Binds the tree the build left waiting and answers it, on the frame thread, or null while there is none
    /// to put on view. Allocates nothing on a frame with nothing waiting, so a game may call it every frame.
    /// </summary>
    /// <param name="bindings">
    /// What the screen's widgets are bound through, over a <see cref="BoundValues{TView}"/> of its own, or
    /// null for a screen that names no view model. Read only on the frame something is put on view.
    /// </param>
    /// <exception cref="ArgumentException">The bindings are of another view model than the screen names.</exception>
    public WidgetTree? PutOnViewWhatWasBuilt(ScreenBindings? bindings = null)
    {
        ThrowWhatTheBuildThrew();
        var built = Volatile.Read(ref _built);
        if (built is null)
        {
            return null;
        }

        Volatile.Write(ref _built, null);
        built.Bind(bindings);
        Volatile.Write(ref _reloads, Reloads + 1);
        return built.Tree;
    }

    // Whether the last read left a screen of this ID to build. A layout that renamed or removed it is a
    // modder's edit, not a mistake of the game's, so the screen on view stays on view and the build that
    // ScreenLibrary.Build would refuse by name is never started.
    private bool PublishesTheScreen()
    {
        foreach (var published in _screens.Screens)
        {
            if (published.Id == _screen)
            {
                return true;
            }
        }

        return false;
    }

    private void BuildItAgain(WidgetTree tree, KeptWidgets kept, IFontFace face, int pixelSize)
    {
        try
        {
            Volatile.Write(ref _built, _screens.BuildAgain(tree, _screen, face, pixelSize, kept));
        }
        catch (Exception problem)
        {
            // The top of a thread of our own: left unhandled here it would close the game with nothing to
            // read, so it is carried to the frame thread and thrown again out of PutOnViewWhatWasBuilt.
            Volatile.Write(ref _failure, ExceptionDispatchInfo.Capture(problem));
        }
        finally
        {
            Volatile.Write(ref _building, 0);
        }
    }

    // What the build threw, on the thread that asked for it, as a switch's own load is rethrown
    // (PresentationSwitch.Advance). Thrown once and then forgotten, so one bad build does not throw out of
    // every frame from here on.
    private void ThrowWhatTheBuildThrew()
    {
        var failure = Volatile.Read(ref _failure);
        if (failure is null)
        {
            return;
        }

        Volatile.Write(ref _failure, null);
        failure.Throw();
    }
}
