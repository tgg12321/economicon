// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Platform;

/// <summary>
/// The player's settings as a file in their own folder: what a run reads at its start and writes back when
/// the player changes something. Reading happens here, once; writing happens on a thread of its own, so a
/// frame that sets a setting never waits for a disk (work/window-settings/goal.md, *They survive a restart*).
/// </summary>
/// <remarks>
/// <para>
/// A set only marks the registry changed. <see cref="SaveAnyChange"/> is what hands the changes over, so
/// every set made before it is written once, and whoever owns the loop decides when that is.
/// </para>
/// <para>
/// A file the run cannot read whole never stops the game: every setting it could not read stands at its
/// default, the file is kept beside the live one under <see cref="NameWhenItIsKeptAside"/>, and the reason
/// for each goes to the log.
/// </para>
/// </remarks>
public sealed partial class SettingsFile : IDisposable
{
    /// <summary>The name the file has in the player's folder.</summary>
    public const string Name = "settings.json";

    /// <summary>
    /// The name the file is written under before it is renamed into place. A rename is one step, so a run
    /// that stops in the middle of a save leaves the file that was there whole, and a half-written file a
    /// crash left behind is never read.
    /// </summary>
    public const string NameWhileItIsWritten = Name + ".writing";

    /// <summary>
    /// Where a file the run could not read whole is kept, so that the next save does not take the player's
    /// own choices with it.
    /// </summary>
    public const string NameWhenItIsKeptAside = Name + ".unreadable";

    /// <summary>The version of the format, written into the file and raised when its shape changes.</summary>
    public const int Format = 1;

    /// <summary>
    /// What the keys the player moved an action onto are written under. A run that rebound nothing writes no
    /// such group at all, so a player who never touched a binding has the same file as before this existed.
    /// </summary>
    private const string BindingsGroup = "bindings";

    private readonly PlayerSettings _settings;

    // What the file held for settings nothing had declared when it was read: a mod's that is not loaded, and
    // the engine's own language, which cannot be declared before the packs are. Each is put into its setting
    // by ReadWhatIsNowDeclared and written back out meanwhile, so a run without the mod does not take the
    // player's choice with it (work/window-settings/goal.md, *A missing mod's settings are kept*).
    private readonly Dictionary<NamespacedId, KeptValue> _notDeclaredYet = [];

    private readonly PlayerFolder _folder;
    private readonly JsonLinesLogger? _log;
    private readonly string _path;
    private readonly string _whileItIsWritten;
    private readonly string _keptAside;

    // What the two threads share: the bytes waiting to be written, whether the thread is to stop, and what
    // the last write did. Held for the handover alone, never while a file is written.
    private readonly object _gate = new();
    private readonly Thread _thread;

    private byte[]? _pending;
    private bool _stopping;
    private int _threadThatWrote;
    private int _written;
    private IOException? _failure;

    /// <summary>
    /// Reads the file in <paramref name="folder"/> over the settings <paramref name="settings"/> already
    /// holds, and starts the thread that writes it. Everything the file does not hold, or holds in a way this
    /// build cannot read, is left at its default.
    /// </summary>
    /// <param name="folder">The player's own folder for this game, made by the first save.</param>
    /// <param name="settings">
    /// The registry the file is read into and written out of. Every setting the file may carry must already
    /// be declared: one it does not know is left as the file has it and reported.
    /// </param>
    /// <param name="log">Where the reasons a file could not be read go, if anywhere.</param>
    public SettingsFile(PlayerFolder folder, PlayerSettings settings, JsonLinesLogger? log = null)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(settings);

        _folder = folder;
        _settings = settings;
        _log = log;
        _path = folder.File(Name);
        _whileItIsWritten = folder.File(NameWhileItIsWritten);
        _keptAside = folder.File(NameWhenItIsKeptAside);

        ReadWhatTheFileHolds();

