using System.Runtime.InteropServices;

namespace PdfPixel.Diagnostics;

/// <summary>
/// The private committed memory of this process read from its address space: the managed heap (the pages committed in
/// the garbage collector's reservation) and every other private allocation, grouped by the reservation it belongs to;
/// with the bytes the process heaps report committed, which are not a part of either that the address space tells.
/// </summary>
public sealed class ProcessMemory
{
    private const uint MemCommit = 0x1000;
    private const uint MemPrivate = 0x20000;
    private const long GarbageCollectorReservationMinimum = 1L << 32;
    private const double BytesPerMegabyte = 1024.0 * 1024.0;

    private ProcessMemory(long managedBytes, long heapBytes, Dictionary<nint, long> otherAllocations)
    {
        ManagedBytes = managedBytes;
        HeapBytes = heapBytes;
        OtherAllocations = otherAllocations;
    }

    /// <summary>
    /// Gets the bytes committed in the garbage collector's reservation.
    /// </summary>
    public long ManagedBytes { get; }

    /// <summary>
    /// Gets the bytes the process heaps report committed.
    /// </summary>
    public long HeapBytes { get; }

    /// <summary>
    /// Gets the bytes committed in every private reservation but the managed heap's, by the reservation's base address.
    /// </summary>
    public Dictionary<nint, long> OtherAllocations { get; }

    /// <summary>
    /// Gets the bytes committed in every private reservation but the managed heap's.
    /// </summary>
    public long OtherBytes => OtherAllocations.Values.Sum();

    /// <summary>
    /// Reads the address space of this process.
    /// </summary>
    public static ProcessMemory Read()
    {
        Dictionary<nint, long> reservationSizes = [];
        Dictionary<nint, long> committedByReservation = [];
        nint address = 0;

        while (VirtualQuery(address, out MemoryBasicInformation information, (nuint)Marshal.SizeOf<MemoryBasicInformation>()) != 0)
        {
            long regionSize = (long)information.RegionSize;

            if (information.Type == MemPrivate)
            {
                reservationSizes.TryGetValue(information.AllocationBase, out long reservationSize);
                reservationSizes[information.AllocationBase] = reservationSize + regionSize;

                if (information.State == MemCommit)
                {
                    committedByReservation.TryGetValue(information.AllocationBase, out long committed);
                    committedByReservation[information.AllocationBase] = committed + regionSize;
                }
            }

            nint next = information.BaseAddress + (nint)regionSize;

            if (next <= address)
            {
                break;
            }

            address = next;
        }

        long managedBytes = 0;
        Dictionary<nint, long> otherAllocations = [];

        foreach (KeyValuePair<nint, long> reservation in committedByReservation)
        {
            if (reservationSizes[reservation.Key] >= GarbageCollectorReservationMinimum)
            {
                managedBytes += reservation.Value;
            }
            else
            {
                otherAllocations.Add(reservation.Key, reservation.Value);
            }
        }

        return new ProcessMemory(managedBytes, ReadHeapBytes(), otherAllocations);
    }

    /// <summary>
    /// Returns the allocations of this reading that are new or grew since <paramref name="previous"/>, largest change
    /// first, at most <paramref name="count"/> of them.
    /// </summary>
    public string DescribeGrowth(ProcessMemory previous, int count)
    {
        List<KeyValuePair<nint, long>> changes = [];

        foreach (KeyValuePair<nint, long> allocation in OtherAllocations)
        {
            previous.OtherAllocations.TryGetValue(allocation.Key, out long previousBytes);

            if (allocation.Value != previousBytes)
            {
                changes.Add(new KeyValuePair<nint, long>(allocation.Key, allocation.Value - previousBytes));
            }
        }

        foreach (KeyValuePair<nint, long> allocation in previous.OtherAllocations)
        {
            if (!OtherAllocations.ContainsKey(allocation.Key))
            {
                changes.Add(new KeyValuePair<nint, long>(allocation.Key, -allocation.Value));
            }
        }

        IEnumerable<string> largest = changes
            .OrderByDescending(change => Math.Abs(change.Value))
            .Take(count)
            .Select(change => $"{change.Key:X}:{change.Value / BytesPerMegabyte:+0.0;-0.0} ({SizeOf(change.Key) / BytesPerMegabyte:F1})");

        return $"{changes.Count} allocations changed [{string.Join(", ", largest)}]";
    }

    /// <summary>
    /// Returns the bytes the allocation at <paramref name="allocationBase"/> has committed in this reading, 0 when it is
    /// gone.
    /// </summary>
    public long SizeOf(nint allocationBase)
    {
        OtherAllocations.TryGetValue(allocationBase, out long bytes);

        return bytes;
    }

    private static long ReadHeapBytes()
    {
        uint heapCount = GetProcessHeaps(0, null);
        var heaps = new nint[heapCount];
        heapCount = GetProcessHeaps(heapCount, heaps);
        long committed = 0;

        foreach (nint heap in heaps.Take((int)heapCount))
        {
            HeapSummaryInformation summary = new() { Size = (uint)Marshal.SizeOf<HeapSummaryInformation>() };

            if (HeapSummary(heap, 0, ref summary))
            {
                committed += (long)summary.Committed;
            }
        }

        return committed;
    }

    [DllImport("kernel32.dll")]
    private static extern nuint VirtualQuery(nint address, out MemoryBasicInformation buffer, nuint length);

    [DllImport("kernel32.dll")]
    private static extern uint GetProcessHeaps(uint numberOfHeaps, [Out] nint[]? processHeaps);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool HeapSummary(nint heap, uint flags, ref HeapSummaryInformation summary);

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryBasicInformation
    {
        public nint BaseAddress;
        public nint AllocationBase;
        public uint AllocationProtect;
        public ushort PartitionId;
        public nuint RegionSize;
        public uint State;
        public uint Protect;
        public uint Type;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HeapSummaryInformation
    {
        public uint Size;
        public nuint Allocated;
        public nuint Committed;
        public nuint Reserved;
        public nuint MaximumReserve;
    }

    /// <inheritdoc />
    public override string ToString()
        => $"managed heap {ManagedBytes / BytesPerMegabyte:F1} MB, other private {OtherBytes / BytesPerMegabyte:F1} MB "
            + $"in {OtherAllocations.Count} allocations, process heaps report {HeapBytes / BytesPerMegabyte:F1} MB";
}
