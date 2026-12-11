// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The committed copy of what <c>econ content schema</c> writes for the sample base pack's two def types,
/// the stand-in mod's one and a whole def file. These bytes are what a modder's editor reads, so they are
/// frozen in the repo and compared as bytes: a field a def type gains, loses or renames, and any change to
/// how the schema is written on any of the three operating systems the engine builds on, turns this red.
/// </summary>
public partial class ContentSchemaCommandTests
{
    [TestCase("sample~thing.schema.json", "DefSchema.SampleThing")]
    [TestCase("sample~group.schema.json", "DefSchema.SampleGroup")]
    [TestCase("testmod~widget.schema.json", "DefSchema.TestModWidget")]
    [TestCase("defs.schema.json", "DefSchema.DefFile")]
    public void ContentSchema_TheFileItWrote_IsTheCommittedCopyOfItByteForByte(string file, string golden)
    {
        using var folder = SchemaFolder.Create();

        var run = Run(["content", "schema", folder.Written], Registered());
        Assert.That(run.ExitCode, Is.Zero, run.Error);

        // Golden.Verify compares text, and these two lines together make that a comparison of the bytes:
        // the committed copy is LF on every machine (.gitattributes holds `* text=auto eol=lf`), and the
        // file holds that text in UTF-8 with no byte-order mark in front of it, which is what the second
        // line says - File.ReadAllText would have swallowed one.
        Golden.Verify(folder.Text(file), golden);
        Assert.That(folder.Bytes(file), Is.EqualTo(Encoding.UTF8.GetBytes(folder.Text(file))));
    }
}
