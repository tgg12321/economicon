// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Economicon.UI;

namespace SampleScene.Presentation;

/// <summary>
/// The example settings screen, built from the layout file of <c>samples/SettingsScreenPack</c>: the widgets,
/// their sizes and the options they offer are the pack's, and this is the frame step behind them - what a
/// click gives, what the field a scale is typed into is read as, and the text each setting is shown by. A
/// game ships the pack as it stands, copies it into a screen of its own, or lets a mod patch every widget of
/// it (work/window-settings/goal.md, <i>An example settings screen</i>).
/// </summary>
/// <remarks>
/// The screen is laid out at the player's own interface scale, so a scale typed into it is in force on the
/// very next frame of the screen itself, as it is in every other view of the run.
/// </remarks>
public sealed class SettingsScreen
{
    /// <summary>The widget a player types a new interface scale into, as the layout file names it.</summary>
    public const string ScaleField = "sample.settings:interface-scale-field";

    // No chart is on this screen, so no frame of it records a point: -1 is the tick before the world has
    // published once, which is what a frame drawing no publication passes.
    private const long NothingPublished = -1;

    private readonly WidgetTree _tree = new();
    private readonly SettingsScreenView _view;
    private readonly BoundValues<SettingsScreenView> _bound;
    private readonly EngineSettings _engine;
    private readonly WidgetHandle _scaleField;

    /// <summary>
    /// Opens the screen out of <paramref name="screens"/>, which must have loaded the pack that declares it.
    /// </summary>
    /// <param name="screens">The screen library the layout was loaded into.</param>
    /// <param name="settings">The run's registry, which a click on this screen sets.</param>
    /// <param name="engine">The engine's own settings over that registry, which a frame reads.</param>
    /// <param name="face">The font its text is laid out in.</param>
    /// <param name="pixelSize">The pixel size its text is laid out at.</param>
    /// <exception cref="ArgumentNullException">Any of them is null.</exception>
    /// <exception cref="ArgumentException">
    /// No screen of that ID was loaded, or the registry has no display setting for a player to pick from.
    /// </exception>
    public SettingsScreen(
        ScreenLibrary screens, PlayerSettings settings, EngineSettings engine, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(screens);
        ArgumentNullException.ThrowIfNull(engine);
        _engine = engine;
        _view = new SettingsScreenView(settings, engine);
        _bound = new BoundValues<SettingsScreenView>(_view);
        screens.Open(
            _tree,
            Screen,
            face,
            pixelSize,
            ScreenBindings.Of(
                ViewModelType.Of<SettingsScreenView>(View), _bound, text: _view.Text, gives: _view.Give));
        _scaleField = _tree.HandleOf(_tree.WidgetOf(ScaleField));
    }

    /// <summary>The <c>pack:name</c> of the screen the layout file declares.</summary>
    public static NamespacedId Screen => new("sample.settings:options");

    /// <summary>The ID the screen's layout file names its view model by, which the game registers.</summary>
    public static NamespacedId View => new("sample.settings:options-view");

    /// <summary>
    /// The screen itself, as an agent reads it and drives it: the widget tree the layout built, under the
    /// IDs the layout gave its widgets.
    /// </summary>
    public WidgetTree Tree => _tree;

    /// <summary>
    /// One frame of the screen: the scale the player typed is put into force, every setting's text is
    /// brought up to what is in force now, the widgets whose text moved are written into, and the screen is
    /// laid out at the player's own interface scale.
    /// </summary>
    /// <param name="widthInPixels">The width of the picture the screen is drawn in.</param>
    /// <param name="heightInPixels">Its height.</param>
    /// <param name="displayScale">What the display scales a logical unit by, which the player's scale multiplies.</param>
    public void NextFrame(int widthInPixels, int heightInPixels, float displayScale)
    {
        // What the player typed is taken once, when he types it: a field left holding a number must not put
        // that number back into force every frame, or a change made anywhere else while this screen is open
        // - econ settings set, the control API - would be undone by the frame after it.
        var typed = _tree.StateOf<NumberFieldWidget>(_tree.WidgetOf(_scaleField));
        if (typed.Editable.Changed && typed.Refusal == NumberRefusal.None)
        {
            typed.Editable.TakeTheChange();
            _view.ScaleTheInterface(typed.WholeNumber);
        }

        _view.ShowWhatIsInForce();
        _bound.Refresh(NothingPublished);
        _tree.LayOut(
            widthInPixels, heightInPixels, UiScale.Of(displayScale, _engine.InterfaceScalePercent));
    }

    /// <summary>
    /// Clicks the widget <paramref name="id"/> names and gives whatever command it was bound to, which is the
    /// step a game's own frame takes with what reporting the pointer answered.
    /// </summary>
    /// <param name="id">The widget to click, as the layout file named it.</param>
    /// <param name="atMilliseconds">When this frame is, on the clock the screen's frames are timed by.</param>
    /// <returns>Whether the click reached that widget, and why it did not where it did not.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
    /// <exception cref="InvalidOperationException">No frame has laid the screen out yet.</exception>
    public InputRefusal Click(string id, long atMilliseconds)
    {
        var refusal = _tree.Click(id, atMilliseconds);
        if (refusal == InputRefusal.None)
        {
            _bound.Clicked(_tree, _tree.WidgetOf(id));
        }

        return refusal;
    }
}
