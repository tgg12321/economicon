// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.Sim;

internal sealed partial class WorldTunables
{
    // What a row of the engine's inspector view can take: the three numbers at their longest, the words
    // between them (" of ", " to ") and the type in brackets.
    private const int MostCharactersATunableRowHolds = (3 * Fixed64.LongestText) + 8 + 2 + 16;

    // Every tunable of the world, in the row order the store holds them in: its ID, what it is set to and
    // the range it was registered with, each printed in the tunable's own type. The values are read off the
    // store, so what the view says is what the world is running with.
    private void WriteTheTunables(InspectorRows into)
    {
        Span<char> value = stackalloc char[MostCharactersATunableRowHolds];
        for (var row = 0; row < _inRowOrder.Length; row++)
        {
            var setting = SettingAt(row);
            var written = Printed(setting, value);
            into.Add(setting.Id.ToString(), value[..written]);
        }
    }

    // "7 of 1 to 99 (whole-number)": what it is set to, the range a set must stay inside, and which of the
    // two types those numbers are read as, since a Fixed64 tunable's are raw values.
    private static int Printed(TunableSetting setting, Span<char> into)
    {
        var at = 0;
        at += WrittenInto(into[at..], setting.Type, setting.Value);
        " of ".CopyTo(into[at..]);
        at += 4;
        at += WrittenInto(into[at..], setting.Type, setting.Minimum);
        " to ".CopyTo(into[at..]);
        at += 4;
        at += WrittenInto(into[at..], setting.Type, setting.Maximum);
        into[at++] = ' ';
        into[at++] = '(';
        var type = Plainly(setting.Type);
        type.CopyTo(into[at..]);
        at += type.Length;
        into[at++] = ')';

        return at;
    }

    private static int WrittenInto(Span<char> into, TunableValueType type, long bits)
    {
        if (type == TunableValueType.Whole)
        {
            _ = bits.TryFormat(into, out var digits, provider: CultureInfo.InvariantCulture);

            return digits;
        }

        _ = Fixed64.FromRaw(bits).TryFormat(into, out var written);

        return written;
    }
}
