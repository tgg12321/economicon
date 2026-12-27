// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Platform;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// What <c>econ info --gpu</c> answers off a real start-up: the driver asked for, the driver the device runs
/// on, every driver fallen back over with the reason it failed, and the drivers this system offers. It is the
/// one command that answers how a machine reaches a graphics device with no window at all
/// (.claude/rules/visibility.md), so the fields are read off a device this process really created.
/// </summary>
/// <remarks>Each start creates its own App, which only one test at a time may hold.</remarks>
[NonParallelizable]
public class InfoGpuTests
{
    // Design section 9: 0 ok.
    private const int Ok = 0;

    // A name no SDL backend has, so asking for it fails the way a player's choice this system cannot start
    // fails, on every platform the engine runs on.
    private const string NoBackendHasThisName = "no-such-driver";

    [Test]
    public void InfoGpu_AsJson_NamesTheDriverAskedForTheDeviceItGotAndTheDriversThisSystemOffers()
    {
        var exitCode = TheInfoVerb(["--gpu", "--json"], out var printed);

        using var json = JsonDocument.Parse(printed);
        var report = json.RootElement;
        var used = report.GetProperty("used").GetString();
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok));
            Assert.That(
                report.GetProperty("drivers").EnumerateArray().Select(driver => driver.GetString()),
                Is.EqualTo(App.GpuDrivers),
                "an agent with no window reads the options out of this one answer");
            Assert.That(used, Is.AnyOf([.. App.GpuDrivers]));
            Assert.That(report.GetProperty("device").GetString(), Is.Not.Empty);
            Assert.That(report.GetProperty("fellBack").GetBoolean(), Is.False);
            Assert.That(report.GetProperty("askedForByTheEnvironment").GetBoolean(), Is.False);
            Assert.That(
                report.GetProperty("tried").EnumerateArray().Select(attempt => attempt.GetProperty("failure").ValueKind),
                Is.EqualTo(new[] { JsonValueKind.Null }),
                "a start that fell back over nothing tried exactly one driver and it worked");
            Assert.That(
                report.GetProperty("tried")[0].GetProperty("driver").GetString(),
                Is.EqualTo(report.GetProperty("askedFor").GetString()));
        });
    }

    [Test]
    public void InfoGpu_WithADriverThisSystemDoesNotOffer_StartsOnAnotherAndSaysWhyThatOneFailed()
    {
        var exitCode = TheInfoVerb(["--gpu", "--driver", NoBackendHasThisName, "--json"], out var printed);

        using var json = JsonDocument.Parse(printed);
        var report = json.RootElement;
        var tried = report.GetProperty("tried");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), "a driver that cannot start never keeps the game from starting");
            Assert.That(report.GetProperty("askedFor").GetString(), Is.EqualTo(NoBackendHasThisName));
            Assert.That(report.GetProperty("fellBack").GetBoolean(), Is.True);
            Assert.That(report.GetProperty("used").GetString(), Is.AnyOf([.. App.GpuDrivers]));
            Assert.That(tried.GetArrayLength(), Is.EqualTo(2));
            Assert.That(tried[0].GetProperty("driver").GetString(), Is.EqualTo(NoBackendHasThisName));
            Assert.That(
                tried[0].GetProperty("failure").GetString(),
                Does.Contain(NoBackendHasThisName),
                "the reason SDL gave for the driver that failed, which is the whole point of the record");
            Assert.That(tried[1].GetProperty("failure").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    [Test]
    public void InfoGpu_WithoutJson_WritesTheSameFallbackAsTextForAPerson()
    {
        var exitCode = TheInfoVerb(["--gpu", "--driver", NoBackendHasThisName], out var printed);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok));
            Assert.That(printed, Does.Not.Contain("{"));
            Assert.That(printed, Does.Contain(NoBackendHasThisName));
            Assert.That(printed, Does.Contain(string.Join(", ", App.GpuDrivers)));
        });
    }

    private static int TheInfoVerb(string[] options, out string printed)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["info", .. options], output, error, TimeProvider.System);

        printed = output.ToString();
        Assert.That(error.ToString(), Is.Empty);
        return exitCode;
    }
}
