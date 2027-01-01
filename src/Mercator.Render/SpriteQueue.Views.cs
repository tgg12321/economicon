// SPDX-License-Identifier: AGPL-3.0-only

using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

internal sealed unsafe partial class SpriteQueue
{
    private const int ViewBits = 4;

    // What each pass's sort keys start with: the pass, then the view of the Scene pass being given.
    private readonly ulong[] _passKeys = new ulong[PassCount];
    private readonly int[] _viewStarts = new int[Renderer.MostViews + 1];
    private readonly SceneView _wholePass = new();
    private int _view;
    private bool _isBright;

    internal void BeginTheNextView()
    {
        _view++;
        _viewStarts[_view] = _itemsPerPass[(int)RenderPass.Scene];
        _passKeys[(int)RenderPass.Scene] = KeyOf(RenderPass.Scene, _view);
        UnclipThe(RenderPass.Scene);
    }

    private void StartWithOneView()
    {
        _view = 0;
        for (var pass = 0; pass < PassCount; pass++)
        {
            _passKeys[pass] = KeyOf((RenderPass)pass, view: 0);
        }
    }

    private static ulong KeyOf(RenderPass pass, int view) => (((ulong)pass << ViewBits) | (uint)view) << 32;

    internal PassReport DrawScene(
        SDL_GPURenderPass* pass, SDL_GPUCommandBuffer* commands, ReadOnlySpan<SceneView> views, bool isSplit, bool isBright)
    {
        _isBright = isBright;
        _drawnThrough = isBright ? _brightScene! : _scene;
        var start = _order.Of(RenderPass.Scene).First;
        _viewStarts[views.Length] = _itemsPerPass[(int)RenderPass.Scene];
        var counted = new Counted();
        for (var at = 0; at < views.Length; at++)
        {
            var view = views[at];
            if (isSplit)
            {
                LookInto(pass, view.Where);
            }

            var bound = NothingBound;
            if (SkyOf(at) is not null)
            {
                DrawSky(commands, pass, at, view.Shader);
                counted.AddSky();
                bound = PackBound;
            }

            DrawItems(
                pass, commands, RenderPass.Scene, start + _viewStarts[at], start + _viewStarts[at + 1], view, bound, ref counted);
        }

        return counted.Report(RenderPass.Scene);
    }

    private static void LookInto(SDL_GPURenderPass* pass, in TexelRect where)
    {
        var viewport = new SDL_GPUViewport { x = where.Left, y = where.Top, w = where.Width, h = where.Height, max_depth = 1 };
        var scissor = new SDL_Rect { x = where.Left, y = where.Top, w = where.Width, h = where.Height };
        SDL_SetGPUViewport(pass, &viewport);
        SDL_SetGPUScissor(pass, &scissor);
    }
}
