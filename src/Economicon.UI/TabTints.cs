// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// The colours a tabs widget draws in, handed in by whoever draws it. A tabs widget invents no colour of its
/// own: a game or a mod reads these from its own content and passes them per frame.
/// </summary>
/// <param name="Strip">The fill behind the whole header strip, which the headers are drawn over.</param>
/// <param name="Header">The fill behind one header that is not the chosen one.</param>
/// <param name="ChosenHeader">The fill behind the header of the tab whose content is shown.</param>
/// <param name="Label">The colour a header's glyphs are drawn in.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct TabTints(Rgba Strip, Rgba Header, Rgba ChosenHeader, Rgba Label);
