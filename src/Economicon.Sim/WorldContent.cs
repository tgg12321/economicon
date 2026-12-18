// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The content one world is running on: the database its systems read this tick, the candidate its host has
/// staged for a reload, and what the last reload it applied put in use. The database is only ever replaced,
/// never changed, so the worlds sharing the one a reload leaves behind keep reading the same def objects.
/// </summary>
internal sealed class WorldContent(DefDatabase loaded)
{
    private readonly ActionVerdict _noCandidate =
        ActionVerdict.RejectedBecause(new NamespacedId(ContentReloads.NoCandidate));

    // What the host staged and has not had applied yet, and the command that would apply it. None staged
    // means no reload can be applied: a replay of a recorded reload finds nothing here (T7's refusal).
    private DefDatabase? _staged;
    private ContentReload _stagedBy;

    // How many stagings this world has had, which numbers them: a candidate superseded by a newer one keeps
    // its number, so the command it was given out with no longer matches what is staged.
    private long _stagings;

    /// <summary>The database the systems of the tick being run read.</summary>
    internal DefDatabase Defs { get; private set; } = loaded;

    /// <summary>How many reloads this world has applied.</summary>
    internal long Reloads { get; private set; }

    /// <summary>The last reload applied, or none when the world is still on the content it was built from.</summary>
    internal AppliedReload? LastReload { get; private set; }

    /// <summary>
    /// Registers the engine's reload action and the command type that runs it in
    /// <paramref name="commands"/>, in every world, so a module that names
    /// <see cref="ContentReloads.CommandType"/> fails the world's load as any second registration does. It
    /// declares no store: what a reload changes is which content the world reads, not any of its state.
    /// </summary>
    internal void AddToTheWorldBeingBuilt(RegisteredCommands commands)
    {
        var id = new NamespacedId(ContentReloads.CommandType);
        var module = new NamespacedId(ContentReloads.Module);
        var index = commands.Actions.Count;
        commands.Actions.Add(new CommandRegistration(id, module));
        var action = new WorldAction<ContentReload>(id, index, new ReloadContentAction(this));
        commands.Types.Add(new CommandType<ContentReload>(id, module, action, ReadReload, target: null, commands));
    }

    /// <summary>
    /// Holds <paramref name="defs"/> as the candidate the next reload command applies, in place of whatever
    /// was staged before, and gives back the command that applies it.
    /// </summary>
    internal ContentReload Stage(DefDatabase defs, ulong fingerprint)
    {
        _staged = defs;
        _stagedBy = new ContentReload(++_stagings, fingerprint);
        return _stagedBy;
    }

    /// <summary>
    /// Whether the reload names the candidate this world has staged. Both halves are compared: the number
    /// says it is the staging still held, and the fingerprint says the content is the one the host meant,
    /// so a command for another world's candidate cannot swap this world's database.
    /// </summary>
    internal ActionVerdict VerdictOn(in ContentReload reload) =>
        _staged is not null && reload == _stagedBy ? ActionVerdict.Accepted : _noCandidate;

    /// <summary>
    /// Puts the staged candidate in use, at the start of <paramref name="tick"/>. The staging is let go of
    /// with it: a reload applies once, and the candidate is not held alive past the swap.
    /// </summary>
    internal void Apply(long tick, in ContentReload reload)
    {
        Defs = _staged!;
        _staged = null;
        Reloads++;
        LastReload = new AppliedReload(tick, reload.Number, reload.Fingerprint);
    }

    // The payload reader of the engine's own command type, as a method of this world's content rather than a
    // static one, for the reason WorldTunables.ReadSet gives: a simulation assembly holds no static state a
    // world could reach (the determinism rule).
    private ContentReload ReadReload(ref ByteReader reader) => ContentReload.Read(ref reader);
}
