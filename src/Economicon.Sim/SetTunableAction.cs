// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// The engine's own action behind <see cref="Tunables.CommandType"/>: the one thing that writes a world's
/// tunables store. Its validation runs where every action's does, when the command applies, so a set is
/// judged against the tunable as the tick's earlier commands left it.
/// </summary>
internal sealed class SetTunableAction(WorldTunables tunables) : IAction<SetTunable>
{
    public ActionVerdict Validate(in SystemContext context, in SetTunable input) => tunables.VerdictOn(in input);

    public void Apply(in SystemContext context, in SetTunable input) => tunables.Apply(in input);
}
