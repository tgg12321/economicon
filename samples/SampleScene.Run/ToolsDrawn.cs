// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace SampleScene.Run;

/// <summary>
/// What one frame drew of the development tools over the scene: the boxes their widgets are drawn as and the
/// characters written into them. Nothing drawn and nothing written is a frame whose tools were closed, or a
/// release build of the program, which composes none (<c>EconomiconDevelopmentTools</c> in the project file).
/// </summary>
/// <param name="Quads">How many boxes of the tools' widgets the frame drew.</param>
/// <param name="Glyphs">How many characters of their text it drew.</param>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct ToolsDrawn(int Quads, int Glyphs);
