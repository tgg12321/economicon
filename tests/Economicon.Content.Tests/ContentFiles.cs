// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// Reads a file the tests write as text. Every test file is built here from its bytes rather than committed,
/// so Git's line-ending translation can never change what a line-end or byte-for-byte test reads.
/// </summary>
internal static class ContentFiles
{
    internal const string Pack = "testpack";
    internal const string Path = "defs/thing.json";

    internal static ContentReadResult Read(string text) =>
        ContentReader.Read(Pack, Path, Encoding.UTF8.GetBytes(text));

    internal static ContentReadResult Read(byte[] source) => ContentReader.Read(Pack, Path, source);

    internal static ContentFile ReadWithoutFault(string text)
    {
        var read = Read(text);
        Assert.That(read.Error, Is.Null, "expected no fault but got one");
        return read.File!;
    }

    internal static ContentError Fault(string text) => Fault(Encoding.UTF8.GetBytes(text));

    internal static ContentError Fault(byte[] source)
    {
        var read = Read(source);
        Assert.That(read.Error, Is.Not.Null, "expected a fault but the file was read");
        return read.Error!;
    }
}
