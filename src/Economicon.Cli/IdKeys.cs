// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The trail's ID-key section: the 64-bit key each of a fixed list of IDs hashes to. A string hash is a known
/// way for two platforms to drift, and these keys are the other half of every random draw - a stream is keyed
/// by the system that draws from it - so a key that moved on one machine would move every draw on it
/// (goal.md, *Decisions already made*). The list is short and fixed, so every ID gets a line of its own
/// rather than a sample.
/// </summary>
public static class IdKeys
{
    /// <summary>
    /// The list <c>RandomFingerprintTests</c> folds, with the trail's own ID where that list names a mod's
    /// system, since no engine file names a mod: the names the engine gives parts, two names a character
    /// apart, a pack and a name of one character, every character class the rule allows, and both ways to
    /// reach the 128-character limit.
    /// </summary>
    private static readonly string[] Ids =
    [
        "a:b",
        "engine:entity-ids",
        "engine:rng-draws",
        "engine:tick",
        "engine:tock",
        "economicon:diag-load",
        "diag:system0.series0",
        "diag:system9.series9",
        "my_pack-2.0:some.name_1-x",
        "engine:hash-trail",
        "0:0",
        new string('z', 64) + ":" + new string('z', 63),
        "pack:" + new string('a', 123),
    ];

    /// <summary>Writes a line per ID and one fold line over all of them.</summary>
    public static void WriteTo(HashTrail trail)
    {
        ArgumentNullException.ThrowIfNull(trail);

        var fold = TrailFingerprint.OffsetBasis;
        foreach (var text in Ids)
        {
            var key = new NamespacedId(text).Key;
            fold = TrailFingerprint.Folded(fold, key);
            trail.Line("key", text, "ok", TrailRow.Hex(key));
        }

        trail.Line("key", "fold", Ids.Length.ToString(CultureInfo.InvariantCulture), TrailRow.Hex(fold));
    }
}
