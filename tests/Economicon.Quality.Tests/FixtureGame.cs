// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// A game outside the engine's solution, written to a scratch folder for a test to build: the shape
/// <c>../tradegame-game</c> has - its own solution holding only its own project, its own
/// Directory.Build.props importing the engine's shared settings, and a ProjectReference to Economicon.Core by
/// path. A reference the solution being built does not hold is the one MSBuild strips the configuration from
/// (https://github.com/dotnet/sdk/issues/25973), so only this shape shows what a game's Release build
/// compiles against.
/// </summary>
internal static class FixtureGame
{
    /// <summary>A fixture game build takes a few seconds; a minute means something is stuck.</summary>
    public static readonly TimeSpan BuildTimeout = TimeSpan.FromMinutes(1);

    /// <summary>
    /// The framework the engine's shared settings target, and so the folder the output lands in. Kept in step
    /// with <c>TargetFramework</c> in quality/Economicon.props by hand: when that moves, these tests fail
    /// saying the game's output holds no engine, which is not the reason.
    /// </summary>
    private const string TargetFramework = "net10.0";

    private const string TheGame = """
        namespace Game;

        public static class Program
        {
            public static int Main()
            {
                Console.WriteLine($"{Economicon.Core.EngineInfo.Name} contract v{Economicon.Core.EngineInfo.ContractVersion}");
                return 0;
            }
        }
        """;

    private const string TheSolution = """
        <Solution>
          <Project Path="Game.csproj" />
        </Solution>
        """;

    // Only the game's own project, so the engine reference is one the solution does not hold.
    private const string TheProject = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <OutputType>Exe</OutputType>
          </PropertyGroup>
          <ItemGroup>
            <ProjectReference Include="$(EngineRoot)src/Economicon.Core/Economicon.Core.csproj" />
          </ItemGroup>
        </Project>
        """;

    // The engine's shared settings add package references without versions, so the game needs central package
    // management and the engine's versions, as ../tradegame-game does.
    private const string ThePackages = """
        <Project>
          <PropertyGroup>
            <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
          </PropertyGroup>
          <Import Project="$(EngineRoot)quality/Packages.props" />
        </Project>
        """;

    /// <summary>
    /// Writes the game to <paramref name="folder"/> and returns its solution file. The game looks for the
    /// engine in <paramref name="engineRoot"/> unless -p:EngineRoot gives it another.
    /// </summary>
    public static string Write(ScratchFolder folder, string engineRoot)
    {
        folder.Write("Program.cs", TheGame);
        folder.Write("Game.csproj", TheProject);

        // MSBuild walks up only as far as the first Directory.Build.props, so these two stop it inside the
        // scratch folder and the worktree's own settings never reach the game.
        //
        // EngineRoot is set unconditionally, unlike ../tradegame-game, which guards it with
        // Condition="'$(EngineRoot)' == ''". MSBuild reads the environment as properties, and this repo's own
        // way of building a game against a worktree is the EngineRoot *environment variable*
        // (work/m1-measurement/progress.md), so the guarded form would let an ambient value replace the
        // engine under test and build some other checkout. Measured this session: with the guard and
        // EngineRoot in the environment the build succeeds against the environment's engine; without the
        // guard it fails, and -p:EngineRoot still wins, because a global property beats a project assignment.
        folder.Write("Directory.Build.props", $"""
            <Project>
              <PropertyGroup>
                <EngineRoot>{EngineRootFor(engineRoot)}</EngineRoot>
              </PropertyGroup>
              <Import Project="$(EngineRoot)quality/Economicon.props" />
            </Project>
            """);
        folder.Write("Directory.Packages.props", ThePackages);
        return folder.Write("Game.slnx", TheSolution);
    }

    /// <summary>Where the game's build output lands, in <paramref name="configuration"/>.</summary>
    public static string OutputFolder(ScratchFolder folder, string configuration) =>
        Path.Combine(folder.Root, "bin", configuration, TargetFramework);

    /// <summary>
    /// A folder as an EngineRoot value, in the game's own props or on a build's command line. MSBuild joins
    /// the root and "quality/..." as text, so a root without its trailing slash fails restore with MSB4181
    /// (work/m1-measurement/progress.md); forward slashes keep the value readable in the XML.
    /// </summary>
    public static string EngineRootFor(string engineFolder) =>
        engineFolder.Replace('\\', '/').TrimEnd('/') + '/';
}
