// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    private MeshLoad? _meshLoad;

    private BenchmarkScenario MeshLoadScenario() =>
        new($"{Name}:mesh-load", 60, 1_001,
            new TickBudget(TimeSpan.FromMilliseconds(3), TimeSpan.FromMilliseconds(6.9), TimeSpan.FromMilliseconds(13.9)),
            StartMeshLoad)
        {
            Produced = () => _meshLoad?.Produced ?? "no pass",
            LastTickJson = () => _meshLoad?.LastFrameJson ?? "null",
            AllocatedOnOtherThreads = () => _meshLoad?.UploadBytesAllocated ?? 0,
            SavePicture = path => (_meshLoad ?? throw new InvalidOperationException("No mesh frame.")).SavePicture(path),
        };

    private Action<long> StartMeshLoad(TimeProvider time)
    {
        ReleaseTheLatestPass();
        _meshLoad = new MeshLoad(100, 100);
        return _meshLoad.FrameTick();
    }
}
