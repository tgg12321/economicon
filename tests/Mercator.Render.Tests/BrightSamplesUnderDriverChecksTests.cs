// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SDL;

namespace Mercator.Render.Tests;

[NonParallelizable]
[Category("Slow")]
public unsafe partial class BrightSamplesUnderDriverChecksTests
{
    private const int Side = 64;
    private const int AlwaysIgnore = 4;
    private static readonly List<string> BrokenRules = [];

    [Test]
    public void ABrightSceneOfFourSamples_KeepsSdlsRulesAndLooksTheSame()
    {
        var withoutChecks = Draw();
        BrokenRules.Clear();
        SetAssertionHandler(&Collect, IntPtr.Zero);
        SDL3.SDL_SetHintWithPriority(App.DriverDiagnosticsHint, "1", SDL_HintPriority.SDL_HINT_OVERRIDE);
        try
        {
            var withChecks = Draw();

            Assert.That(BrokenRules, Is.Empty);
            Assert.That(withChecks, Is.EqualTo(withoutChecks));
            Assert.That(withChecks.Distinct().Count(), Is.GreaterThan(4));
        }
        finally
        {
            SDL3.SDL_ResetHint(App.DriverDiagnosticsHint);
            SetAssertionHandler(null, IntPtr.Zero);
            SDL3.SDL_ResetLogPriorities();
        }
    }

    private static byte[] Draw()
    {
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var stage = new BrightStage(app, log);
        using var target = stage.Renderer.CreateOffscreenTarget(Side, Side);
        Assert.That(stage.Renderer.SamplesPerPixel, Is.EqualTo(4));
        stage.Begin(target, BrightStage.Dark);
        stage.Renderer.UseBrightScene(BrightStage.Look);
        stage.Renderer.DrawLine(RenderPass.Scene, [new(8, 8), new(56, 23)], 5, BrightStage.White);
        stage.Glowing(new PixelBlock(20, 34, 16, 16), BrightStage.White, 8);
        stage.Renderer.EndFrame();
        return BrightStage.Read(target);
    }

    // The package's SDL binding leaves SDL's assertions out.
    [LibraryImport("SDL3", EntryPoint = "SDL_SetAssertionHandler")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private static partial void SetAssertionHandler(
        delegate* unmanaged[Cdecl]<BrokenRule*, IntPtr, int> handler, IntPtr userdata);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Collect(BrokenRule* rule, IntPtr userdata)
    {
        BrokenRules.Add(Marshal.PtrToStringUTF8(rule->Condition) ?? "");
        return AlwaysIgnore;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct BrokenRule
    {
        public readonly byte AlwaysIgnored;
        public readonly uint Times;
        public readonly IntPtr Condition;
    }
}
