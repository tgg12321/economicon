// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The action every command of the <c>turn-order</c> world runs: it writes the command's mark onto the end of
/// the world's trail, which is one number holding the latest marks as digits. Writing a digit onto the end of
/// a number does not commute, so the trail reads as the order the tick applied its commands in and two marks
/// the other way round leave another number.
/// </summary>
internal sealed class TurnOrderMarkAction(TableStore trail) : IAction<TurnOrderMark>
{
    // Read once, as a module reads every ID it names: a rejection on the tick path builds no text.
    private readonly ActionVerdict _noSuchMark =
        ActionVerdict.RejectedBecause(new NamespacedId(TurnOrderModule.NoSuchMark));

    // The mark comes from a payload a player, a peer or a scenario file wrote, so it is checked here: a mark
    // outside the digits the trail keeps would leave a number no reader could tell from a mark.
    public ActionVerdict Validate(in SystemContext context, in TurnOrderMark input) =>
        input.Mark is >= TurnOrderModule.LowestMark and <= TurnOrderModule.HighestMark
            ? ActionVerdict.Accepted
            : _noSuchMark;

    public void Apply(in SystemContext context, in TurnOrderMark input)
    {
        var marks = trail.Write<long>(TurnOrderModule.TrailColumn);
        marks[0] = ((marks[0] * TurnOrderModule.TrailDigitValues) + input.Mark) % TurnOrderModule.TrailBound;
        var applied = trail.Write<long>(TurnOrderModule.AppliedColumn);
        applied[0]++;
    }
}
