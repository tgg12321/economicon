// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace SampleScreenPack;

/// <summary>
/// The spread of the lines' readings on one tick: the highest any line holds and the lowest. Both move every
/// tick, because every reading does, which is what gives the screen's chart a point a publication.
/// </summary>
/// <param name="Highest">The highest reading any line holds.</param>
/// <param name="Lowest">The lowest.</param>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct ReadingRange(Fixed64 Highest, Fixed64 Lowest);
