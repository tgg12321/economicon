// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.ObjectModel;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace Economicon.Reports;

/// <summary>
/// The file a crash leaves behind: the error with the errors inside it, the kind of thread it was raised on
/// and the tick the simulation had reached. Each crash gets a folder of its own under the reports folder, so
/// nothing a run left is ever written over.
/// </summary>
/// <remarks>
/// Written with <see cref="Utf8JsonWriter"/> and no serializer context: the report is made in a process that
/// is already failing, so nothing here reflects over a type or runs a generated reader.
/// </remarks>
internal static class CrashReport
{
    /// <summary>The one file a report holds for now; the rest of the evidence follows in later tasks.</summary>
    internal const string FileName = "crash.json";

    /// <summary>
    /// How many errors deep a chain is written. Errors that refer to each other would otherwise be written
    /// until the disk was full, and a report an agent or the owner reads has to stay readable; what is left
    /// out is counted, never dropped silently.
    /// </summary>
    internal const int InnerErrorDepth = 8;

    // Six hex digits, as a run folder is named (Economicon.Cli.RunFolder): two crashes in the same second -
    // this process's and another's - still get folders of their own, with nothing for them to agree on.
    private const int RandomIdDigits = 6;

    /// <summary>
    /// Writes one report under <paramref name="reportsFolder"/> and answers the folder it made.
    /// </summary>
    /// <exception cref="IOException">The folder cannot be made or written in.</exception>
    public static string Write(
        string reportsFolder, TimeProvider time, string thread, long tick, Exception error)
    {
        var stamped = time.GetUtcNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var id = $"crash-{stamped}-{RandomNumberGenerator.GetHexString(RandomIdDigits, lowercase: true)}";
        var folder = Directory.CreateDirectory(Path.Combine(reportsFolder, id)).FullName;

        using var file = new FileStream(Path.Combine(folder, FileName), FileMode.CreateNew, FileAccess.Write);
        using var json = new Utf8JsonWriter(file, new JsonWriterOptions { Indented = true });
        json.WriteStartObject();
        json.WriteString("thread", thread);
        json.WriteNumber("tick", tick);
        json.WritePropertyName("error");
        WriteError(json, error, InnerErrorDepth);
        json.WriteEndObject();
        json.Flush();
        return folder;
    }

    private static void WriteError(Utf8JsonWriter json, Exception error, int depth)
    {
        json.WriteStartObject();
        json.WriteString("type", error.GetType().FullName);
        json.WriteString("message", error.Message);
        json.WriteString("stack", error.StackTrace);

        var inner = InnerErrorsOf(error);
        if (depth == 0)
        {
            if (inner.Count > 0)
            {
                json.WriteNumber("innerErrorsNotWritten", inner.Count);
            }
        }
        else if (inner.Count > 0)
        {
            json.WriteStartArray("inner");
            foreach (var inside in inner)
            {
                WriteError(json, inside, depth - 1);
            }

            json.WriteEndArray();
        }

        json.WriteEndObject();
    }

    // A faulted task hands every failure over as one AggregateException; everything else has at most one.
    private static ReadOnlyCollection<Exception> InnerErrorsOf(Exception error) => error switch
    {
        AggregateException many => many.InnerExceptions,
        { InnerException: { } one } => new ReadOnlyCollection<Exception>([one]),
        _ => ReadOnlyCollection<Exception>.Empty,
    };
}
