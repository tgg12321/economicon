// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Persistence;
using Economicon.Session;
using Economicon.Sim;
using IdleGame.Presentation;

namespace IdleGame.Run;

/// <summary>
/// Where a player's saved games live and what each slot holds. A slot is one file of the engine's own save
/// format, so a slot is listed for the cost of the first bytes of its file, with no world built and nothing
/// restored (docs/formats/save-file.md).
/// </summary>
/// <remarks>
/// A slot's file is only ever replaced whole. A save is written to a file of its own beside the slot, pushed
/// to the disk and then moved onto the slot, which is one change to the folder: a program killed at any
/// moment leaves either the save that was already there or the new one, never half of either. The file left
/// behind by a write that never finished is not a slot and is never read as one
/// (work/m7-idle-game/progress.md, T4).
/// </remarks>
internal sealed class SaveSlots
{
    /// <summary>
    /// How many slots a game has. Four: the one the game saves itself in on its own timer and three a player
    /// chooses, which is enough to keep a game to come back to beside one being played without a screen of
    /// slots to scroll (work/m7-idle-game/goal.md, *Agents decide*).
    /// </summary>
    public const int SlotCount = 4;

    /// <summary>The slot the game's own timer writes, which a player never has to choose.</summary>
    public const int TimerSlot = 0;

    /// <summary>
    /// The first of the three slots a player chooses, which is where a press on the save button puts the
    /// game when the line names no slot: the timer's own slot is overwritten whenever the game saves itself,
    /// so a save by hand never goes there unless it was asked for.
    /// </summary>
    public const int FirstChosenSlot = TimerSlot + 1;

    /// <summary>
    /// What is added to a slot's file name while a save is being written to it. The file sits beside the
    /// slot so that moving it onto the slot stays within one folder, which is what makes the move one change
    /// to the folder rather than a copy.
    /// </summary>
    public const string WhileItIsWritten = ".writing";

    // The game's saves live under the engine's name and the game's, as a game on this engine keeps its own
    // data: Economicon/IdleGame/saves below whatever the system calls a program's data folder.
    private const string EngineFolder = "Economicon";
    private const string GameFolder = "IdleGame";
    private const string SavesFolder = "saves";

    /// <summary>The slots in <paramref name="folder"/>, which is made when the first save is written.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="folder"/> is null.</exception>
    public SaveSlots(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        Folder = folder;
    }

    /// <summary>
    /// Where saves live on this system when nothing else is asked for. One call and no test of which system
    /// this is: .NET maps a program's own data folder to the place each system keeps it - the local
    /// application data folder on Windows, the data folder the desktop specification names on Linux
    /// (<c>XDG_DATA_HOME</c>, or <c>~/.local/share</c> where it is unset) and Application Support on macOS
    /// (work/m7-idle-game/progress.md, T4).
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The system named no data folder, which is a machine this game cannot save on at all, so it says so
    /// rather than writing saves somewhere a player will never find them.
    /// </exception>
    public static string DefaultFolder
    {
        get
        {
            var data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (data.Length == 0)
            {
                throw new InvalidOperationException(
                    "This system names no folder for a program's own data, so the game has nowhere to save. "
                    + "Name a folder with --saves.");
            }

            return Path.Combine(data, EngineFolder, GameFolder, SavesFolder);
        }
    }

    /// <summary>The folder these slots live in.</summary>
    public string Folder { get; }

    /// <summary>The file slot <paramref name="slot"/> is kept in.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such slot.</exception>
    public string FileOf(int slot)
    {
        ThrowIfNoSuchSlot(slot);
        return Path.Combine(Folder, string.Create(CultureInfo.InvariantCulture, $"slot-{slot}.esav"));
    }

