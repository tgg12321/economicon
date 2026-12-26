// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// How the table in <see cref="Verbs"/> is looked up: by name, and by the properties the verbs that print
/// their own usage line are reached through. Every one of them reads the same table, so a usage line a verb
/// prints is the entry help prints for it.
/// </summary>
internal static partial class Verbs
{
    /// <summary>Every verb's name, as the unknown-verb message and the human help list say them.</summary>
    public static string Names => string.Join(", ", All.Select(static verb => verb.Name));

    /// <summary>The verb of that name, or null where the binary has none.</summary>
    public static CommandVerb? Named(string name)
    {
        foreach (var verb in All)
        {
            if (string.Equals(verb.Name, name, StringComparison.Ordinal))
            {
                return verb;
            }
        }

        return null;
    }

    /// <summary>The verb <c>econ run</c>, whose own usage line is the table's entry for it.</summary>
    public static CommandVerb Run => Named("run")!;

    /// <summary>The verb <c>econ help</c>, whose own usage line is the table's entry for it.</summary>
    public static CommandVerb Help => Named("help")!;

    /// <summary>The verb <c>econ info</c>, which is what the binary runs when it is given no verb at all.</summary>
    public static CommandVerb Info => Named("info")!;

    /// <summary>The verb <c>econ audio</c>, whose own usage line is the table's entry for it.</summary>
    public static CommandVerb Audio => Named("audio")!;

    /// <summary>The verb <c>econ inspect</c>, whose own usage line is the table's entry for it.</summary>
    public static CommandVerb Inspect => Named("inspect")!;

    /// <summary>The verb <c>econ diff</c>, whose own usage line is the table's entry for it.</summary>
    public static CommandVerb Diff => Named("diff")!;

    /// <summary>The verb <c>econ bisect</c>, whose own usage line is the table's entry for it.</summary>
    public static CommandVerb Bisect => Named("bisect")!;

    /// <summary>The verb <c>econ diag</c>, whose own usage line is the table's entry for it.</summary>
    public static CommandVerb Diag => Named("diag")!;

    /// <summary>The verb <c>econ replay</c>, whose own usage line is the table's entry for it.</summary>
    public static CommandVerb Replay => Named("replay")!;

    /// <summary>The verb <c>econ serve</c>, whose own usage line is the table's entry for it.</summary>
    public static CommandVerb Serve => Named("serve")!;

    /// <summary>The verb <c>econ call</c>, whose own usage line is the table's entry for it.</summary>
    public static CommandVerb Call => Named("call")!;

    /// <summary>The verb <c>econ compare-pictures</c>, whose own usage line is the table's entry for it.</summary>
    public static CommandVerb ComparePictures => Named("compare-pictures")!;

    /// <summary>The verb <c>econ sweep</c>, whose own usage line is the table's entry for it.</summary>
    public static CommandVerb Sweep => Named("sweep")!;

    /// <summary>The verb <c>econ report</c>, whose own usage line is the table's entry for it.</summary>
    public static CommandVerb Report => Named("report")!;

    /// <summary>The verb <c>econ settings</c>, whose own usage line is the table's entry for it.</summary>
    public static CommandVerb Settings => Named("settings")!;

    /// <summary>The verb <c>econ new-game</c>, whose own usage line is the table's entry for it.</summary>
    public static CommandVerb NewGame => Named("new-game")!;
}
