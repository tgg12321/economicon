// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Economicon.Platform;

/// <summary>
/// The text that injected text events point at. An SDL text event carries a pointer rather than the text
/// itself, and SDL frees only the pointers it allocated for itself, so an injected event's text has to live
/// somewhere of ours from the push until the pump has copied it out of the event. A slot is claimed by an
/// injection and comes back when the pump reads it (work/m5-keyboard-text-entry/progress.md, T1).
/// </summary>
internal sealed unsafe class InjectedText
{
    // One bit of _taken each. Thirty-two text events may be waiting for the pump at once, and a host pumps
    // every frame; 512 bytes is twice what the 256-character field limit of this goal can hold in UTF-8.
    private const int Slots = 32;
    private const int SlotBytes = 512;

    // Pinned, so the pointer an event carries stays good for as long as the App that owns the arena lives and
    // nothing has to be freed by hand.
    private readonly byte[] _pinned = GC.AllocateUninitializedArray<byte>(Slots * SlotBytes, pinned: true);

    private readonly byte* _bytes;

    private uint _taken;

    internal InjectedText() =>
        _bytes = (byte*)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(_pinned));

    /// <summary>Copies the text into a free slot as the C string SDL reads, and returns where it went.</summary>
    /// <exception cref="PlatformException">It does not fit a slot, or every slot is waiting for the pump.</exception>
    internal byte* Claim(string text)
    {
        // One byte over for the terminator SDL reads the text up to.
        var bytes = Encoding.UTF8.GetByteCount(text);
        if (bytes >= SlotBytes)
        {
            throw new PlatformException(
                $"Injected text of {bytes} bytes does not fit a text slot of {SlotBytes} bytes.");
        }

        var slot = ClaimASlot();
        var at = _bytes + (slot * SlotBytes);
        var written = Encoding.UTF8.GetBytes(text, new Span<byte>(at, SlotBytes - 1));
        at[written] = 0;
        return at;
    }

    /// <summary>
    /// Gives back the slot the text was in, now that the pump has copied it. A pointer from anywhere else -
    /// SDL's own text, which SDL frees itself - is left alone.
    /// </summary>
    internal void Release(byte* text)
    {
        var offset = text - _bytes;
        if (offset < 0 || offset >= Slots * SlotBytes)
        {
            return;
        }

        Interlocked.And(ref _taken, ~(1u << (int)(offset / SlotBytes)));
    }

    // Injection may be done from any thread while the pump gives slots back on its own, so the two agree
    // through the one word rather than a lock a frame could wait on.
    private int ClaimASlot()
    {
        while (true)
        {
            var taken = Volatile.Read(ref _taken);
            var free = ~taken;
            if (free == 0)
            {
                throw new PlatformException(
                    $"All {Slots} injected text slots are still waiting for the pump: run a frame before injecting more text.");
            }

            var slot = BitOperations.TrailingZeroCount(free);
            if (Interlocked.CompareExchange(ref _taken, taken | (1u << slot), taken) == taken)
            {
                return slot;
            }
        }
    }
}