        _thread = new Thread(WriteSavesUntilStopped)
        {
            IsBackground = true,
            Name = "economicon:settings-file",
        };
        _thread.Start();
    }

    /// <summary>How many saves have reached the file since this was opened.</summary>
    public int SavesWritten => Volatile.Read(ref _written);

    /// <summary>
    /// The managed id of the thread that wrote the last save, which a test compares with its own to see that
    /// no file was touched where the setting was set.
    /// </summary>
    public int ThreadThatWroteTheLastSave => Volatile.Read(ref _threadThatWrote);

    /// <summary>
    /// Hands every set made since the last save to the write thread as one file, and returns at once:
    /// nothing here touches a file. Returns false, and hands over nothing, where nothing has been set.
    /// </summary>
    /// <exception cref="IOException">A save before this one could not be written.</exception>
    /// <exception cref="ObjectDisposedException">The file has been closed; nothing more can be saved to it.</exception>
    public bool SaveAnyChange()
    {
        // What a save before this one ran into is thrown before the change is taken, so a disk that refused
        // one save does not swallow the change as well: the next save writes the whole file again.
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_stopping, this);
            ThrowAnyFailure();
        }

        if (!_settings.TakeAnyChange())
        {
            return false;
        }

        var bytes = TheFilesBytes();
        lock (_gate)
        {
            _pending = bytes;
            Monitor.PulseAll(_gate);
        }

        return true;
    }

    /// <summary>
    /// Puts what the file held into every setting declared since it was read, and says how many it reached.
    /// A game calls this once its content has loaded: a mod declares its settings as its module registers,
    /// and the engine's own language setting is declared over the languages the packs brought, so neither
    /// exists while the file is being read. What still belongs to nothing is left in the file.
    /// </summary>
    /// <returns>How many settings took a value the file was holding for them.</returns>
    public int ReadWhatIsNowDeclared()
    {
        var placed = 0;
        foreach (var (id, kept) in _notDeclaredYet.OrderBy(static held => held.Key).ToArray())
        {
            if (!_settings.TryFind(id, out var slot))
            {
                continue;
            }

            _notDeclaredYet.Remove(id);
            var refusal = NowThatItIsDeclared(slot, kept);
            if (refusal is null)
            {
                placed++;
            }
            else
            {
                SayTheSettingWasNotRead(refusal);
            }
        }

        return placed;
    }

    /// <summary>Waits until the save in flight is on disk.</summary>
    /// <exception cref="IOException">The save could not be written.</exception>
    public void WaitForTheSave()
    {
        lock (_gate)
        {
            while (_pending is not null && _failure is null)
            {
                Monitor.Wait(_gate);
            }

            ThrowAnyFailure();
        }
    }

    /// <summary>Finishes the save in flight, so no file is left half written, and stops the thread.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            while (_pending is not null && _failure is null)
            {
                Monitor.Wait(_gate);
            }

            _stopping = true;
            Monitor.PulseAll(_gate);
        }

        _thread.Join();
    }

    // Must be called holding the gate. A failure is reported to one caller and then forgotten: a disk that
    // refused one save is not a reason to stop saving for the rest of the run.
    private void ThrowAnyFailure()
    {
        var failure = _failure;
        if (failure is not null)
        {
            _failure = null;
            throw failure;
        }
    }

    // The write thread: one save at a time, until it is disposed. It never throws: an exception on it would
    // take the process down, so what the file system said is left for the next save or wait to throw on the
    // thread that asked for it.
    private void WriteSavesUntilStopped()
    {
        while (true)
        {
            byte[] writing;
            lock (_gate)
            {
                while (!_stopping && _pending is null)
                {
                    Monitor.Wait(_gate);
                }

                if (_stopping)
                {
                    return;
                }

                writing = _pending!;
            }

            var failure = WriteOneSave(writing);
            lock (_gate)
            {
                // A save handed over while this one was being written is still waiting: only the bytes just
                // written are taken off the slot.
                if (ReferenceEquals(_pending, writing))
                {
                    _pending = null;
                }

                _failure = failure;
                if (failure is null)
                {
                    _written++;
                    Volatile.Write(ref _threadThatWrote, Environment.CurrentManagedThreadId);
                }

                Monitor.PulseAll(_gate);
            }
        }
    }

    private IOException? WriteOneSave(byte[] bytes)
    {
        try
        {
            Directory.CreateDirectory(_folder.Path);
            File.WriteAllBytes(_whileItIsWritten, bytes);

            // The rename is the one step that publishes the save: until it takes, the file the next run
            // reads is the whole one the last save left.
            File.Move(_whileItIsWritten, _path, overwrite: true);
            return null;
        }
        catch (IOException failed)
        {
            return Failure(failed);
        }
        catch (UnauthorizedAccessException failed)
        {
            return Failure(failed);
        }
    }

    private IOException Failure(Exception failed) =>
        new($"Could not write the player settings file {_path}: {failed.Message}", failed);

    // The whole file as it will be on disk, built on the thread that asked for the save: the settings in the
    // order they were declared, each as the kind it was declared as, so one file reads the same every run.
    private byte[] TheFilesBytes()
    {
        using var bytes = new MemoryStream();
        using (var writer = new Utf8JsonWriter(bytes, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("formatVersion", Format);
            writer.WriteStartObject("settings");
            for (var row = 0; row < _settings.Count; row++)
            {
                var slot = _settings.SlotAt(row);
                var value = _settings.ValueAt(row);
                if (slot.Kind == SettingKind.Whole)
                {
                    writer.WriteNumber(slot.Id.ToString(), value);
                }
                else
                {
                    writer.WriteString(slot.Id.ToString(), slot.Options[(int)value]);
                }
            }

            WriteWhateverIsDeclaredNowhere(writer);
            writer.WriteEndObject();
            WriteAnyReboundKeys(writer);
            writer.WriteEndObject();
        }

        return bytes.ToArray();
    }

    // What the file held for settings nothing declares even now, written back as it came in and sorted by ID
    // so one file comes out the same way every time. This is what keeps a missing mod's choices.
    private void WriteWhateverIsDeclaredNowhere(Utf8JsonWriter writer)
    {
        foreach (var (id, kept) in _notDeclaredYet.OrderBy(static held => held.Key))
        {
            if (kept.Number is { } number)
            {
                writer.WriteNumber(id.ToString(), number);
            }
            else
            {
                writer.WriteString(id.ToString(), kept.Option);
            }
        }
    }

    // The player's own keys, sorted by action, so one run's rebindings come out the same way every time.
    private void WriteAnyReboundKeys(Utf8JsonWriter writer)
    {
        var started = false;
        foreach (var (action, key) in _settings.ReboundKeys)
        {
            if (!started)
            {
                writer.WriteStartObject(BindingsGroup);
                started = true;
            }

            writer.WriteString(action.ToString(), Enum.GetName(key));
        }

        if (started)
        {
            writer.WriteEndObject();
        }
    }
}
