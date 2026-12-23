// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// The ways a world may be started over: one row each, holding how many times the player has taken it and
/// which tick the last run he took it on ended. The bonus a restart leaves behind is the content's own,
/// compiled at load, and is laid once for every time it was taken, so each run after a restart is built on
/// everything the ones before it earned.
/// </summary>
internal sealed class Restarts
{
    /// <summary>The tick a restart nobody has taken last ended a run on: no tick at all.</summary>
    internal const long NoTick = -1;

    private readonly TableStore _taken;
    private readonly long[] _threshold;
    private readonly LaidEffects _effects;

    /// <summary>Reads every restart the content holds and the bonus each of them carries.</summary>
    /// <param name="builder">The world being built, whose defs and compiled rules the restarts come from.</param>
    /// <param name="taken">The store holding how often each restart was taken, one row per restart.</param>
    /// <param name="targets">Each rule value the game binds that a restart may change, and how many rows it has.</param>
    /// <exception cref="ArgumentException">
    /// A restart changes a value this game does not bind to a store of its own. The message names the restart
    /// and the value.
    /// </exception>
    internal Restarts(ModuleBuilder builder, TableStore taken, (string Value, int Rows)[] targets)
    {
        _taken = taken;
        var defs = builder.Defs.AllOf<RestartDef>();
        _threshold = new long[defs.Length];
        var rowOfDef = new Dictionary<NamespacedId, int>(defs.Length);
        for (var row = 0; row < defs.Length; row++)
        {
            _threshold[row] = defs[row].Def.Threshold;
            rowOfDef[defs[row].Id] = row;
        }

        _effects = new LaidEffects(builder, "restart", rowOfDef, targets);

        // Written while the world is built, as the market's prices and the workshops' costs are: commands are
        // applied before any system runs, so a restart on the very first tick would otherwise read a row that
        // says the run it ends already ended on tick nought.
        _taken.Write<long>(IdleModule.LastRunEndedOn).Fill(NoTick);
    }

    /// <summary>How many restarts the loaded content holds.</summary>
    internal int Count => _threshold.Length;

    /// <summary>What a run has to have earned before it may be started over on <paramref name="restart"/>.</summary>
    internal long Threshold(int restart) => _threshold[restart];

    /// <summary>
    /// Whether a run ended on <paramref name="tick"/>. The workshops of a run that has just been cleared away
    /// are only taken out of the world at the end of the tick the player started over on, so nothing may work
    /// them on that tick.
    /// </summary>
    internal bool EndedARunOn(long tick)
    {
        var ended = _taken.Read<long>(IdleModule.LastRunEndedOn);
        for (var restart = 0; restart < ended.Length; restart++)
        {
            if (ended[restart] == tick)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Records that the player has started over on <paramref name="restart"/>, for good.</summary>
    internal void Take(in SystemContext context, int restart)
    {
        var times = _taken.Write<long>(IdleModule.TimesTaken);
        times[restart] = DMath.Add(times[restart], 1);
        _taken.Write<long>(IdleModule.LastRunEndedOn)[restart] = context.Tick;
    }

    /// <summary>
    /// Lays the bonus of every restart the player has taken over the game's numbers, once for each time he
    /// took it, on numbers the caller has already written back to what the content says they are without any
    /// bonus at all.
    /// </summary>
    internal void Apply(in SystemContext context)
    {
        var times = _taken.Read<long>(IdleModule.TimesTaken);
        foreach (ref readonly var effect in _effects.All)
        {
            if (times[effect.Carrier] > 0)
            {
                _effects.Lay(in context, in effect, times[effect.Carrier]);
            }
        }
    }
}
