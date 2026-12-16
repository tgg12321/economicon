// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Session.Tests;

/// <summary>
/// A module with one ledger, an action that posts to it and a command type that runs the action: the
/// smallest pack a session's commands can change a world through, registered through the calls a mod uses.
/// A row keeps the amounts it was given as decimal digits, so the row reads back as the order the commands
/// applied in and two commands of one tick do not commute.
/// </summary>
internal sealed class OrdersModule(int payloadPaddingBytes = 0) : IModule
{
    /// <summary>The ID of the ledger the posting action writes.</summary>
    internal const string Ledger = "play:ledger";

    /// <summary>The ID of the posting action, and of the command type that runs it.</summary>
    internal const string Post = "play:post";

    /// <summary>Why the action refuses an amount that is not a digit of its own.</summary>
    internal const string AmountNotADigit = "play:amount-not-a-digit";

    /// <summary>Why the action refuses a row the ledger does not have.</summary>
    internal const string NoSuchRow = "play:no-such-row";

    /// <summary>How many rows the ledger has.</summary>
    internal const int Rows = 4;

    /// <summary>The ledger's one column of amounts.</summary>
    internal const int Amounts = 0;

    /// <summary>The ledger's column holding the tick each row was last posted to in.</summary>
    internal const int PostedInTick = 1;

    public NamespacedId Id => new("play:orders");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The ledger made for the world built last.</summary>
    internal TableStore? Made { get; private set; }

    /// <summary>The amounts column of the ledger made for the world built last.</summary>
    internal long[] Amount => Made!.Read<long>(Amounts).ToArray();

    /// <summary>The tick each row was last posted to in, or 0 for a row nothing posted to.</summary>
    internal long[] Ticks => Made!.Read<long>(PostedInTick).ToArray();

    public void Register(ModuleBuilder builder)
    {
        var ledger = builder.AddTableStore(new NamespacedId(Ledger), Rows, typeof(long), typeof(long));
        Made = ledger;
        var post = builder.AddAction(
            new ActionDeclaration<Order>(new NamespacedId(Post), new PostingAction(ledger))
            {
                Writes = [new NamespacedId(Ledger)],
            });
        builder.AddCommandType(new NamespacedId(Post), post, ReadOrder);
    }

    private Order ReadOrder(ref ByteReader reader)
    {
        var order = Order.Read(ref reader);
        reader.ReadRawBytes("padding", payloadPaddingBytes);
        return order;
    }

    // Posts an amount as the row's next decimal digit, so 123 is 1, then 2, then 3: a row reads back as the
    // order its commands applied in, which is what proves the order a turn's commands reach the world in.
    private sealed class PostingAction(TableStore ledger) : IAction<Order>
    {
        private const int DigitBase = 10;

        // A row keeps its latest twelve digits, so a run of any length never overflows it.
        private const long DigitsKept = 1_000_000_000_000;

        // Read once, as a module reads every ID it names: a rejection on the tick path builds no text.
        private readonly ActionVerdict _notADigit =
            ActionVerdict.RejectedBecause(new NamespacedId(AmountNotADigit));

        private readonly ActionVerdict _noSuchRow = ActionVerdict.RejectedBecause(new NamespacedId(NoSuchRow));

        // The row and the amount come from a payload a peer wrote, so they are checked here: an action that
        // took the row as given would reach past its store's rows for whatever number the bytes held.
        public ActionVerdict Validate(in SystemContext context, in Order input) =>
            (uint)input.Row >= Rows ? _noSuchRow
                : input.Amount is > 0 and < DigitBase ? ActionVerdict.Accepted : _notADigit;

        public void Apply(in SystemContext context, in Order input)
        {
            ledger.Write<long>(Amounts)[input.Row] =
                ((ledger.Read<long>(Amounts)[input.Row] * DigitBase) + input.Amount) % DigitsKept;
            ledger.Write<long>(PostedInTick)[input.Row] = context.Tick;
        }
    }
}
