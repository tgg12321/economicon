// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// Puts the thing a stocking names in the row it names, in the first column of the stock store: an action
/// whose input carries a content reference, so what a command of it did is read back as the content it acted
/// on rather than as a number.
/// </summary>
internal sealed class StockingAction(TableStore stock, int rows) : IAction<Stocking>
{
    /// <summary>Why the action refuses a row the stock store does not have.</summary>
    internal const string NoSuchRow = "remap:no-such-row";

    private const int Column = 0;

    private readonly ActionVerdict _noSuchRow = ActionVerdict.RejectedBecause(new NamespacedId(NoSuchRow));

    // The row comes from a payload a player, a peer or a save wrote, so it is checked here: an action that
    // took it as given would reach past its store's rows for whatever number the bytes held.
    public ActionVerdict Validate(in SystemContext context, in Stocking input) =>
        (uint)input.Row >= (uint)rows ? _noSuchRow : ActionVerdict.Accepted;

    public void Apply(in SystemContext context, in Stocking input) =>
        stock.Write<ContentRef>(Column)[input.Row] = input.Good;
}
