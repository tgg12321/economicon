// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    private MeshLoad? _meshLoad;

    internal bool MeshUploadFinished => _meshLoad?.UploadFinished ?? false;

    private BenchmarkScenario MeshLoadScenario(bool upload) =>
        new(upload ? $"{Name}:mesh-upload" : $"{Name}:mesh-load", 60, 1_001,
            new TickBudget(TimeSpan.FromMilliseconds(upload ? 13.9 : 3),
                TimeSpan.FromMilliseconds(upload ? 13.9 : 6.9), TimeSpan.FromMilliseconds(13.9)),
            time => StartMeshLoad(upload ? time : null))
        {
            Produced = () => _meshLoad?.Produced ?? "no pass",
            LastTickJson = () => _meshLoad?.LastFrameJson ?? "null",
            AllocatedOnOtherThreads = () => _meshLoad?.UploadBytesAllocated ?? 0,
            SavePicture = path => (_meshLoad ?? throw new InvalidOperationException("No mesh frame.")).SavePicture(path),
        };

    private Action<long> StartMeshLoad(TimeProvider? upload)
    {
        ReleaseTheLatestPass();
        _meshLoad = new MeshLoad(100, 100, upload);
        return _meshLoad.FrameTick();
    }
}
