// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>How far a <see cref="PresentationSwitch"/> has got.</summary>
public enum SwitchState
{
    /// <summary>No switch is under way: what is in use is what the last one left there.</summary>
    Settled,

    /// <summary>The new look and wording are being loaded and checked, off the frame thread.</summary>
    Loading,

    /// <summary>The glyphs the new set needs are being warmed, a bounded share of them per frame.</summary>
    Warming,

    /// <summary>The last switch's load reported a fault or threw, so it changed nothing.</summary>
    Refused,
}
