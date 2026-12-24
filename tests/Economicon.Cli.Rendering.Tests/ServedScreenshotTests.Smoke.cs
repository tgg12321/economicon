// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Cli.Tests;

namespace Economicon.Cli.Rendering.Tests;

public partial class ServedScreenshotTests
{
    /// <summary>
    /// The served-picture cases as a program, so they run on every system CI checks. macOS makes a GPU
    /// device only on a process's main thread, where no test runs, so the gate it is given leaves this
    /// project out (.github/macos-gate.slnf): the check job runs this instead, as it runs the host's
    /// (tests/Economicon.Host.Tests). The cases run on a thread and each serve they start takes the main
    /// thread, which is where a shell would have run it.
    /// </summary>
    private static void Main() => MainThreadServes.Lend(() =>
    {
        RunIt(smoke => smoke.Screenshot_OfARegisteredView_WritesThatViewsPictureIntoTheRunFolder_AtTheSizeAsked());
        RunIt(smoke => smoke.Screenshot_OfAModsOwnView_HoldsTheWarmthTheModsWorldPublished());
        RunIt(smoke => smoke.Screenshot_OfAViewNobodyOpened_RefusesWithWhatIsOpenAndLeavesAnEngineError());
        RunIt(smoke => smoke.Screenshot_AskedToPressAnAction_RefusesBecauseAServedWorldHasNoInput());
    });

    /// <summary>One case with the runs folder its fixture gives it, left behind as its fixture leaves it.</summary>
    private static void RunIt(Action<ServedScreenshotTests> one)
    {
        var smoke = new ServedScreenshotTests();
        smoke.MakeTheRunsFolder();
        try
        {
            one(smoke);
        }
        finally
        {
            smoke.RemoveTheRunsFolder();
        }
    }
}
