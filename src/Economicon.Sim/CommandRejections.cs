// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// The reasons the engine itself rejects a command for, as the IDs they are reported under. A command from a
/// peer, an old command log or a mod is untrusted input: whatever is wrong with it, the tick it targets
/// rejects it and goes on (design section 4.7), and these are the reasons that are nobody's action's.
/// </summary>
public static class CommandRejections
{
    /// <summary>No module of this world registered a command type under the command's type ID.</summary>
    public const string NoSuchCommandType = "engine:no-such-command-type";

    /// <summary>The command type's reader did not find its action's input in the command's payload bytes.</summary>
    public const string UnreadablePayload = "engine:unreadable-payload";
}
