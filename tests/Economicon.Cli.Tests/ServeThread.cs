// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <summary>
/// The thread a serve runs on. Under a test runner that is a thread of its own, started as a shell would
/// start the program. A program that lends its main thread (<see cref="MainThreadServes"/>) gets that
/// instead: macOS makes a GPU device only on a process's main thread, where no test runs, so the cases that
/// serve a world which draws are run there by a program of their own.
/// </summary>
internal static class ServeThread
{
    public static IServeThread For(Action serve) =>
        MainThreadServes.Lent ? MainThreadServes.Queue(serve) : new ServeOnItsOwnThread(serve);
}
