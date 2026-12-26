// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.Sim;

internal sealed partial class WorldTunables
{
    // Every tunable of the world, in the row order the store holds them in: its ID, what it is set to and the
    // range it was registered with, each printed in the tunable's own type. The values are read off the
    // store, so what the view says is what the world is running with.
    private void WriteTheTunables(InspectorRows into)
    {
        for (var row = 0; row < _inRowOrder.Length; row++)
        {
            var setting = SettingAt(row);
            into.Add(setting.Id.ToString(), Printed(setting));
        }
    }

    // "7 of 1 to 99 (whole-number)": what it is set to, the range a set must stay inside, and which of the
    // two types those numbers are read as, since a Fixed64 tunable's are raw values.
    private static string Printed(TunableSetting setting) => string.Create(
        CultureInfo.InvariantCulture,
        $"{Value(setting.Type, setting.Value)} of {Value(setting.Type, setting.Minimum)} to {Value(setting.Type, setting.Maximum)} ({Plainly(setting.Type)})");

    private static string Value(TunableValueType type, long bits) => type == TunableValueType.Whole
        ? bits.ToString(CultureInfo.InvariantCulture)
        : Fixed64.FromRaw(bits).ToString();
}
