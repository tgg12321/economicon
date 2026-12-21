// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Economicon.Content;
using Economicon.Platform;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The bindings the <c>input-frame</c> scenario resolves every frame: a pack of its own, written under the
/// machine's temporary folder and loaded through the two public calls a game's content goes through, so the
/// scenario measures the path a player's own bindings take and not a table built in code.
/// </summary>
internal static class InputFrameBindings
{
    /// <summary>The pack the scenario's bindings are declared in, and the pack of every action they name.</summary>
    public const string PackId = "bench-input";

    // Named after what writes it, so a folder found on a machine says where it came from.
    private const string FolderName = "economicon-bench-input-frame";

    // What a game's hot set of bindings looks like: the keys of moving about with two bound to one action,
    // the two mouse buttons, a pad button and the sticks and trigger a pad steers with. Every one of them is
    // in the burst the scenario injects before each frame, so no binding is resolved against nothing.
    private static readonly (string Action, string Device, string Input)[] Bound =
    [
        ("walk", "keyboard", "W"),
        ("walk", "keyboard", "Up"),
        ("back", "keyboard", "S"),
        ("left", "keyboard", "A"),
        ("right", "keyboard", "D"),
        ("sprint", "keyboard", "LeftShift"),
        ("jump", "keyboard", "Space"),
        ("menu", "keyboard", "Q"),
        ("select", "mouse", "Left"),
        ("context", "mouse", "Right"),
        ("fire", "gamepad", "South"),
        ("steer-x", "gamepad", "LeftX"),
        ("steer-y", "gamepad", "LeftY"),
        ("look-x", "gamepad", "RightX"),
        ("throttle", "gamepad", "RightTrigger"),
    ];

    /// <summary>How many bindings a frame of the scenario resolves.</summary>
    public static int Count => Bound.Length;

    /// <summary>
    /// Writes the pack and loads it, which happens in the scenario's start and is not timed.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The scenario's own pack did not load. A frame would then resolve nothing, so the pass would measure
    /// an empty table instead of the work.
    /// </exception>
    public static InputBindings Loaded()
    {
        var bindings = new InputBindings();
        LoadInto(bindings);
        return bindings;
    }

    internal static void LoadInto(InputBindings bindings)
    {
        var folder = WritePack();
        var registry = ModuleDefTypes.Of(new InputFrameModule());
        using var packs = PackSet.Open([folder]);
        var load = ContentLoad.Of(packs, registry, new RuleValueCatalogue([]), bindings.Load);
        if (!load.Ok)
        {
            throw new InvalidOperationException(
                $"The scenario's own pack under '{folder}' did not load: {load.Errors[0]}");
        }
    }

    // Written fresh every start, so a pass never reads a pack some older build of the scenario left behind.
    // A recursive delete cannot be undone, so it runs on this one path alone: the machine's temporary folder
    // and this class's own folder name, both constants here (CLAUDE.md, on deleting files).
    private static string WritePack()
    {
        var folder = Path.Combine(Path.GetTempPath(), FolderName);
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }

        Directory.CreateDirectory(Path.Combine(folder, "defs"));
        File.WriteAllText(
            Path.Combine(folder, PackManifest.FileName),
            $$"""{ "id": "{{PackId}}", "version": "1.0.0", "gameVersions": "(,)" }""");
        File.WriteAllText(Path.Combine(folder, "defs", "bindings.json"), DefFile());
        return folder;
    }

    private static string DefFile()
    {
        var defs = new StringBuilder("[");
        for (var at = 0; at < Bound.Length; at++)
        {
            var (action, device, input) = Bound[at];
            defs.Append(at == 0 ? string.Empty : ",").Append(
                CultureInfo.InvariantCulture,
                $$"""
                  { "type": "{{InputBindings.DefType}}", "id": "{{PackId}}:binding-{{at}}",
                    "action": "{{PackId}}:{{action}}", "device": "{{device}}", "input": "{{input}}" }
                  """);
        }

        return defs.Append(']').ToString();
    }
}
