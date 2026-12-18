// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// The engine's own action behind <see cref="ContentReloads.CommandType"/>: the one path a world's database
/// is replaced through, run at the start of the tick the command named like any other command.
/// </summary>
internal sealed class ReloadContentAction(WorldContent content) : IAction<ContentReload>
{
    public ActionVerdict Validate(in SystemContext context, in ContentReload input) =>
        content.VerdictOn(in input);

    public void Apply(in SystemContext context, in ContentReload input) =>
        content.Apply(context.Tick, in input);
}
