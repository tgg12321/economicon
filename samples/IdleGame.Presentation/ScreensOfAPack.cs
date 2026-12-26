// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.UI;

namespace IdleGame.Presentation;

/// <summary>
/// The screens one loaded pack brought, as the game's own screens see them: the view model that pack
/// registered, and new bindings of it for each opening of one of its screens. A game knows nothing of the
/// pack's own types - it opens the screen its layout file declared and hands the widgets these bindings, the
/// way it hands its own screens its own (<see cref="GameScreens.Show"/>).
/// </summary>
/// <param name="View">
/// The <c>pack:name</c> of the view model the pack registered, which is what its screens' layout files name
/// and how a screen is matched to the bindings it is opened with.
/// </param>
/// <param name="Bindings">
/// New bindings of that view model, made afresh for every opening: a screen's widgets are new widgets each
/// time it opens, and bindings of the widgets of a screen that has been closed would write into nothing.
/// </param>
public sealed record ScreensOfAPack(NamespacedId View, Func<ScreenBindings> Bindings);
