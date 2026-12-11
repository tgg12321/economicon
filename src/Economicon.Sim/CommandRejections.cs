// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// The reasons the engine itself rejects a command for, as the IDs they are reported under. A command from a
/// peer, an old command log or a mod is untrusted input: whatever is wrong with it, the tick it targets
/// rejects it and goes on (design section 4.7), and these are the reasons that are nobody's action's.
/// </summary>
public static class CommandRejections
{
    /// <summary>
    /// The sim event type every rejected command is published as, which the engine registers for every world
    /// and marks outbound: a pack reads it with this ID and the payload <see cref="CommandRejected"/>, and so
    /// does the host when the tick closes.
    /// </summary>
    public const string EventType = "engine:command-rejected";

    /// <summary>No module of this world registered a command type under the command's type ID.</summary>
    public const string NoSuchCommandType = "engine:no-such-command-type";

    /// <summary>The command type's reader did not find its action's input in the command's payload bytes.</summary>
    public const string UnreadablePayload = "engine:unreadable-payload";

    /// <summary>
    /// The entity the command's payload names is not alive: it was never spawned, it was removed, or its
    /// slot has been handed out again since (design section 4.3).
    /// </summary>
    public const string NoSuchEntity = "engine:no-such-entity";
}
