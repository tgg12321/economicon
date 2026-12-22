// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;
using Economicon.Session;
using NUnit.Framework;

namespace Economicon.RenderSmoke.Tests;

[TestFixture]
public sealed class HostControlTests
{
    private string _folder = null!;

    [SetUp]
    public void MakeARunFolder() =>
        _folder = Path.Combine(Path.GetTempPath(), "econ-host-control-" + Path.GetRandomFileName());

    [TearDown]
    public void RemoveTheRunFolder()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void AskedFor_WithNoRunFolderNamed_CreatesNoServeAtAll()
    {
        var control = HostControl.AskedFor(null, () => 0, () => 0, () => { }, TextWriter.Null);

        Assert.Multiple(() =>
        {
            // No server means no listener, no token and no thread accepting clients: there is nothing to own
            // them. The folder a serve would have used is not even created, so no client can find this host.
            Assert.That(control, Is.Null);
            Assert.That(Directory.Exists(_folder), Is.False);
        });
    }

    [Test]
    public void AskedFor_WithARunFolderNamed_SaysWhereTheHostIsReachedAndWithWhatToken()
    {
        using var control = HostControl.AskedFor(_folder, () => 7, () => 3, () => { }, TextWriter.Null);

        var published = ConnectionFile.ReadFrom(_folder);
        Assert.Multiple(() =>
        {
            Assert.That(published?.Endpoint, Is.EqualTo(control!.Endpoint));
            Assert.That(published?.RunId, Is.EqualTo(Path.GetFileName(_folder)));
            Assert.That(published?.Token, Has.Length.EqualTo(43));
        });
    }

    [Test]
    public void AskedFor_WhenTheHostCloses_WithdrawsWhereItWasReached()
    {
        using (HostControl.AskedFor(_folder, () => 0, () => 0, () => { }, TextWriter.Null))
        {
            Assert.That(ConnectionFile.ReadFrom(_folder), Is.Not.Null);
        }

        Assert.That(Directory.GetFiles(_folder), Is.Empty);
    }

    [Test]
    public void MethodsFor_NamesOnlyWhatTheShippedClientAlreadyAsksFor() =>
        Assert.That(
            HostControl.MethodsFor(() => 0, () => 0, () => { }).Select(method => method.Name),
            Is.EqualTo(TheNamesAHostAnswers));

    [Test]
    public void MethodsFor_Tick_AnswersTheTickAndTheFramesTheHostHasDrawn() =>
        Assert.That(
            WhatItWrites(HostControl.MethodsFor(() => 7, () => 3, () => { })[0].Method),
            Is.EqualTo("""{"tick":7,"framesDrawn":3}"""));

    [Test]
    public void MethodsFor_Stop_EndsTheHostAndSaysSo()
    {
        var stopped = false;

        var answer = WhatItWrites(HostControl.MethodsFor(() => 0, () => 0, () => stopped = true)[1].Method);

        Assert.Multiple(() =>
        {
            Assert.That(stopped, Is.True);
            Assert.That(answer, Is.EqualTo("""{"stopping":true}"""));
        });
    }

    private static readonly string[] TheNamesAHostAnswers = ["world:tick", "host:stop"];

    private static string WhatItWrites(ControlMethod method)
    {
        var written = new ArrayBufferWriter<byte>();
        using (var result = new Utf8JsonWriter(written))
        {
            method(default, result);
        }

        return Encoding.UTF8.GetString(written.WrittenSpan);
    }
}
