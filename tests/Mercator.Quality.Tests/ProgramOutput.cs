// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Mercator.Quality.Tests;

/// <summary>One stream of a running program, read as it comes, so what it said is known before it ends.</summary>
internal sealed class ProgramOutput
{
    private const int CharactersAtOnce = 4096;

    private readonly StreamReader _stream;
    private readonly StringBuilder _soFar = new();

    public ProgramOutput(StreamReader stream)
    {
        _stream = stream;
        Whole = ReadToTheEndAsync();
    }

    public Task<string> Whole { get; }

    public SafeFileHandle Pipe => ((FileStream)_stream.BaseStream).SafeFileHandle;

    public string SoFar
    {
        get
        {
            lock (_soFar)
            {
                return _soFar.ToString();
            }
        }
    }

    private async Task<string> ReadToTheEndAsync()
    {
        var characters = new char[CharactersAtOnce];
        while (await _stream.ReadAsync(characters) is > 0 and var read)
        {
            lock (_soFar)
            {
                _soFar.Append(characters, 0, read);
            }
        }

        return SoFar;
    }
}
