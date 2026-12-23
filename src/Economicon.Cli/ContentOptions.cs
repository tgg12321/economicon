// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>One <c>econ content</c> command line, once it has been read and found to be one.</summary>
internal sealed record ContentOptions
{
    /// <summary>How much of a list one page holds where the command line asks for no other size.</summary>
    public const int DefaultLimit = 50;

    /// <summary>What to do: list a pack set, or answer for one path over it.</summary>
    public required ContentVerb Verb { get; init; }

    /// <summary>Where each pack is: a folder or a zip archive.</summary>
    public required ImmutableArray<string> Sources { get; init; }

    public required bool Json { get; init; }

    /// <summary>The running game's version, or null when none was given.</summary>
    public required PackVersion? Game { get; init; }

    /// <summary>The order the player chose, as pack IDs, or empty for the ID tie-break.</summary>
    public required ImmutableArray<string> PlayerOrder { get; init; }

    public required int Limit { get; init; }

    public required int Skipped { get; init; }

    /// <summary>The path to answer for, for <see cref="ContentVerb.File"/>.</summary>
    public required string Path { get; init; }

    /// <summary>The def to print, for <see cref="ContentVerb.Def"/>, and null for every other verb.</summary>
    public required NamespacedId? Id { get; init; }

    /// <summary>The folder to write under, for <see cref="ContentVerb.Write"/>, and empty for the rest.</summary>
    public required string Out { get; init; }

    /// <summary>
    /// The folder <see cref="ContentVerb.Schema"/> writes the schemas into. Empty for every other verb,
    /// which read packs rather than writing files.
    /// </summary>
    public required string Folder { get; init; }

    /// <summary>
    /// The command line, or null when it is not one. Nothing is read from disk until it holds up, so a usage
    /// error is reported as one even where no pack could have been read.
    /// </summary>
    public static ContentOptions? Parse(string[] options)
    {
        if (options.Length == 0 || VerbOf(options[0]) is not { } verb)
        {
            return null;
        }

        var draft = new Draft(verb);
        var at = 1;
        while (at < options.Length)
        {
            if (!draft.Read(options, ref at))
            {
                return null;
            }
        }

        return draft.Whole();
    }

    private static ContentVerb? VerbOf(string verb) => verb switch
    {
        "validate" => ContentVerb.Validate,
        "fingerprint" => ContentVerb.Validate,
        "file" => ContentVerb.File,
        "code" => ContentVerb.Code,
        "rules" => ContentVerb.Rules,
        "def" => ContentVerb.Def,
        "ids" => ContentVerb.Ids,
        "schema" => ContentVerb.Schema,
        "write" => ContentVerb.Write,
        _ => null,
    };

    /// <summary>
    /// A command line as far as it has been read. An option that is not one, or a value that is not the kind
    /// of thing the option takes, stops the reading rather than being passed over.
    /// </summary>
    private sealed class Draft(ContentVerb verb)
    {
        private readonly ImmutableArray<string>.Builder _sources = ImmutableArray.CreateBuilder<string>();

        private ImmutableArray<string> _playerOrder = [];
        private PackVersion? _game;
        private bool _json;
        private int _limit = DefaultLimit;
        private int _skipped;
        private string _path = string.Empty;
        private NamespacedId? _id;
        private string _out = string.Empty;

        /// <summary>Reads the option or the pack at <paramref name="at"/> and moves past it.</summary>
        public bool Read(string[] options, ref int at)
        {
            var option = options[at];
            if (!option.StartsWith("--", StringComparison.Ordinal))
            {
                _sources.Add(option);
                at++;
                return true;
            }

            if (string.Equals(option, "--json", StringComparison.Ordinal))
            {
                _json = true;
                at++;
                return true;
            }

            if (at + 1 >= options.Length)
            {
                return false;
            }

            var value = options[at + 1];
            at += 2;
            return Set(option, value);
        }

        /// <summary>The whole command line, or null when what was read is not one.</summary>
        public ContentOptions? Whole()
        {
            // schema reads no pack: the one word after its name is the folder it writes into, so none, two,
            // or a folder of no name at all is not a command line.
            if (verb == ContentVerb.Schema)
            {
                return _sources is [{ Length: > 0 } folder] ? Read(sources: [], folder) : null;
            }

            return _sources.Count == 0
                || (verb == ContentVerb.File && _path.Length == 0)
                || (verb == ContentVerb.Def && _id is null)
                || (verb == ContentVerb.Write && _out.Length == 0)
                ? null
                : Read(_sources.DrainToImmutable(), folder: string.Empty);
        }

        private ContentOptions Read(ImmutableArray<string> sources, string folder) => new()
        {
            Verb = verb,
            Sources = sources,
            Json = _json,
            Game = _game,
            PlayerOrder = _playerOrder,
            Limit = _limit,
            Skipped = _skipped,
            Path = _path,
            Id = _id,
            Out = _out,
            Folder = folder,
        };

        private bool Set(string option, string value) => option switch
        {
            "--game" => SetGame(value),
            "--player-order" => SetPlayerOrder(value),
            "--limit" => SetLimit(value),
            "--skip" => SetSkipped(value),
            "--path" => SetPath(value),
            "--id" => SetId(value),
            "--out" => SetOut(value),
            _ => false,
        };

        private bool SetGame(string value)
        {
            if (!PackVersion.TryRead(value, out var version))
            {
                return false;
            }

            _game = version;
            return true;
        }

        private bool SetPlayerOrder(string value)
        {
            _playerOrder = [.. value.Split(',', StringSplitOptions.TrimEntries)];
            return !_playerOrder.IsEmpty;
        }

        // A page of nothing is not a page: a limit says how much to show, so it is at least one.
        private bool SetLimit(string value)
        {
            if (Count(value) is not { } most || most < 1)
            {
                return false;
            }

            _limit = most;
            return true;
        }

        private bool SetSkipped(string value)
        {
            if (Count(value) is not { } over)
            {
                return false;
            }

            _skipped = over;
            return true;
        }

        private bool SetPath(string value)
        {
            if (verb != ContentVerb.File || value.Length == 0)
            {
                return false;
            }

            _path = value;
            return true;
        }

        // A name that is not 'pack:name' is a mistake in what was asked for and not a def nobody declares:
        // no pack could hold a def of it whatever the pack set is.
        private bool SetId(string value)
        {
            if (verb != ContentVerb.Def || NamespacedId.ReasonItIsNotAnId(value) is not null)
            {
                return false;
            }

            _id = new NamespacedId(value);
            return true;
        }

        // Where to write is the one thing the verb cannot guess, and no other verb writes anything, so
        // --out beside one of them is a mistake in what was asked for rather than an option to pass over.
        private bool SetOut(string value)
        {
            if (verb != ContentVerb.Write || value.Length == 0)
            {
                return false;
            }

            _out = value;
            return true;
        }

        private static int? Count(string text) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var count) ? count : null;
    }
}
