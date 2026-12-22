// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Numerics;
using Economicon.Core;
using Economicon.Host;
using Economicon.Platform;
using Economicon.Render;

namespace Economicon.RenderSmoke;

internal sealed class InputMarker : IDisposable
{
    private readonly GameHost _host;
    private readonly int _width;
    private readonly int _height;
    private readonly byte[] _pixels;
    private readonly NamespacedId _id = new("smoke:marker");
    private readonly Rgba _clear = new(0, 0, 0, 255);
    private readonly Rgba _key = new(255, 0, 0, 255);
    private readonly Rgba _mouse = new(0, 255, 0, 255);
    private long _previous;
    private Texture? _texture;
    private Action? _afterPump;

    internal InputMarker(GameHost host)
    {
        _host = host;
        (_width, _height) = _host.Size;
        _pixels = new byte[_width * _height * OffscreenTarget.BytesPerPixel];
        _host.OpenView(_id, Draw);
    }

    private void Draw(ViewFrame frame)
    {
        var renderer = frame.Renderer;
        _texture ??= renderer.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
        _afterPump?.Invoke();
        _afterPump = null;
        var input = frame.Input;
        var held = input.IsKeyHeld(Key.Space);
        if (held || input.IsMouseButtonHeld(MouseButton.Left))
        {
            renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(_width, _height));
            renderer.DrawSprite(RenderPass.Scene, _texture, new Material(TextureFilter.Nearest),
                new Sprite(Vector2.Zero, new Vector2(_width, _height), new TexelRect(0, 0, 1, 1), held ? _key : _mouse));
            if (input.WasKeyPressed(Key.Space) || input.WasMouseButtonPressed(MouseButton.Left))
            {
                frame.Respond();
            }
        }
    }

    internal bool CheckInput()
    {
        var start = Stopwatch.GetTimestamp();
        while (_texture?.IsReady != true)
        {
            _host.NextFrame(_clear);
            if (Stopwatch.GetElapsedTime(start) > TimeSpan.FromSeconds(10))
            {
                return false;
            }
        }

        _previous = _host.Report.HostFrame;
        var queue = _host.Injection;
        return Exercise(() => queue.PressKey(Key.Space), () => queue.ReleaseKey(Key.Space), _key)
            && Exercise(() => queue.PressMouseButton(MouseButton.Left, 1, 1),
                () => queue.ReleaseMouseButton(MouseButton.Left, 1, 1), _mouse);
    }

    private bool Picture(Rgba expected, bool pressed)
    {
        var render = _host.NextFrame(_clear);
        _host.ReadPixels(_pixels);
        var check = PixelCheck.OfOneColour($"frame {++_previous}", _pixels,
            expected.Red, expected.Green, expected.Blue, expected.Alpha);
        Console.WriteLine(check);
        long? response = pressed ? _previous : null;
        return check.Passed && render.SubmittedFrame == _previous && _host.Report.HostFrame == _previous
            && _host.Report.PumpedFrame == response && _host.Report.ResponseFrame == response;
    }

    private bool Exercise(Action press, Action release, Rgba colour)
    {
        press();
        if (!Picture(colour, true) || !Picture(colour, false))
        {
            return false;
        }

        release();
        if (!Picture(_clear, false))
        {
            return false;
        }

        _afterPump = press;
        if (!Picture(_clear, false) || !Picture(colour, true) || !Picture(colour, false))
        {
            return false;
        }

        release();
        return Picture(_clear, false);
    }

    public void Dispose()
    {
        _host.CloseView(_id);
        _texture?.Dispose();
    }
}
