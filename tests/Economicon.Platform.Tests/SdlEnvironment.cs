// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using SDL;

namespace Economicon.Platform.Tests;

/// <summary>
/// SDL's own copy of the process's environment, which is where SDL reads its hints from and not from .NET's:
/// a test that names a driver the way a shell names it sets it here, and puts back what the shell had. One
/// file linked into every suite that names one (Economicon.Host.Tests, Economicon.Cli.Tests), because the
/// copy belongs to the process and those suites cannot see each other's internals.
/// </summary>
internal static class SdlEnvironment
{
    /// <summary>What SDL's copy holds for the variable, or null where it holds none.</summary>
    public static unsafe string? SdlEnvironmentVariable(string name) =>
        SDL3.SDL_GetEnvironmentVariable(SDL3.SDL_GetEnvironment(), name);

    /// <summary>Puts the value in SDL's copy, or takes the variable away where the value is null.</summary>
    public static unsafe void SetSdlEnvironmentVariable(string name, string? value)
    {
        var environment = SDL3.SDL_GetEnvironment();
        bool changed = value is null
            ? SDL3.SDL_UnsetEnvironmentVariable(environment, name)
            : SDL3.SDL_SetEnvironmentVariable(environment, name, value, overwrite: true);
        Assert.That(changed, Is.True, SDL3.SDL_GetError());
    }
}
