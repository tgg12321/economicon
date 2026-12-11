// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// A font face's vertical metrics at one pixel size, in whole pixels. <paramref name="Ascent"/> and
/// <paramref name="Descent"/> are both distances from the baseline, so one line of text is
/// <c>Ascent + Descent + LineGap</c> pixels tall.
/// </summary>
/// <param name="Ascent">How far above the baseline the face reaches.</param>
/// <param name="Descent">How far below the baseline the face reaches.</param>
/// <param name="LineGap">The space the face asks for between one line's descent and the next line's ascent.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct FontMetrics(int Ascent, int Descent, int LineGap);
