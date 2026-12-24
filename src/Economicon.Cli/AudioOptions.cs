// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ audio</c> was told: the packs whose sounds and buses to load, the sounds to start playing,
/// how many voices the mixer has, which refusal the page of them starts at and how many it holds, and
/// whether to answer in JSON instead of as text.
/// </summary>
internal sealed class AudioOptions
{
    /// <summary>How many refusals the page holds when the command line names no limit.</summary>
    public const int DefaultLimit = 50;

    /// <summary>Where each pack lies, in the order they were named, which is their load order.</summary>
    public ImmutableArray<string> Sources { get; private set; } = [];

    /// <summary>The sounds to play, in the order named; a sound named twice plays twice.</summary>
    public ImmutableArray<NamespacedId> Play { get; private set; } = [];

    /// <summary>
    /// How many sounds the mixer plays at once, or null for the one a game ships with: naming a smaller
    /// number is how a run is made to turn a voice away so an agent can read the refusal.
    /// </summary>
    public int? Voices { get; private set; }

    /// <summary>Which refusal of the run the page of them starts at.</summary>
    public int From { get; private set; }

    /// <summary>How many refusals the page holds.</summary>
    public int Limit { get; private set; } = DefaultLimit;

    /// <summary>Whether to answer in JSON instead of as text.</summary>
    public bool AnswersInJson { get; private set; }

    /// <summary>
    /// The command line read, or null where it named something this verb does not take. A pack is named
    /// without an option, as <c>econ content</c> takes its packs.
    /// </summary>
    public static AudioOptions? Parse(string[] options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var asked = new AudioOptions();
        var at = 0;
        while (at < options.Length)
        {
            var taken = asked.Take(options.AsSpan(at));
            if (taken == 0)
            {
                return null;
            }

            at += taken;
        }

        return asked.Sources.IsEmpty ? null : asked;
    }

    private int Take(ReadOnlySpan<string> rest)
    {
        switch (rest)
        {
            case ["--json", ..]:
                AnswersInJson = true;
                return 1;
            case ["--play", var id, ..] when NamespacedId.ReasonItIsNotAnId(id) is null:
                Play = Play.Add(new NamespacedId(id));
                return 2;
            case ["--voices", var count, ..] when IsACount(count, least: 1, out var voices):
                Voices = voices;
                return 2;
            case ["--from", var count, ..] when IsACount(count, least: 0, out var from):
                From = from;
                return 2;
            case ["--limit", var count, ..] when IsACount(count, least: 1, out var limit):
                Limit = limit;
                return 2;
            case [var named, ..] when !named.StartsWith('-'):
                Sources = Sources.Add(named);
                return 1;
            default:
                return 0;
        }
    }

    private static bool IsACount(string text, int least, out int count) =>
        int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out count)
        && count >= least;
}
