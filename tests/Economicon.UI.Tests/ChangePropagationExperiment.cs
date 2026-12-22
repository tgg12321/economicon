// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Temporary: counts the work three change-propagation schemes do for one text change in a tree of the
/// layout-load shape. Deleted once the numbers are in progress.md.
/// </summary>
public class ChangePropagationExperiment
{
    private const int Widgets = 5_000;
    private const int FanOut = 4;
    private const int Frames = 10_000;

    private int[] _parent = null!;
    private int[] _firstChild = null!;
    private int[] _childCount = null!;
    private int[] _depth = null!;
    private int[] _leaves = null!;

    [SetUp]
    public void SetUp()
    {
        _parent = new int[Widgets];
        _firstChild = new int[Widgets];
        _childCount = new int[Widgets];
        _depth = new int[Widgets];
        _parent[0] = -1;

        // Breadth-first, fan-out 4, so a parent's children are one span and the tree is as deep as
        // layout-load's: 5,000 widgets at fan-out 4 is seven levels.
        var next = 1;
        for (var widget = 0; widget < Widgets && next < Widgets; widget++)
        {
            _firstChild[widget] = next;
            for (var child = 0; child < FanOut && next < Widgets; child++)
            {
                _parent[next] = widget;
                _depth[next] = _depth[widget] + 1;
                next++;
                _childCount[widget]++;
            }
        }

        var leaves = new List<int>();
        for (var widget = 0; widget < Widgets; widget++)
        {
            if (_childCount[widget] == 0)
            {
                leaves.Add(widget);
            }
        }

        _leaves = [.. leaves];
        TestContext.Out.WriteLine(
            $"tree: {Widgets} widgets, deepest {_depth.Max()}, leaves {_leaves.Length}");
    }

    [Test]
    public void DirtyFlagToAncestors()
    {
        var dirty = new bool[Widgets];
        long visited = 0;
        long measured = 0;
        long arranged = 0;
        var stack = new Stack<int>();
        var watch = Stopwatch.StartNew();
        for (var frame = 0; frame < Frames; frame++)
        {
            var changed = _leaves[frame % _leaves.Length];
            for (var widget = changed; widget >= 0; widget = _parent[widget])
            {
                dirty[widget] = true;
                visited++;
            }

            // Descent: an explicit stack that enters only a dirty widget. A dirty parent arranges all its
            // children, since a child whose size changed moves the siblings after it.
            stack.Push(0);
            while (stack.Count > 0)
            {
                var widget = stack.Pop();
                visited++;
                measured++;
                dirty[widget] = false;
                var first = _firstChild[widget];
                for (var child = first; child < first + _childCount[widget]; child++)
                {
                    visited++;
                    arranged++;
                    if (dirty[child])
                    {
                        stack.Push(child);
                    }
                }
            }
        }

        watch.Stop();
        Report("dirty flag to ancestors", visited, measured, arranged, watch);
    }

    [Test]
    public void VersionComparedOnDescent()
    {
        var version = new int[Widgets];
        var seen = new int[Widgets];
        long visited = 0;
        long measured = 0;
        long arranged = 0;
        var watch = Stopwatch.StartNew();
        for (var frame = 0; frame < Frames; frame++)
        {
            var changed = _leaves[frame % _leaves.Length];
            version[changed]++;
            visited++;

            // Descent: every widget is compared, because nothing told the root where the change was.
            for (var widget = 0; widget < Widgets; widget++)
            {
                visited++;
                if (version[widget] == seen[widget])
                {
                    continue;
                }

                seen[widget] = version[widget];
                measured++;
                var first = _firstChild[widget];
                for (var child = first; child < first + _childCount[widget]; child++)
                {
                    arranged++;
                }

                // A size change moves the siblings after it, which the parent must be told about.
                if (_parent[widget] >= 0)
                {
                    version[_parent[widget]]++;
                }
            }
        }

        watch.Stop();
        Report("version compared on descent", visited, measured, arranged, watch);
    }

    [Test]
    public void RebuildEverySweep()
    {
        long visited = 0;
        long measured = 0;
        long arranged = 0;
        var watch = Stopwatch.StartNew();
        for (var frame = 0; frame < Frames; frame++)
        {
            for (var widget = 0; widget < Widgets; widget++)
            {
                visited++;
                measured++;
                var first = _firstChild[widget];
                for (var child = first; child < first + _childCount[widget]; child++)
                {
                    arranged++;
                }
            }
        }

        watch.Stop();
        Report("rebuild every sweep", visited, measured, arranged, watch);
    }

    [Test]
    public void BytesPerWidget()
    {
        TestContext.Out.WriteLine($"today: {Unsafe.SizeOf<WidgetToday>()} bytes");
        TestContext.Out.WriteLine($"kind and payload, no propagation: {Unsafe.SizeOf<WidgetKindOnly>()} bytes");
        TestContext.Out.WriteLine($"dirty flag and parent: {Unsafe.SizeOf<WidgetDirty>()} bytes");
        TestContext.Out.WriteLine($"version and last seen: {Unsafe.SizeOf<WidgetVersion>()} bytes");
    }

    private static void Report(string scheme, long visited, long measured, long arranged, Stopwatch watch)
    {
        TestContext.Out.WriteLine(
            $"{scheme}: {visited / (double)Frames:F1} visited, {measured / (double)Frames:F1} measured, "
            + $"{arranged / (double)Frames:F1} arranged a frame; {watch.Elapsed.TotalMicroseconds / Frames:F1} us a frame");
    }

    [StructLayout(LayoutKind.Auto)]
    private struct WidgetToday
    {
        public int FirstChild;
        public int ChildCount;
        public int Table;
        public LaidOutRect Rectangle;
    }

    [StructLayout(LayoutKind.Auto)]
    private struct WidgetKindOnly
    {
        public int FirstChild;
        public int ChildCount;
        public int Kind;
        public int Payload;
        public LaidOutRect Rectangle;
    }

    [StructLayout(LayoutKind.Auto)]
    private struct WidgetDirty
    {
        public int FirstChild;
        public int ChildCount;
        public int Kind;
        public int Payload;
        public int Parent;
        public bool Dirty;
        public LaidOutRect Rectangle;
    }

    [StructLayout(LayoutKind.Auto)]
    private struct WidgetVersion
    {
        public int FirstChild;
        public int ChildCount;
        public int Kind;
        public int Payload;
        public int Version;
        public int SeenVersion;
        public LaidOutRect Rectangle;
    }
}
