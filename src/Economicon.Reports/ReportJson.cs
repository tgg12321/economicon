// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Economicon.Reports;

/// <summary>
/// The pieces of JSON a report and the marker a run leaves behind both hold: what the run had loaded and the
/// machine it was on. Written by hand with <see cref="Utf8JsonWriter"/> and read with
/// <see cref="JsonDocument"/>, never a serializer, because the one that writes a manifest runs in a process
/// that is already failing and nothing there may reflect over a type (questions.md, A2).
/// </summary>
internal static class ReportJson
{
    /// <summary>
    /// Indented and relaxed escaping, as the engine's own schema files are written
    /// (<c>Economicon.Cli.SchemaFiles</c>): the owner opens these files and reads them, and the default
    /// encoder turns the characters a version string and a stack trace are full of into escapes nobody reads.
    /// </summary>
    internal static readonly JsonWriterOptions Options =
        new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private const string Mods = "mods";
    private const string Packs = "packs";
    private const string Game = "game";
    private const string ContentFingerprint = "contentFingerprint";
    private const string Machine = "machine";
    private const string Id = "id";
    private const string Version = "version";
    private const string System = "system";
    private const string Processor = "processor";
    private const string Memory = "memory";
    private const string GraphicsDevice = "graphicsDevice";
    private const string GraphicsDriver = "graphicsDriver";

    /// <summary>
    /// What the run had loaded. A pack id, a version and a fingerprint are the run's own text and a mod may
    /// have put anything in them, so each goes through <paramref name="privateText"/> as the rest of a report
    /// does.
    /// </summary>
    internal static void WriteFacts(Utf8JsonWriter json, CrashFacts facts, PrivateText privateText)
    {
        json.WriteString(Game, privateText.ReplacedIn(facts.Game));
        WriteVersions(json, Mods, facts.Mods, privateText);
        WriteVersions(json, Packs, facts.Packs, privateText);
        json.WriteString(ContentFingerprint, privateText.ReplacedIn(facts.ContentFingerprint));
    }

    internal static CrashFacts FactsIn(JsonElement written) => new()
    {
        Game = TextIn(written, Game),
        Mods = VersionsIn(written, Mods),
        Packs = VersionsIn(written, Packs),
        ContentFingerprint = TextIn(written, ContentFingerprint),
    };

    /// <summary>
    /// The machine the run was on. Every fact here is read from the machine itself, and a system that puts
    /// its own name in one of them - a graphics driver that names the host - must not leave it in a report,
    /// so each goes through <paramref name="privateText"/> too.
    /// </summary>
    internal static void WriteMachine(Utf8JsonWriter json, MachineFacts machine, PrivateText privateText)
    {
        json.WriteStartObject(Machine);
        json.WriteString(System, privateText.ReplacedIn(machine.System));
        json.WriteString(Processor, privateText.ReplacedIn(machine.Processor));
        json.WriteString(Memory, privateText.ReplacedIn(machine.Memory));
        json.WriteString(GraphicsDevice, privateText.ReplacedIn(machine.GraphicsDevice));
        json.WriteString(GraphicsDriver, privateText.ReplacedIn(machine.GraphicsDriver));
        json.WriteEndObject();
    }

    internal static MachineFacts MachineIn(JsonElement written)
    {
        if (!written.TryGetProperty(Machine, out var machine))
        {
            return new MachineFacts();
        }

        return new MachineFacts
        {
            System = TextIn(machine, System),
            Processor = TextIn(machine, Processor),
            Memory = TextIn(machine, Memory),
            GraphicsDevice = TextIn(machine, GraphicsDevice),
            GraphicsDriver = TextIn(machine, GraphicsDriver),
        };
    }

    /// <summary>The text <paramref name="name"/> holds, or none where it holds no text.</summary>
    internal static string? TextIn(JsonElement written, string name) =>
        written.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>The whole number <paramref name="name"/> holds, or none where it holds no whole one.</summary>
    internal static int? NumberIn(JsonElement written, string name) =>
        written.TryGetProperty(name, out var value)
        && value.ValueKind is JsonValueKind.Number
        && value.TryGetInt32(out var number)
            ? number
            : null;

    private static void WriteVersions(
        Utf8JsonWriter json, string name, ImmutableArray<VersionedId> loaded, PrivateText privateText)
    {
        json.WriteStartArray(name);

        // IsDefaultOrEmpty, not Count: a caller that handed over an array it never made would otherwise take
        // the report down with it, and the manifest is the last thing a crashing process writes.
        if (!loaded.IsDefaultOrEmpty)
        {
            foreach (var one in loaded)
            {
                json.WriteStartObject();
                json.WriteString(Id, privateText.ReplacedIn(one.Id));
                json.WriteString(Version, privateText.ReplacedIn(one.Version));
                json.WriteEndObject();
            }
        }

        json.WriteEndArray();
    }

    // A list written by another build, or by nobody: what cannot be read as an id and a version is left out
    // rather than taking the report with it.
    private static ImmutableArray<VersionedId> VersionsIn(JsonElement written, string name)
    {
        if (!written.TryGetProperty(name, out var list) || list.ValueKind is not JsonValueKind.Array)
        {
            return [];
        }

        var loaded = ImmutableArray.CreateBuilder<VersionedId>(list.GetArrayLength());
        foreach (var one in list.EnumerateArray())
        {
            if (TextIn(one, Id) is { } id && TextIn(one, Version) is { } version)
            {
                loaded.Add(new VersionedId(id, version));
            }
        }

        return loaded.ToImmutable();
    }
}
