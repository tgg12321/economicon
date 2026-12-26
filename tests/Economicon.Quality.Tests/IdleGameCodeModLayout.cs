// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// How the idle game's C# mod is laid out once a modder has copied it out of this checkout, named in one
/// place: the mod is two folders, only one of them holds a pack, and the build of that one is where the pack
/// comes from. The build tests and <c>.github/idle-mods-trail.ps1</c> both install the mod this way, and
/// <see cref="IdleModsTrailTests"/> holds the script to these names.
/// </summary>
internal static class IdleGameCodeModLayout
{
    /// <summary>
    /// The folder of the half the simulation ticks, which the scenario and the readme sit in. A modder keeps
    /// the folder name, because the scenario names the other packs by paths relative to itself.
    /// </summary>
    public const string ModFolder = "IdleGameCodeMod";

    /// <summary>
    /// The folder of the half the simulation never ticks: the screen the mod adds, and the pack both halves
    /// are laid into. It is the half at the end of the reference chain, so its build is the only one whose
    /// output holds every assembly the pack carries (progress.md, T8).
    /// </summary>
    public const string ScreensFolder = "IdleGameCodeMod.Screens";

    /// <summary>
    /// The project a modder builds, relative to the folder the two committed folders are copied into:
    /// building it builds the other half too, so one build lays out a pack carrying both assemblies.
    /// </summary>
    public const string ModProject = $"{ScreensFolder}/{ScreensFolder}.csproj";

    /// <summary>The trail line a run of both mods writes, which the comparing job requires by name.</summary>
    public const string TrailLine = "idle:both-mods";

    /// <summary>
    /// Where that build lays the pack out, relative to the same folder. <paramref name="configuration"/> is
    /// the build configuration, or the name of the trail script's own parameter where the path is matched in
    /// the script's text.
    /// </summary>
    public static string PackBuiltIn(string configuration) =>
        $"{ScreensFolder}/bin/{configuration}/net10.0/pack";
}
