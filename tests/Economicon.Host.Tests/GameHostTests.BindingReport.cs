// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Render;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

public partial class GameHostTests
{
    [Test]
    public void ReportBinding_TwoViewsThatBoundRows_AddsTheirCountsUpInTheFrameReport()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        host.OpenView(new NamespacedId("test:warmth"),
            frame => frame.ReportBinding(changesApplied: 3, rowsCompared: 10, rowsRebuilt: 2));
        host.OpenView(new NamespacedId("test:dials"),
            frame => frame.ReportBinding(changesApplied: 1, rowsCompared: 4, rowsRebuilt: 1));

        host.NextFrame(default);

        using var json = JsonDocument.Parse(host.Report.ToJson());
        Assert.Multiple(() =>
        {
            Assert.That(json.RootElement.GetProperty("bindingChanges").GetInt32(), Is.EqualTo(4));
            Assert.That(json.RootElement.GetProperty("rowsCompared").GetInt32(), Is.EqualTo(14));
            Assert.That(json.RootElement.GetProperty("rowsRebuilt").GetInt32(), Is.EqualTo(3));
        });
    }

    [Test]
    public void ReportBinding_ASecondFrame_CountsThatFrameAloneAndNotTheOneBefore()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        host.OpenView(new NamespacedId("test:warmth"),
            frame => frame.ReportBinding(changesApplied: 3, rowsCompared: 10, rowsRebuilt: 2));

        host.NextFrame(default);
        host.NextFrame(default);

        Assert.Multiple(() =>
        {
            Assert.That(host.Report.BindingChanges, Is.EqualTo(3));
            Assert.That(host.Report.RowsCompared, Is.EqualTo(10));
            Assert.That(host.Report.RowsRebuilt, Is.EqualTo(2));
        });
    }

    [Test]
    public void ReportBinding_ANegativeCount_Refuses()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        host.OpenView(new NamespacedId("test:warmth"),
            frame => frame.ReportBinding(changesApplied: -1, rowsCompared: 10, rowsRebuilt: 2));

        Assert.That(() => host.NextFrame(default), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }
}