    /// <summary>
    /// Writes a save to <paramref name="slot"/> through <paramref name="writeTheSave"/>, replacing whatever
    /// was there whole. Called on the thread that saves and never on the one that draws: it opens a file,
    /// writes a whole world and waits for the disk.
    /// </summary>
    /// <param name="slot">The slot the save goes to.</param>
    /// <param name="writeTheSave">
    /// Writes the save's bytes into the stream it is handed, which is <see cref="SaveWriter.Write"/> for a
    /// game's own save. What it throws is thrown on, with the slot left as it was.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="writeTheSave"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">There is no such slot.</exception>
    public void Write(int slot, Action<Stream> writeTheSave)
    {
        ArgumentNullException.ThrowIfNull(writeTheSave);
        ThrowIfNoSuchSlot(slot);
        Directory.CreateDirectory(Folder);
        var file = FileOf(slot);
        var writing = file + WhileItIsWritten;
        try
        {
            using (var save = new FileStream(writing, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                writeTheSave(save);

                // To the disk and not only to the operating system's buffers: a move is a change to the
                // folder, and a folder that names bytes the disk never received is a slot that loads as a
                // save cut short after a power cut.
                save.Flush(flushToDisk: true);
            }

            File.Move(writing, file, overwrite: true);
        }
        catch
        {
            // The slot itself was never touched, so only the file the save was going into has to go. A
            // delete that fails changes nothing: the file is not a slot and the next save overwrites it.
            TryDelete(writing);
            throw;
        }
    }

    /// <summary>
    /// What every slot holds, in slot order, read off the head of each file: the tick the game was at, when
    /// the file was written and how big it is, or what is wrong with a file that is not a save of this game.
    /// Nothing is restored and no world is built.
    /// </summary>
    public SavedSlot[] List()
    {
        var listed = new SavedSlot[SlotCount];
        for (var slot = 0; slot < listed.Length; slot++)
        {
            listed[slot] = Listed(slot);
        }

        return listed;
    }

    /// <summary>
    /// What one slot holds, read off the head of its file: the tick the game was at, when the file was
    /// written and how big it is, or what is wrong with a file that is not a save of this game. When it was
    /// written is what says how long a game carried on from it was put down for.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such slot.</exception>
    public SavedSlot Listed(int slot)
    {
        ThrowIfNoSuchSlot(slot);
        return Read(slot);
    }

    /// <summary>
    /// Restores the save in <paramref name="slot"/> into <paramref name="into"/> and answers what was wrong
    /// with it, or null where it loaded. Called on the thread that owns the world, between two ticks.
    /// </summary>
    /// <remarks>
    /// A save is untrusted input wherever it came from (design section 8): a file cut short, damaged, or
    /// saved by another game is refused with a message naming the slot and what is wrong, and the world is
    /// left exactly as it was, because the engine checks a save against the world before it writes any store
    /// (<see cref="SaveReader.Load"/>). The program says so and plays on.
    /// </remarks>
    /// <param name="slot">The slot the save is read from.</param>
    /// <param name="into">The world the save is restored into.</param>
    /// <param name="session">
    /// The session that was playing the saved world, for the caller to give its own session back
    /// (<see cref="PlaySession.RestoreFrom"/>), or null where the save holds none or was refused. A world
    /// restored without it would be a tick ahead of the session playing it.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="into"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">There is no such slot.</exception>
    public string? Load(int slot, World into, out SaveSession? session)
    {
        ArgumentNullException.ThrowIfNull(into);
        ThrowIfNoSuchSlot(slot);
        session = null;
        var file = FileOf(slot);
        if (!File.Exists(file))
        {
            return string.Create(CultureInfo.InvariantCulture, $"Slot {slot} holds no save.");
        }

        try
        {
            using var read = File.OpenRead(file);
            session = SaveReader.Load(read, into, new SaveReadLimits()).Session;
            return null;
        }
        catch (ByteFormatException notASave)
        {
            return string.Create(CultureInfo.InvariantCulture, $"Slot {slot} is not a save of this game: {notASave.Message}");
        }
        catch (InvalidOperationException notThisWorld)
        {
            return $"Slot {slot} is not a save of this game: {notThisWorld.Message}";
        }
        catch (IOException cannotRead)
        {
            return $"Slot {slot} cannot be read: {cannotRead.Message}";
        }
    }

    private SavedSlot Read(int slot)
    {
        var file = new FileInfo(FileOf(slot));
        if (!file.Exists)
        {
            return new SavedSlot(slot, Tick: null, WrittenAt: null, Bytes: 0, Refused: null);
        }

        var writtenAt = new DateTimeOffset(file.LastWriteTimeUtc, TimeSpan.Zero);
        try
        {
            using var read = file.OpenRead();
            var metadata = SaveReader.ReadMetadata(read, new SaveReadLimits());
            return new SavedSlot(slot, metadata.Tick, writtenAt, file.Length, Refused: null);
        }
        catch (ByteFormatException notASave)
        {
            // A save is untrusted input wherever it came from (design section 8), so a slot a player copied
            // in, a cloud sync half-finished or another game wrote is a slot that says what is wrong with
            // it, and the game plays on.
            return new SavedSlot(
                slot, Tick: null, writtenAt, file.Length, $"Slot {slot} is not a save of this game: {notASave.Message}");
        }
        catch (IOException cannotRead)
        {
            return new SavedSlot(slot, Tick: null, writtenAt, file.Length, $"Slot {slot} cannot be read: {cannotRead.Message}");
        }
    }

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void ThrowIfNoSuchSlot(int slot)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slot);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(slot, SlotCount);
    }
}
