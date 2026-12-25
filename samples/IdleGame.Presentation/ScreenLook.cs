// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;

namespace IdleGame.Presentation;

/// <summary>
/// Everything the game's screens are read, styled, worded and drawn from, read out of the packs once on the
/// thread that opened them: reading packs and font files is heavy one-off work and never belongs on the
/// thread that draws (design section 4.2).
/// </summary>
public sealed record ScreenLook
{
    /// <summary>The screens the load published, which a screen is opened out of by ID.</summary>
    public required ScreenLibrary Screens { get; init; }

    /// <summary>The wordings the load published, which a widget's text ID is read from.</summary>
    public required TextLibrary Texts { get; init; }

    /// <summary>The themes the load published, which a switch resolves a look out of.</summary>
    public required PresentationContent Content { get; init; }

    /// <summary>The switch that carries a look and a wording onto the screen without a mixed frame.</summary>
    public required PresentationSwitch Switching { get; init; }

    /// <summary>The glyphs the frames ask for, rasterized off the thread that draws.</summary>
    public required GlyphSupply Glyphs { get; init; }

    /// <summary>The font the screens' text is measured and laid out with until a theme says otherwise.</summary>
    public required IFontFace Face { get; init; }
}
