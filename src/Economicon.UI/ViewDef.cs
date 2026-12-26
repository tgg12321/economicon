// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// What the screens of a pack read, as that pack writes it: the values and commands of one view model, under
/// the ID its screens name it by (<see cref="ScreenDef.View"/>). A running game registers the view model
/// itself (<see cref="ViewModelTypes"/>) and that registration is what its screens are checked against; this
/// def is how a tool reading content with no game behind it checks the same bindings, so a pack of screens is
/// readable by <c>econ content validate</c> and a binding nothing holds is a fault of the pack rather than a
/// screen naming data the run knows nothing of (work/m5-layout-files/progress.md, T15).
/// </summary>
public sealed record ViewDef
{
    /// <summary>
    /// The values the view model holds, one entry a bound property, which a widget's
    /// <see cref="WidgetDef.Binding"/> and a chart series name. Left out, or empty, for a view model holding
    /// no value a widget can show.
    /// </summary>
    public IReadOnlyList<BoundValueDef>? Shows { get; init; }

    /// <summary>
    /// The names of the commands the view model gives, which a widget's <see cref="WidgetDef.Command"/>
    /// names. Left out, or empty, for a view model a click on a widget of gives nothing to.
    /// </summary>
    public IReadOnlyList<string>? Gives { get; init; }
}
