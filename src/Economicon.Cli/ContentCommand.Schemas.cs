// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Json;
using Economicon.Content;

namespace Economicon.Cli;

/// <summary>
/// <c>econ content schema</c>: the half of the verb that writes the editor schemas rather than reading
/// packs. It reads no pack at all - what a def file may hold comes from the def types alone - so it shares
/// only the command line and the report shape with the rest of <see cref="ContentCommand"/>.
/// </summary>
internal static partial class ContentCommand
{
    /// <summary>
    /// Writes one schema per def type into the folder that was named. Without def types nothing says what
    /// fields a def has, so nothing is written and the run says so, rather than a schema of an empty list of
    /// kinds of content being left behind.
    /// </summary>
    private static int WriteSchemas(
        ContentOptions asked, TextWriter output, TextWriter error, DefTypeRegistry? defTypes)
    {
        ImmutableArray<SchemaListed> schemas;
        try
        {
            schemas = defTypes is null ? [] : SchemaFiles.Write(asked.Folder, defTypes);
        }
        catch (IOException cannotWrite)
        {
            return AnEngineError(error, cannotWrite.Message);
        }
        catch (UnauthorizedAccessException cannotWrite)
        {
            return AnEngineError(error, cannotWrite.Message);
        }

        var listing = Listed(schemas, asked);
        if (asked.Json)
        {
            var report = new ContentReport
            {
                Ok = true,
                GameVersion = null,
                GameVersionsChecked = false,
                DefsChecked = false,
                Schemas = listing,
                Errors = new FaultListing(0, asked.Skipped, asked.Limit, []),
            };
            output.WriteLine(JsonSerializer.Serialize(report, EconJsonContext.Default.ContentReport));
        }
        else
        {
            WriteSchemas(listing, output);
        }

        return ExitCode.Ok;
    }

    private static SchemaListing Listed(ImmutableArray<SchemaListed> schemas, ContentOptions asked)
    {
        var shown = ImmutableArray.CreateBuilder<SchemaListed>();
        for (var at = asked.Skipped; at < schemas.Length && shown.Count < asked.Limit; at++)
        {
            shown.Add(schemas[at]);
        }

        return new SchemaListing(
            asked.Folder,
            schemas.IsEmpty ? null : SchemaFiles.OfADefFile,
            schemas.Length,
            asked.Skipped,
            asked.Limit,
            shown.DrainToImmutable());
    }

    private static void WriteSchemas(SchemaListing schemas, TextWriter output)
    {
        if (schemas.Total == 0)
        {
            output.WriteLine("no def types reached this run, so no schema was written");
            return;
        }

        output.WriteLine(
            Counted.Line(schemas.Total, "def type", schemas.Skipped, schemas.Shown.Length) + $" in {schemas.Folder}");
        foreach (var schema in schemas.Shown)
        {
            output.WriteLine($"  {schema.Type} {schema.File}");
        }

        output.WriteLine($"a whole def file: {schemas.DefFile}");
    }
}
