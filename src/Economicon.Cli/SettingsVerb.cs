// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>What <c>econ settings</c> was asked to do, which the control API's methods ask for one by one.</summary>
internal enum SettingsVerb
{
    /// <summary>List every setting this binary declares, with everything each was declared with.</summary>
    List,

    /// <summary>Answer for one setting by its ID, changing nothing.</summary>
    Read,

    /// <summary>Change one setting to a value it can take, and save the player's file.</summary>
    Set,

    /// <summary>Put one setting back to the default it was declared with, and save the player's file.</summary>
    Reset,
}
