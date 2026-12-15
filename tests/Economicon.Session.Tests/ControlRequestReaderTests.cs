// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// What <see cref="ControlRequestReader"/> takes off a client's stream: whole requests that carry this run's
/// token, and a refusal naming what was wrong for everything else.
/// </summary>
public class ControlRequestReaderTests
{
    [Test]
    public void TryRead_AWellFormedRequest_GivesItsMethodArgumentsAndId()
    {
        var reader = ControlRequests.ReaderOver(
            ControlRequests.Framed("""{"jsonrpc":"2.0","id":7,"method":"step","params":{"ticks":3}}"""));

        var read = reader.TryRead(out var request);

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.True);
            Assert.That(reader.Refusal, Is.Null);
            Assert.That(request.Method, Is.EqualTo("step"));
            Assert.That(Encoding.UTF8.GetString(request.Id.Span), Is.EqualTo("7"));
            Assert.That(Encoding.UTF8.GetString(request.Arguments.Span), Is.EqualTo("""{"ticks":3}"""));
        });
    }
}
