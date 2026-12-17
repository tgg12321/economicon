// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// One scenario, read from the file that describes it: which modules build its world, the seed and tick count
/// of the run, the settings a game or a mod would tune, and what the run must end up having. The file is
/// external data - written by hand, by a mod or by another tool - so everything that is not this format is
/// refused whole, naming the file and the field or position, and nothing is built or run
/// (docs/formats/scenario-file.md).
/// </summary>
internal sealed partial record ScenarioFile(
    string Path,
    NamespacedId Name,
    IReadOnlyList<ScenarioModule> Modules,
    IReadOnlyList<string> Packs,
    WorldSeed Seed,
    int Ticks,
    int Slots,
    ScenarioSettings Settings,
    IReadOnlyList<ScenarioCommand> Commands,
    IReadOnlyList<ScenarioAssertion> Assertions)
{
    /// <summary>
    /// The newest format this engine reads, which is the one <c>econ help</c> reports. A file says which
    /// format it is in before anything else is read, so a file written for a later one is refused as a later
    /// format and not as a file with strange fields. Format 2 added the player slots a scenario has and the
    /// commands it scripts; format 3 added the content packs its world is built from.
    /// </summary>
    public const int Format = 3;

    /// <summary>
    /// The oldest format this engine still reads. Every format from this one to <see cref="Format"/> reads,
    /// so a scenario written for an earlier engine keeps running without being rewritten.
    /// </summary>
    public const int OldestFormat = 2;

    /// <summary>The format the packs a scenario names came in, which no earlier format reads.</summary>
    private const int PacksCameInFormat = 3;

    // A world hash is 64 bits, which is sixteen hexadecimal digits, as report.json and econ hash-trail write it.
    private const int HexDigitsOfAHash = 16;

    private static ReadOnlySpan<byte> Utf8ByteOrderMark => [0xEF, 0xBB, 0xBF];

    /// <summary>Reads the scenario the file at <paramref name="path"/> describes.</summary>
    /// <exception cref="InvalidOperationException">
    /// The file cannot be read, is not JSON, is not a JSON object, is in a format this engine does not read,
    /// lacks a field this format requires, holds a field it does not have, or holds a value of the wrong type
    /// or outside the range the field allows. The message names the file and the field or the position.
    /// </exception>
    public static ScenarioFile ReadFrom(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var bytes = BytesOf(path);
        var format = TheFormatOf(path, bytes);
        return Of(path, Read(path, bytes), format);
    }

    private static ReadOnlyMemory<byte> BytesOf(string path)
    {
        try
        {
            // An editor on Windows writes the mark by default and System.Text.Json reads it as a value, so a
            // file written by hand would be refused for its first three bytes.
            var bytes = File.ReadAllBytes(path);
            return bytes.AsMemory(bytes.AsSpan().StartsWith(Utf8ByteOrderMark) ? Utf8ByteOrderMark.Length : 0);
        }
        catch (IOException cannotRead)
        {
            throw CannotRead(path, cannotRead.Message);
        }
        catch (UnauthorizedAccessException cannotRead)
        {
            throw CannotRead(path, cannotRead.Message);
        }
        catch (ArgumentException cannotRead)
        {
            throw CannotRead(path, cannotRead.Message);
        }
        catch (NotSupportedException cannotRead)
        {
            throw CannotRead(path, cannotRead.Message);
        }
    }

    // The format version before the fields: the rest of the file is only read once this engine is the one
    // that reads it, and a field is then read as the format of the file that holds it.
    private static int TheFormatOf(string path, ReadOnlyMemory<byte> bytes)
    {
        using var document = Parse(path, bytes);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw CannotRead(path, "a scenario is a JSON object.");
        }

        if (!document.RootElement.TryGetProperty("formatVersion", out var version)
            || version.ValueKind != JsonValueKind.Number
            || !version.TryGetInt32(out var number))
        {
            throw CannotRead(path, AndTheFormatsItReads("'formatVersion' is missing or is not a whole number."));
        }

        if (number < OldestFormat || number > Format)
        {
            throw CannotRead(
                path,
                AndTheFormatsItReads(FormattableString.Invariant($"'formatVersion' is {number}.")));
        }

        return number;
    }

    // Every refusal over the format says which formats this engine does read, so a file written for another
    // version of the engine says by itself what it would take to read it.
    private static string AndTheFormatsItReads(string problem) =>
        FormattableString.Invariant($"{problem} This engine reads formats {OldestFormat} to {Format}.");

    private static JsonDocument Parse(string path, ReadOnlyMemory<byte> bytes)
    {
        try
        {
            return JsonDocument.Parse(bytes);
        }
        catch (JsonException notJson)
        {
            throw CannotRead(path, $"{At(notJson)}: {Why(notJson)}");
        }
    }

    private static ScenarioJson Read(string path, ReadOnlyMemory<byte> bytes)
    {
        try
        {
            return JsonSerializer.Deserialize(bytes.Span, EconJsonContext.Default.ScenarioJson)
                ?? throw CannotRead(path, "a scenario is a JSON object.");
        }
        catch (JsonException wrong)
        {
            throw CannotRead(path, $"{At(wrong)} ({wrong.Path}): {Why(wrong)}");
        }
    }

    // Field by field in the order the format is written, so a file with more than one thing wrong is refused
    // for the first of them, whichever machine reads it.
    private static ScenarioFile Of(string path, ScenarioJson read, int format)
    {
        var name = AnId(path, "name", read.Name);
        var modules = ModulesOf(path, read.Modules);
        var packs = PacksOf(path, read.Packs, format);
        var seed = new WorldSeed(read.Seed ?? throw Missing(path, "seed"));
        var ticks = AtLeast(path, "ticks", read.Ticks, least: 1);
        var slots = AtLeast(path, "slots", read.Slots, least: 1, whenAbsent: OnePlayerSession.SlotCount);
        return new ScenarioFile(
            path, name, modules, packs, seed, ticks, slots, SettingsOf(path, read.Settings),
            CommandsOf(path, read.Commands, ticks, slots),
            AssertionsOf(path, read.Assertions, ticks));
    }

    /// <summary>
    /// The packs the world is built from, each resolved against the folder of the scenario file itself: a
    /// file names a pack where it lies, so a folder of scenarios and packs is moved or checked out anywhere
    /// and still loads. A path that is already rooted is left as it is.
    /// </summary>
    private static string[] PacksOf(string path, string[]? read, int format)
    {
        if (read is null)
        {
            return [];
        }

        if (format < PacksCameInFormat)
        {
            throw CannotRead(
                path,
                FormattableString.Invariant(
                    $"'packs' came in format {PacksCameInFormat}, and this file says it is format {format}."));
        }

        var folder = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path))!;
        var packs = new string[read.Length];
        for (var i = 0; i < read.Length; i++)
        {
            var source = read[i];
            if (string.IsNullOrWhiteSpace(source))
            {
                throw CannotRead(path, FormattableString.Invariant($"'packs[{i}]' names no pack."));
            }

            packs[i] = System.IO.Path.GetFullPath(System.IO.Path.Combine(folder, source));
        }

        return packs;
    }

    private static ScenarioAssertion[] AssertionsOf(string path, ScenarioAssertionJson[]? read, int ticks)
    {
        if (read is null)
        {
            return [];
        }

        var assertions = new ScenarioAssertion[read.Length];
        for (var i = 0; i < read.Length; i++)
        {
            assertions[i] = AnAssertion(path, FormattableString.Invariant($"assertions[{i}]"), read[i], ticks);
        }

        return assertions;
    }

    // One assertion is one claim: the world hash at a tick, or the value a selector names at a tick. Which of
    // the two it is has to be plain from the file, so neither and both are refused.
    private static ScenarioAssertion AnAssertion(
        string path, string field, ScenarioAssertionJson read, int ticks)
    {
        var selects = read.Select is not null;
        var hashes = read.Hash is not null;
        if (selects == hashes)
        {
            throw CannotRead(
                path,
                $"'{field}' names {(hashes ? "both a hash and a selector" : "neither a hash nor a selector")}: "
                + "an assertion is one or the other.");
        }

        if (selects && read.Expected.ValueKind == JsonValueKind.Undefined)
        {
            throw CannotRead(path, $"'{field}' selects '{read.Select}' and has no 'expected' value.");
        }

        if (hashes && read.Expected.ValueKind != JsonValueKind.Undefined)
        {
            throw CannotRead(
                path, $"'{field}' asserts a hash, which is the value itself, and also has an 'expected' value.");
        }

        return new ScenarioAssertion(
            hashes ? AHash(path, $"{field}.hash", read.Hash!) : null,
            selects ? AQuery(path, $"{field}.select", read.Select!) : null,
            read.Expected,
            ATickOfTheRun(path, $"{field}.tick", read.Tick, ticks));
    }

    // The tick a claim is about: one the run reaches, and the last of them where the file is silent. A claim
    // about a tick the run never gets to could never be judged, so it is refused with the rest of the file.
    private static int ATickOfTheRun(string path, string field, int? tick, int ticks)
    {
        if (tick is null)
        {
            return ticks - 1;
        }

        return tick.Value >= 0 && tick.Value < ticks
            ? tick.Value
            : throw CannotRead(
                path,
                FormattableString.Invariant(
                    $"'{field}' is {tick.Value}, and the run's ticks are 0 to {ticks - 1}."));
    }

    // A hash is written as the sixteen hexadecimal digits report.json writes it as, and nothing else: a
    // shorter or prefixed text would make two spellings of one hash and so two scenarios of one claim.
    private static ulong AHash(string path, string field, string text) =>
        text.Length == HexDigitsOfAHash
            && ulong.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hash)
            ? hash
            : throw CannotRead(
                path,
                FormattableString.Invariant(
                    $"'{field}' is '{text}', which must be the {HexDigitsOfAHash} hexadecimal digits a world hash is written as, as report.json writes it."));

    // A claim compares one value with one number, so it names one field: the wider shapes of the query form
    // (a whole store, a row, an entity, a metric series) name many values and are for inspecting state.
    private static StateQuery AQuery(string path, string field, string text)
    {
        if (StateQuery.ReasonItIsNotAQuery(text, out var query) is { } reason)
        {
            throw CannotRead(path, $"'{field}' is '{text}', which must be '{StateQuery.Form}': {reason}.");
        }

        return query.Shape == StateQueryShape.Field
            ? query
            : throw CannotRead(
                path,
                $"'{field}' is '{text}', which names more than one value, and a claim names one field of one "
                + $"row, '{StateQuery.Form}', or of one entity's component, '{StateQuery.EntityForm}'.");
    }

    private static NamespacedId AnId(string path, string field, string? text)
    {
        if (text is null)
        {
            throw Missing(path, field);
        }

        return NamespacedId.ReasonItIsNotAnId(text) is { } reason
            ? throw CannotRead(path, $"'{field}' is '{text}', which must be a 'pack:name' ID: {reason}.")
            : new NamespacedId(text);
    }

    private static ModuleVersion AVersion(string path, string field, string? text)
    {
        if (text is null)
        {
            throw Missing(path, field);
        }

        return ModuleVersion.TryParse(text, out var version)
            ? version
            : throw CannotRead(
                path, $"'{field}' is '{text}', which must be three whole numbers like '1.0.0'.");
    }

    private static int AtLeast(string path, string field, int? value, int least) =>
        value is null
            ? throw Missing(path, field)
            : value.Value >= least
                ? value.Value
                : throw CannotRead(
                    path,
                    FormattableString.Invariant($"'{field}' is {value.Value}, and the least it may be is {least}."));

    private static int AtLeast(string path, string field, int? value, int least, int whenAbsent) =>
        value is null ? whenAbsent : AtLeast(path, field, value, least);

    private static InvalidOperationException Missing(string path, string field) =>
        CannotRead(path, $"'{field}' is missing.");

    private static InvalidOperationException CannotRead(string path, string reason) =>
        new($"Cannot read '{path}' as a scenario: {reason}");

    // Where the reader stopped, counted as a person reads a file: the first line is line 1, and the position
    // is how many bytes of that line came before.
    private static string At(JsonException problem) => FormattableString.Invariant(
        $"line {(problem.LineNumber ?? 0) + 1}, position {problem.BytePositionInLine ?? 0}");

    // System.Text.Json ends its message with the path and position it already carries, which this refusal
    // has said once already in words a reader of the file can use.
    private static string Why(JsonException problem) =>
        problem.Message.Split(" Path: ", StringSplitOptions.None)[0];
}
