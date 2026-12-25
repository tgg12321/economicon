// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.ExceptionServices;
using System.Text.Json;
using Economicon.Core;

namespace Economicon.Session;

/// <summary>
/// One request on its way to the host thread, and the answer on its way back. A connection has one
/// request in flight at a time, so each one reuses this and the serve allocates nothing per request.
/// Its connection's own thread owns it: by the time that thread lets it go it is waiting for no answer.
/// </summary>
internal sealed class HandedOverRequest : IDisposable
{
    private readonly ManualResetEventSlim _answered = new(initialState: false);
    private ControlRequest _request;
    private ControlMethod _method = null!;
    private Utf8JsonWriter _result = null!;
    private Exception? _failed;

    /// <summary>
    /// Takes the request on the connection's thread, which waits for the answer before it reads another:
    /// the request's own text and the writer it answers into stay that connection's throughout.
    /// </summary>
    public void Carry(in ControlRequest request, ControlMethod method, Utf8JsonWriter result)
    {
        _request = request;
        _method = method;
        _result = result;
        _failed = null;
        _answered.Reset();
    }

    public void RunIt()
    {
        try
        {
            _method(in _request, _result);
        }
        catch (Exception failed)
        {
            // The host thread's boundary: a method that throws answers its own request with an error
            // (ControlConnection writes it) and leaves every other client's request to be run.
            _failed = failed;
        }

        _answered.Set();
    }

    public void ItWillNotBeRun(Exception why)
    {
        _failed = why;
        _answered.Set();
    }

    public void Dispose() => _answered.Dispose();

    public void WaitForTheAnswer()
    {
        _answered.Wait();
        if (_failed is not null)
        {
            ExceptionDispatchInfo.Capture(_failed).Throw();
        }
    }
}
