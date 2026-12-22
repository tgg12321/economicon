// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using Economicon.UI;

namespace SampleScene.Presentation;

/// <summary>
/// What the packs give the scene to draw with: the material defs its ground is drawn with, the supply its
/// glyphs are rasterized through, and the number and face of the font a pack ships. All of it is read off
/// the frame thread and handed over, because reading packs and font files is heavy one-off work and never
/// belongs on the thread that draws (design section 4.2). What any of it looks like is the pack's business.
/// </summary>
/// <param name="Materials">The material defs a load bound, prepared on the view's first frame.</param>
/// <param name="Glyphs">The glyph supply the scene's text is rasterized and placed through.</param>
/// <param name="Font">The number <see cref="SceneView.TickFont"/> was registered under.</param>
/// <param name="Face">The face of that font, which the layout measures the text with.</param>
public sealed record SceneLook(PackMaterials Materials, GlyphSupply Glyphs, int Font, IFontFace Face);
