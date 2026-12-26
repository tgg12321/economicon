// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using NUnit.Framework;

namespace Economicon.Cli.WithoutSdl.Tests;

/// <summary>
/// Makes SDL unloadable for this whole process, which is how every test here stands in for a machine with no
/// graphics driver without anyone breaking a GPU. It belongs to the namespace rather than to one fixture
/// because <see cref="NativeLibrary.SetDllImportResolver"/> may be set once per assembly and holds until the
/// process ends: a second fixture setting it again would throw.
/// </summary>
[SetUpFixture]
public sealed class SdlMadeUnloadable
{
    [OneTimeSetUp]
    public void RefuseToLoadSdl() =>
        NativeLibrary.SetDllImportResolver(
            typeof(SDL.SDL3).Assembly,
            (library, _, _) => throw new DllNotFoundException(
                $"This test made '{library}' unloadable: nothing but a rendering verb may reach SDL."));
}
