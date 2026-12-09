// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class WindowThreadTests
{
    private const string Title = "Economicon thread test";
    private const int Width = 320;
    private const int Height = 180;

    private App _app;

    [OneTimeSetUp]
    public void CreateApp() => _app = new App(createGpuDevice: false);

    [OneTimeTearDown]
    public void DisposeApp() => _app.Dispose();

    // The rule SDL states for every window and event function, and the one m4-game-host's frame loop has to
    // follow: on macOS a real window belongs to the thread that started SDL's video subsystem, so a host that
    // pumped from a worker would work on Windows and fail there. It fails here instead, on every system.
    [Test]
    public void Create_OnAnotherThreadThanTheApps_ThrowsNamingBothThreads()
    {
        var failure = FromAnotherThread(() => new Window(_app, Title, Width, Height).Dispose());

        Assert.That(
            failure,
            Is.InstanceOf<InvalidOperationException>().With.Message
                .Contains($"created on ({Environment.CurrentManagedThreadId})").And.Message.Contains("Window belongs to the thread"));
    }

    [Test]
    public void Width_OnAnotherThreadThanTheApps_Throws()
    {
        using var window = new Window(_app, Title, Width, Height);

        var failure = FromAnotherThread(() => _ = window.Width);

        Assert.That(failure, Is.InstanceOf<InvalidOperationException>());
    }

    [Test]
    public void Resize_OnAnotherThreadThanTheApps_Throws()
    {
        using var window = new Window(_app, Title, Width, Height);

        var failure = FromAnotherThread(() => window.Resize(Width * 2, Height * 2));

        Assert.That(failure, Is.InstanceOf<InvalidOperationException>());
    }

    // A thread of the test's own, not the pool's: the pool may hand back the very thread NUnit is running on.
    private static Exception? FromAnotherThread(Action call)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                call();
            }
            catch (InvalidOperationException caught)
            {
                failure = caught;
            }
        });

        thread.Start();
        thread.Join();
        return failure;
    }
}
