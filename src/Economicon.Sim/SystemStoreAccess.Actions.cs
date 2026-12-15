// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;

namespace Economicon.Sim;

/// <summary>
/// The check on an action run inside a system: what it is granted while it runs, and what the system it
/// runs inside gets back when it ends.
/// </summary>
internal sealed partial class SystemStoreAccess
{
    /// <summary>
    /// Before an action runs inside the system now running: what the action declared is granted to read and
    /// nothing is granted to write, because an action's validation reads the world and changes nothing. The
    /// stores the system declared are taken back for as long as the action runs, so the action is held to
    /// its own declarations and not to those of whoever ran it.
    /// </summary>
    /// <param name="action">The action, in the order the modules registered them.</param>
    /// <param name="caller">The context of the system running it.</param>
    /// <exception cref="InvalidOperationException">
    /// No system is running, another action of this world is already running, or the call was made from
    /// inside a chunk of a parallel call, whose actions would run in whichever order the threads ran.
    /// </exception>
    /// <exception cref="StoreAccessException">
    /// The world checks, and the system now running did not declare a store the action writes.
    /// </exception>
    internal void EnterAction(int action, in SystemContext caller)
    {
        if (_running == NoSystem)
        {
            ThrowRanWithNoSystem(action, in caller);
        }

        if (_actions.Running)
        {
            ThrowRanInsideAnAction(action, in caller);
        }

        if (caller.Jobs.RunsAChunkOnThisThread())
        {
            ThrowRanInAChunk(action, in caller);
        }

        if (Checks)
        {
            RefuseAWriteTheSystemDidNotDeclare(action);
            Declare(_reads[_running], DeclaredAccess.None);
            Declare(_writes[_running], DeclaredAccess.None);
        }

        _actions.Enter(action, Checks);
    }

    /// <summary>
    /// The running action's validation accepted its input, so its apply step may write what the action
    /// declared to write.
    /// </summary>
    internal void ApplyingAction() => _actions.Applying(Checks);

    /// <summary>
    /// After the running action ran, whatever it did: the system it ran inside has its own declarations
    /// back. The action's writes are not marked written here; the system or the step that declared them
    /// marks them when its own run ends.
    /// </summary>
    internal void LeaveAction()
    {
        _actions.Leave(Checks);
        if (!Checks)
        {
            return;
        }

        Declare(_reads[_running], DeclaredAccess.Read);

        // After the reads, as the system's own grant does.
        Declare(_writes[_running], DeclaredAccess.Write);
    }

    // A system reaches as far as the actions it runs, so it declares their writes as its own: without that,
    // the schedule could run it beside a system that reads the store the action writes.
    private void RefuseAWriteTheSystemDidNotDeclare(int action)
    {
        foreach (var store in _actions.WritesOf(action))
        {
            if (Array.IndexOf(_writes[_running], store) < 0)
            {
                throw new StoreAccessException(
                    $"System '{_schedule.IdAt(_running)}' runs action '{_actions.IdOf(action)}', which writes "
                    + $"store '{store.Id}', without declaring that write: a system names every store it reads "
                    + "or writes, the stores of the actions it runs among them.");
            }
        }
    }

    [DoesNotReturn]
    private void ThrowRanWithNoSystem(int action, in SystemContext caller) =>
        throw new InvalidOperationException(
            FormattableString.Invariant(
                $"Action '{_actions.IdOf(action)}' cannot run in tick {caller.Tick}: no system is running. An action changes a world inside the run of a system that declared its writes, and a host between two ticks submits a command instead."));

    [DoesNotReturn]
    private void ThrowRanInsideAnAction(int action, in SystemContext caller) =>
        throw new InvalidOperationException(
            FormattableString.Invariant(
                $"Action '{_actions.IdOf(action)}' cannot run in tick {caller.Tick}: action '{_actions.RunningId}' is already running, and each action is held to the stores it declared. A system runs the actions it needs one after another."));

    [DoesNotReturn]
    private void ThrowRanInAChunk(int action, in SystemContext caller) =>
        throw new InvalidOperationException(
            FormattableString.Invariant(
                $"System '{caller.System}' cannot run action '{_actions.IdOf(action)}' from inside a chunk in tick {caller.Tick}: chunks run on several threads in no fixed order, so what the actions changed would differ from run to run. Run an action on the system's own thread, before or after its parallel call."));
}
