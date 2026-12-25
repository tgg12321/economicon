// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;

namespace Economicon.Cli;

/// <summary>What the <c>theme-switch</c> scene's line of text is filled from.</summary>
[ViewModel]
internal sealed partial class SwitchLoadView
{
    /// <summary>The number of the frame being drawn, so the line is read and filled again in every one.</summary>
    [Bound]
    public partial long Frame { get; set; }
}
