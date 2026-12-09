// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What a report says about one store of a scenario that ran a world: the store's ID and the hash it had when
/// the world's latest hash tick closed, as <c>0x</c> and 16 uppercase hex digits like every hash a report
/// carries.
/// </summary>
internal sealed record StoreHashReport(string Store, string Hash)
{
    /// <summary>Every store the scenario handed over, in the order it handed them over: the trail's.</summary>
    public static List<StoreHashReport> Of(IReadOnlyList<ScenarioStoreHash> stores)
    {
        var reports = new List<StoreHashReport>(stores.Count);
        foreach (var store in stores)
        {
            reports.Add(new StoreHashReport(store.Store, Text(store.Hash)));
        }

        return reports;
    }

    /// <summary>A hash as a report writes it: the same text on every machine, whatever its culture.</summary>
    public static string Text(ulong hash) => FormattableString.Invariant($"0x{hash:X16}");
}
