// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The stores each action of one world declared, and which action is running inside the system now running
/// (design section 4.4). While an action runs, the system that ran it has its grants taken back and the
/// action's own are granted instead, so an action is held to what it declared whether the engine's command
/// step or a system of the world ran it. An action's validation reads the world and changes nothing, so a
/// store it declared to write is granted the write only once that validation has accepted the input.
/// </summary>
internal sealed class ActionStoreAccess
{
    private const int NoAction = -1;

    // By the order the modules registered them: each action's ID, and the stores it declared.
    private readonly NamespacedId[] _ids;
    private readonly IWorldStore[][] _reads;
    private readonly IWorldStore[][] _writes;

    private int _running = NoAction;
    private bool _applying;

    private ActionStoreAccess(NamespacedId[] ids, IWorldStore[][] reads, IWorldStore[][] writes)
    {
        _ids = ids;
        _reads = reads;
        _writes = writes;
    }

    /// <summary>Whether an action is running, which is what a store's refusal is worded by.</summary>
    internal bool Running => _running != NoAction;

    /// <summary>The ID of the action now running.</summary>
    internal NamespacedId RunningId => _ids[_running];

    /// <summary>
    /// What every action in <paramref name="commands"/> declared, resolved to the world's stores.
    /// </summary>
    /// <exception cref="WorldLoadException">An action declared a store no module registered.</exception>
    internal static ActionStoreAccess Of(RegisteredCommands commands, WorldStores stores)
    {
        var ids = new NamespacedId[commands.Actions.Count];
        var reads = new IWorldStore[ids.Length][];
        var writes = new IWorldStore[ids.Length][];
        for (var i = 0; i < ids.Length; i++)
        {
            var action = commands.Actions[i];
            ids[i] = action.Id;
            reads[i] = stores.Declared("Action", action.Id, action.Module, action.Reads, "reads");
            writes[i] = stores.Declared("Action", action.Id, action.Module, action.Writes, "writes");
        }

        return new ActionStoreAccess(ids, reads, writes);
    }

    /// <summary>The ID of the action at <paramref name="action"/> in registration order.</summary>
    internal NamespacedId IdOf(int action) => _ids[action];

    /// <summary>The stores the action at <paramref name="action"/> declared to write.</summary>
    internal IWorldStore[] WritesOf(int action) => _writes[action];

    /// <summary>
    /// The action at <paramref name="action"/> starts running: what it declared is its to read, and nothing
    /// is its to write yet. With <paramref name="grants"/> false the world does not check, and only which
    /// action is running is kept.
    /// </summary>
    internal void Enter(int action, bool grants)
    {
        _running = action;
        _applying = false;
        if (!grants)
        {
            return;
        }

        Declare(_reads[action], DeclaredAccess.Read);
        Declare(_writes[action], DeclaredAccess.Read);
    }

    /// <summary>Its validation accepted the input, so its apply step may write what the action declared.</summary>
    internal void Applying(bool grants)
    {
        _applying = true;
        if (grants)
        {
            Declare(_writes[_running], DeclaredAccess.Write);
        }
    }

    /// <summary>
    /// It has run, whatever it did. The stores it declared to write are not marked written here: the system
    /// or the step that declared them marks them when its own run ends.
    /// </summary>
    internal void Leave(bool grants)
    {
        var action = _running;
        _running = NoAction;
        _applying = false;
        if (!grants)
        {
            return;
        }

        Declare(_reads[action], DeclaredAccess.None);
        Declare(_writes[action], DeclaredAccess.None);
    }

    /// <summary>Why the running action may not read <paramref name="store"/>.</summary>
    internal string ReadRefusal(NamespacedId store) =>
        $"Action '{RunningId}' reads store '{store}' without declaring it: an action names every store it "
        + "reads or writes when it is declared.";

    /// <summary>
    /// Why the running action may not write <paramref name="store"/>, which it is held
    /// <paramref name="declared"/> to.
    /// </summary>
    internal string WriteRefusal(NamespacedId store, DeclaredAccess declared)
    {
        if (!_applying)
        {
            return $"Validation of action '{RunningId}' writes store '{store}': an action's validation reads "
                + "the world and changes nothing, so that every machine reaches the same verdict. The write "
                + "belongs in the action's apply step.";
        }

        return declared == DeclaredAccess.Read
            ? $"Action '{RunningId}' writes store '{store}', which it declared only to read."
            : $"Action '{RunningId}' writes store '{store}' without declaring it: an action names every store "
                + "it reads or writes when it is declared.";
    }

    private static void Declare(IWorldStore[] stores, DeclaredAccess access)
    {
        foreach (var store in stores)
        {
            store.DeclaredAs(access);
        }
    }
}
