// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Platform;

/// <summary>
/// The commands a game's or a mod's bound actions give: an action ID mapped to a command type and the
/// payload one carries, submitted once for each frame the action was pressed in. The host wires the
/// submission to its session, so this is the whole of the path from a key to the sim, and nothing of the sim
/// is named on this side of it.
/// </summary>
/// <remarks>
/// Pressed, not held: a command is an order given once, so holding the key down gives no more of them
/// (goal.md of work/m4-platform-input, <c>Done when</c>). Submitting a frame's commands allocates nothing -
/// the table is built when the host maps its actions, and the payload is written into a buffer of this
/// object's own.
/// </remarks>
public sealed class ActionCommands
{
    private readonly CommandSubmission _submit;
    private readonly ByteWriter _payload;
    private Mapped[] _mapped = [];

    /// <summary>
    /// Commands submitted through <paramref name="submit"/>, each payload written into a buffer with room
    /// for <paramref name="payloadByteLimit"/> bytes, which is the limit the host's session was built with.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The limit is not positive.</exception>
    public ActionCommands(CommandSubmission submit, int payloadByteLimit)
    {
        ArgumentNullException.ThrowIfNull(submit);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(payloadByteLimit);

        _submit = submit;

        // Room from the start for the largest payload a command of this host carries, rather than growing
        // into it: a buffer a writer grows is a frame that allocates (.claude/rules/performance.md).
        _payload = new ByteWriter(payloadByteLimit, payloadByteLimit);
    }

    /// <summary>How many actions give a command.</summary>
    public int Count => _mapped.Length;

    /// <summary>
    /// Maps <paramref name="action"/> to a command of <paramref name="commandType"/> whose payload
    /// <paramref name="payload"/> writes, which a host or a mod does once, before it plays. An action no
    /// loaded binding names is mapped all the same: which key gives the command is the pack's business, and
    /// a pack that binds nothing to it simply never presses it.
    /// </summary>
    /// <exception cref="ArgumentException">That action already gives a command.</exception>
    public void Add(NamespacedId action, NamespacedId commandType, CommandPayloadWriter payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        foreach (var mapped in _mapped)
        {
            if (mapped.Action == action)
            {
                throw new ArgumentException(
                    $"The action '{action}' already gives the command '{mapped.CommandType}': an action "
                    + "gives one command.",
                    nameof(action));
            }
        }

        _mapped = [.. _mapped, new Mapped(action, commandType, payload)];
    }

    /// <summary>
    /// Submits the command mapped to <paramref name="action"/> once, now, with no key pressed: what a screen
    /// does when a button bound to that command is clicked. Allocates nothing.
    /// </summary>
    /// <exception cref="ArgumentException">No mapped action has that ID.</exception>
    public void Submit(NamespacedId action)
    {
        foreach (var mapped in _mapped)
        {
            if (mapped.Action != action)
            {
                continue;
            }

            Submit(mapped);
            return;
        }

        throw new ArgumentException(
            $"The action '{action}' gives no command: map it with Add before a screen gives it.",
            nameof(action));
    }

    /// <summary>
    /// Submits one command for every mapped action pressed in the frame <paramref name="bindings"/> last
    /// resolved, which a host does once a frame, after the pump and after resolving. Allocates nothing.
    /// </summary>
    public void SubmitWhatWasPressed(InputBindings bindings)
    {
        ArgumentNullException.ThrowIfNull(bindings);

        foreach (var mapped in _mapped)
        {
            if (!bindings.Action(mapped.Action).WasPressed)
            {
                continue;
            }

            Submit(mapped);
        }
    }

    private void Submit(Mapped mapped)
    {
        _payload.Clear();
        mapped.Payload(_payload);
        _submit(mapped.CommandType, _payload.Written);
    }

    private readonly record struct Mapped(
        NamespacedId Action, NamespacedId CommandType, CommandPayloadWriter Payload);
}
