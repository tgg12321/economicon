// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.Render;

public sealed unsafe partial class Renderer
{
    /// <inheritdoc/>
    public Mesh CreateMesh(int maxVertices, int maxIndices)
    {
        MeshGeometry.CheckCount(nameof(maxVertices), maxVertices, 1, int.MaxValue / sizeof(MeshVertex));
        MeshGeometry.CheckCount(nameof(maxIndices), maxIndices, 3, int.MaxValue / sizeof(uint));
        ObjectDisposedException.ThrowIf(UploadsStopped, this);
        return new Mesh(this, maxVertices, maxIndices);
    }

    internal Action? BeforeMeshPreparation { get; set; }

    internal MeshVersion PrepareMesh(Mesh owner, MeshGeometry geometry) => new(_app, owner, geometry);

    internal void QueueMesh(MeshVersion version) => _uploads.Add(version);

    internal void MeshFailed(string reason) => MeshFailure(_logger, reason);

    [LogMessage(LogLevel.Error, "Mesh preparation or shared GPU upload failed: {Reason}")]
    private static partial void MeshFailure(JsonLinesLogger logger, string reason);
}
