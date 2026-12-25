// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;

namespace SampleScene.Run;

/// <summary>
/// The libraries this run draws the engine's own interface out of, which travel together because one read of
/// the packs fills them and one reload fills them again (<see cref="PresentationReloadOverTheScene"/>).
/// </summary>
/// <param name="Screens">The screens and widgets the packs declare, built into a tree when one is opened.</param>
/// <param name="Themes">The themes and styles those screens are drawn in.</param>
/// <param name="Texts">
/// The languages and wordings they are written in, or null for a run that reads none: a run that is not in
/// mod-development mode draws no screen of the engine's own and has no wording to read.
/// </param>
internal sealed record SceneInterface(ScreenLibrary Screens, ThemeLibrary Themes, TextLibrary? Texts);
