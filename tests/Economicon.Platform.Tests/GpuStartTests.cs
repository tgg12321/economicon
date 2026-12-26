// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using NUnit.Framework;

namespace Economicon.Platform.Tests;

// The walk over the drivers, with no SDL and no GPU device: the one driver SDL does not cover is a backend
// that prepares and then fails to create a device (work/gpu-driver-choice/progress.md, T1), which no machine
// can be made to do on demand, so the thing that asks SDL for a device is the seam these tests stand in for.
public class GpuStartTests
{
    private const string ThePlayersDriver = "direct3d12";
    private const string TheBackupDriver = "vulkan";
    private const string ItCouldNotPrepare = "SDL_HINT_GPU_DRIVER direct3d12 unsupported!";
    private const string ItCouldNotCreateADevice = "Could not create D3D12Device";

    private static readonly string[] Direct3D12ThenVulkan = ["direct3d12", "vulkan"];

    [Test]
    public void Walk_WhenTheFirstDriverWorks_AsksForNoOther()
    {
        var tried = GpuStart.Walk([ThePlayersDriver, TheBackupDriver], Works);

        Assert.That(tried, Is.EqualTo(new[] { new GpuDriverAttempt(ThePlayersDriver, null) }));
    }

    [Test]
    public void Walk_WhenTheFirstDriverCannotCreateADevice_AsksForTheNextAndKeepsTheReasonTheFirstGave()
    {
        var tried = GpuStart.Walk([ThePlayersDriver, TheBackupDriver], Fails(ThePlayersDriver, ItCouldNotCreateADevice));

        Assert.That(
            tried,
            Is.EqualTo(new[]
            {
                new GpuDriverAttempt(ThePlayersDriver, ItCouldNotCreateADevice),
                new GpuDriverAttempt(TheBackupDriver, null),
            }));
    }

    [Test]
    public void Walk_WhenNoDriverWorks_KeepsEveryDriverAndItsReasonInTheOrderTheyWereTried()
    {
        var tried = GpuStart.Walk([ThePlayersDriver, TheBackupDriver], _ => ItCouldNotPrepare);

        Assert.That(
            tried,
            Is.EqualTo(new[]
            {
                new GpuDriverAttempt(ThePlayersDriver, ItCouldNotPrepare),
                new GpuDriverAttempt(TheBackupDriver, ItCouldNotPrepare),
            }));
    }

    [Test]
    public void Walk_OverSdlsOwnPick_AsksForNoDriverByName()
    {
        var asked = new List<string?>();

        GpuStart.Walk(
            GpuStart.SdlsOwnPick,
            driver =>
            {
                asked.Add(driver);
                return null;
            });

        Assert.That(asked, Is.EqualTo(new string?[] { null }));
    }

    [Test]
    public void OrderOn_Windows_NamesDirect3D12FirstAndVulkanAfterIt()
    {
        Assert.That(GpuStart.OrderOn(OSPlatform.Windows), Is.EqualTo(Direct3D12ThenVulkan));
    }

    // Linux and macOS keep the driver they have, which is whichever one SDL itself picks (goal.md, *Done
    // when*). Naming none is how the engine leaves that pick alone.
    [TestCase("linux")]
    [TestCase("osx")]
    [TestCase("freebsd")]
    public void OrderOn_AnythingOtherThanWindows_NamesNoDriverSoSdlsOwnPickStands(string platform)
    {
        Assert.That(GpuStart.OrderOn(OSPlatform.Create(platform.ToUpperInvariant())), Is.EqualTo(GpuStart.SdlsOwnPick));
    }

    [Test]
    public void OrderOnThisSystem_IsTheOrderForThePlatformTheTestsRunOn()
    {
        Assert.That(GpuStart.OrderOnThisSystem, Is.EqualTo(SdlGpu.OrderTheEngineNames));
    }

    [Test]
    public void NoDriverStarted_NamesEveryDriverTriedInOrderWithTheReasonItFailed()
    {
        var tried = GpuStart.Walk([ThePlayersDriver, TheBackupDriver], _ => ItCouldNotPrepare);

        var failure = GpuStart.NoDriverStarted(tried);

        Assert.That(
            failure,
            Is.EqualTo(
                "SDL could not create a GPU device on any of the drivers tried: "
                + $"direct3d12: {ItCouldNotPrepare}; vulkan: {ItCouldNotPrepare}"));
    }

    [Test]
    public void NoDriverStarted_WhenOnlySdlsOwnPickWasTried_NamesThePickRatherThanADriver()
    {
        var tried = GpuStart.Walk(GpuStart.SdlsOwnPick, _ => "No supported SDL_GPU backend found!");

        var failure = GpuStart.NoDriverStarted(tried);

        Assert.That(
            failure,
            Is.EqualTo(
                "SDL could not create a GPU device on any of the drivers tried: "
                + "the driver SDL picks itself: No supported SDL_GPU backend found!"));
    }

    [Test]
    public void AskedFor_IsTheFirstDriverTheWalkAskedSdlFor()
    {
        var start = new GpuStart(
            GpuStart.Walk([ThePlayersDriver, TheBackupDriver], Fails(ThePlayersDriver, ItCouldNotCreateADevice)),
            used: TheBackupDriver);

        Assert.Multiple(() =>
        {
            Assert.That(start.AskedFor, Is.EqualTo(ThePlayersDriver));
            Assert.That(start.Used, Is.EqualTo(TheBackupDriver));
            Assert.That(start.FellBack, Is.True);
        });
    }

    [Test]
    public void FellBack_WhenTheFirstDriverAskedForWorked_IsFalse()
    {
        var start = new GpuStart(GpuStart.Walk([ThePlayersDriver, TheBackupDriver], Works), used: ThePlayersDriver);

        Assert.That(start.FellBack, Is.False);
    }

    private static string? Works(string? driver) => null;

    private static Func<string?, string?> Fails(string driver, string reason) =>
        asked => string.Equals(asked, driver, StringComparison.Ordinal) ? reason : null;
}
