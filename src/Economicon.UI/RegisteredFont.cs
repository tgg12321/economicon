// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>What a <see cref="FontLibrary"/> can say about one font it was given.</summary>
/// <param name="Id">The <c>pack:name</c> the font was registered under.</param>
/// <param name="State">How far it has got towards being a font the engine can draw with.</param>
/// <param name="MicrosecondsToLoad">
/// How long reading its file into a face took, 0 for a font not read yet.
/// </param>
/// <param name="File">
/// The pack file it was read from, or null where the caller handed its bytes over itself.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct RegisteredFont(
    NamespacedId Id, FontState State, long MicrosecondsToLoad, PackFile? File);
