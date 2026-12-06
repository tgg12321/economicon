// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>A one-file class library, written to a scratch folder for a test to build.</summary>
internal static class FixtureProject
{
    /// <summary>A fixture build takes about 2 s; a minute means something is stuck.</summary>
    public static readonly TimeSpan BuildTimeout = TimeSpan.FromMinutes(1);

    /// <summary>Writes the project and returns its path. <paramref name="simTier"/> null means no tier.</summary>
    public static string Write(ScratchFolder folder, string? simTier, string source, bool referencesCore = true)
    {
        folder.Write("Fixture.cs", source);
        var tier = simTier is null ? "" : $"<EconomiconSimTier>{simTier}</EconomiconSimTier>";

        // The tier stamp needs Economicon.Core. It is referenced as the built file beside these tests, so a
        // fixture build never builds into src/. Core's public API uses the logging package's types, which a
        // project reference would bring along, so that assembly is referenced the same way.
        var core = Path.Combine(AppContext.BaseDirectory, "Economicon.Core.dll");
        var logging = Path.Combine(AppContext.BaseDirectory, "Microsoft.Extensions.Logging.Abstractions.dll");
        var reference = referencesCore
            ? $"""
                <Reference Include="Economicon.Core" HintPath="{core}" />
                <Reference Include="Microsoft.Extensions.Logging.Abstractions" HintPath="{logging}" />
                """
            : "";
        return folder.Write("Fixture.csproj", $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                {tier}
              </PropertyGroup>
              <ItemGroup>
                {reference}
              </ItemGroup>
            </Project>
            """);
    }
}
