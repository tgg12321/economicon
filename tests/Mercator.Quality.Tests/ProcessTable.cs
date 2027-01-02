// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Mercator.Quality.Tests;

/// <summary>The processes of a Windows PC at one moment, each with the one that started it.</summary>
internal sealed partial class ProcessTable
{
    private const uint EveryProcess = 0x2;
    private const int ProcessIdsUsingTheFile = 47;
    private const int MostHolders = 1000;

    private readonly Dictionary<int, Entry> _processes = [];

    private ProcessTable()
    {
        using var snapshot = new SafeFileHandle(CreateToolhelp32Snapshot(EveryProcess, 0), ownsHandle: true);
        var entry = new Entry { Size = Marshal.SizeOf<Entry>() };
        for (var more = Process32First(snapshot, ref entry); more; more = Process32Next(snapshot, ref entry))
        {
            _processes[entry.Id] = entry;
        }
    }

    public static ProcessTable Now() => new();

    public string StartedBelow(int ancestor) =>
        Named(_processes.Keys.Where(id => id != ancestor && IsBelow(id, ancestor)));

    public string Named(IEnumerable<int> ids) =>
        string.Join(", ", ids.Select(id => $"{NameOf(id)} (started by {NameOf(ParentOf(id))})")) is { Length: > 0 } named
            ? named
            : "none";

    /// <summary>Ends whatever read is waiting on <paramref name="pipe"/>: Windows answers nothing about it before.</summary>
    public static unsafe int[] HoldersOfTheOtherEndOf(SafeFileHandle pipe)
    {
        CancelIoEx(pipe, 0);
        var answer = new nint[MostHolders + 1];
        fixed (nint* start = answer)
        {
            var refused = NtQueryInformationFile(
                pipe, out _, start, answer.Length * sizeof(nint), ProcessIdsUsingTheFile);
            return refused == 0
                ? [.. answer.Skip(1).Take(*(int*)start).Select(id => (int)id)]
                : throw new InvalidOperationException($"Windows did not say who holds the pipe: 0x{refused:x8}.");
        }
    }

    private bool IsBelow(int id, int ancestor)
    {
        var visited = new HashSet<int>();
        while (id != ancestor && visited.Add(id))
        {
            id = ParentOf(id);
        }

        return id == ancestor;
    }

    private int ParentOf(int id) => _processes.TryGetValue(id, out var process) ? process.ParentId : 0;

    private unsafe string NameOf(int id) =>
        _processes.TryGetValue(id, out var process) ? $"{new string(process.Name)} {id}" : $"{id}, which has ended";

    [LibraryImport("kernel32", SetLastError = true)]
    private static partial nint CreateToolhelp32Snapshot(uint kinds, int process);

    [LibraryImport("kernel32", EntryPoint = "Process32FirstW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool Process32First(SafeFileHandle snapshot, ref Entry entry);

    [LibraryImport("kernel32", EntryPoint = "Process32NextW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool Process32Next(SafeFileHandle snapshot, ref Entry entry);

    [LibraryImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CancelIoEx(SafeFileHandle file, nint operation);

    [LibraryImport("ntdll")]
    private static unsafe partial int NtQueryInformationFile(
        SafeFileHandle file, out StatusBlock status, nint* answer, int length, int kind);

    [StructLayout(LayoutKind.Sequential)]
    private struct StatusBlock
    {
        public nint Status;
        public nint Length;
    }

    /// <summary>PROCESSENTRY32W.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct Entry
    {
        public int Size;
        public int Usage;
        public int Id;
        public nint Heap;
        public int Module;
        public int Threads;
        public int ParentId;
        public int BasePriority;
        public int Flags;
        public fixed char Name[260];
    }
}
