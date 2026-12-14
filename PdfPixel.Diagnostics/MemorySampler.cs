using PdfPixel.Memory;
using System.Diagnostics;
using System.Globalization;
using System.Runtime;
using System.Text;

namespace PdfPixel.Diagnostics;

/// <summary>
/// Records the memory of this process while a workload runs: the private memory, the managed heap, garbage included,
/// and the memory pool's statistics at a fixed interval, and what is alive after every full collection, the only
/// collection that looks at every generation and the large object heap. It keeps the peaks since the last interval was
/// taken and since it started too: memory that rises between two log lines and falls again is churn the lines
/// themselves never show.
/// </summary>
public sealed class MemorySampler : IDisposable
{
    private const int SampleMilliseconds = 10;

    private const double BytesPerMegabyte = 1024.0 * 1024.0;

    private const int LargeObjectHeapGeneration = 3;

    private readonly List<MemorySample> _samples = [];
    private readonly List<FullCollection> _fullCollections = [];
    private readonly CancellationTokenSource _cancellation = new();
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
    private readonly PdfMemoryPool _memoryPool;
    private readonly Task _samplingTask;
    private readonly object _locker = new();
    private long _intervalPrivatePeak;
    private long _intervalManagedPeak;
    private long _runPrivatePeak;
    private long _runManagedPeak;
    private long _lastPrivate;
    private long _lastBlockingIndex;
    private long _lastBackgroundIndex;

    private MemorySampler(PdfMemoryPool memoryPool)
    {
        _memoryPool = memoryPool;
        _lastBlockingIndex = GC.GetGCMemoryInfo(GCKind.FullBlocking).Index;
        _lastBackgroundIndex = GC.GetGCMemoryInfo(GCKind.Background).Index;
        _samplingTask = Task.Run(Sample);
    }

    /// <summary>
    /// Starts recording, <paramref name="memoryPool"/>'s statistics included.
    /// </summary>
    public static MemorySampler Start(PdfMemoryPool memoryPool) => new(memoryPool);

    /// <summary>
    /// Stops recording, collects the whole heap compacted, records what is alive after it as what the run retained,
    /// prints the summary and writes the records to <paramref name="outputDirectory"/>.
    /// </summary>
    public void Finish(string outputDirectory)
    {
        Stop();

        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
        FullCollection retained = CreateFullCollection(GC.GetGCMemoryInfo(GCKind.FullBlocking), "retained");
        // TODO: temporary probe for the issue17190 retained-memory investigation, remove when done.
        GCMemoryInfo probeInfo = GC.GetGCMemoryInfo(GCKind.FullBlocking);
        Console.WriteLine($"PROBE after compacting full GCs: private {ReadPrivateBytes() / 1048576.0:F1} MB, GC committed {probeInfo.TotalCommittedBytes / 1048576.0:F1} MB, heap size {probeInfo.HeapSizeBytes / 1048576.0:F1} MB");
        System.Threading.Thread.Sleep(5000);
        Console.WriteLine($"PROBE 5 s later: private {ReadPrivateBytes() / 1048576.0:F1} MB, GC committed {GC.GetGCMemoryInfo().TotalCommittedBytes / 1048576.0:F1} MB");

        for (int probeIndex = 1; probeIndex <= 20; probeIndex++)
        {
            GC.Collect();
            System.Threading.Thread.Sleep(200);

            if (probeIndex % 5 == 0)
            {
                Console.WriteLine($"PROBE after {probeIndex} more full GCs: private {ReadPrivateBytes() / 1048576.0:F1} MB");
            }
        }

        string samplesPath = Path.Combine(outputDirectory, "memory-samples.csv");
        string collectionsPath = Path.Combine(outputDirectory, "memory-full-collections.csv");
        WriteSamples(samplesPath);
        WriteFullCollections(collectionsPath, retained);
        PrintSummary(retained, samplesPath, collectionsPath);
    }

    /// <summary>
    /// Returns the private memory now and the peaks since the last call, or since the start, and starts a new interval.
    /// </summary>
    public string TakeIntervalPeak()
    {
        RecordPeaks(ReadPrivateBytes(), GC.GetTotalMemory(forceFullCollection: false));

        lock (_locker)
        {
            string description = DescribePeaks(_intervalPrivatePeak, _intervalManagedPeak);
            _intervalPrivatePeak = 0;
            _intervalManagedPeak = 0;

            return description;
        }
    }

    /// <summary>
    /// Returns the private memory now and the peaks since the start.
    /// </summary>
    public string DescribeRunPeak()
    {
        RecordPeaks(ReadPrivateBytes(), GC.GetTotalMemory(forceFullCollection: false));

        lock (_locker)
        {
            return DescribePeaks(_runPrivatePeak, _runManagedPeak);
        }
    }

    private static long ReadPrivateBytes()
    {
        using Process process = Process.GetCurrentProcess();

        return process.PrivateMemorySize64;
    }

    private void Stop()
    {
        _cancellation.Cancel();
        _samplingTask.Wait();
    }

    private void Sample()
    {
        using Process process = Process.GetCurrentProcess();

        while (!_cancellation.IsCancellationRequested)
        {
            process.Refresh();
            long privateBytes = process.PrivateMemorySize64;
            long managedBytes = GC.GetTotalMemory(forceFullCollection: false);
            _samples.Add(new MemorySample(_stopwatch.Elapsed.TotalMilliseconds, privateBytes, managedBytes, _memoryPool.GetStatistics()));
            RecordPeaks(privateBytes, managedBytes);

            _lastBlockingIndex = RecordFullCollection(GCKind.FullBlocking, _lastBlockingIndex, "blocking");
            _lastBackgroundIndex = RecordFullCollection(GCKind.Background, _lastBackgroundIndex, "background");

            _cancellation.Token.WaitHandle.WaitOne(SampleMilliseconds);
        }
    }

    // A full collection that ran between two samples is still the last one of its kind the runtime reports, so it is
    // recorded when its index differs from the last one recorded; a second one of the same kind within one interval
    // is missed. Returns the index of the last collection of the kind.
    private long RecordFullCollection(GCKind kind, long lastIndex, string kindName)
    {
        GCMemoryInfo info = GC.GetGCMemoryInfo(kind);

        if (info.Index != lastIndex)
        {
            _fullCollections.Add(CreateFullCollection(info, kindName));
        }

        return info.Index;
    }

    private FullCollection CreateFullCollection(in GCMemoryInfo info, string kindName)
    {
        GCGenerationInfo largeObjectHeap = info.GenerationInfo[LargeObjectHeapGeneration];

        return new FullCollection(
            _stopwatch.Elapsed.TotalMilliseconds,
            info.Index,
            kindName,
            info.HeapSizeBytes - info.FragmentedBytes,
            info.FragmentedBytes,
            largeObjectHeap.SizeAfterBytes - largeObjectHeap.FragmentationAfterBytes,
            largeObjectHeap.FragmentationAfterBytes);
    }

    private void WriteSamples(string path)
    {
        StringBuilder builder = new();
        builder.AppendLine("milliseconds,private_mb,managed_with_garbage_mb,pool_held_mb,pool_arrays,pool_rented_mb,pool_peak_since_trim_mb,pool_allocated_mb,pool_dropped_mb,pool_trims");

        foreach (MemorySample sample in _samples)
        {
            PdfMemoryPoolStatistics pool = sample.Pool;

            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"{sample.Milliseconds:F0},{ToMegabytes(sample.PrivateBytes):F1},{ToMegabytes(sample.ManagedBytes):F1},{ToMegabytes(pool.HeldBytes):F1},{pool.ArrayCount},{ToMegabytes(pool.RentedBytes):F1},{ToMegabytes(pool.PeakRentedBytes):F1},{ToMegabytes(pool.AllocatedBytes):F1},{ToMegabytes(pool.DroppedBytes):F1},{pool.TrimCount}"));
        }

        File.WriteAllText(path, builder.ToString());
    }

    private void WriteFullCollections(string path, FullCollection retained)
    {
        StringBuilder builder = new();
        builder.AppendLine("milliseconds,index,kind,live_mb,fragmentation_mb,large_object_heap_live_mb,large_object_heap_fragmentation_mb");

        foreach (FullCollection collection in _fullCollections.Append(retained))
        {
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"{collection.Milliseconds:F0},{collection.Index},{collection.Kind},{ToMegabytes(collection.LiveBytes):F1},{ToMegabytes(collection.FragmentedBytes):F1},{ToMegabytes(collection.LargeObjectHeapLiveBytes):F1},{ToMegabytes(collection.LargeObjectHeapFragmentedBytes):F1}"));
        }

        File.WriteAllText(path, builder.ToString());
    }

    private void PrintSummary(FullCollection retained, string samplesPath, string collectionsPath)
    {
        Console.WriteLine($"Private memory peaked at {ToMegabytes(_samples.Max(static sample => sample.PrivateBytes)):F1} MB, the managed heap with its garbage at {ToMegabytes(_samples.Max(static sample => sample.ManagedBytes)):F1} MB, sampled every {SampleMilliseconds} ms");

        if (_fullCollections.Count > 0)
        {
            Console.WriteLine($"Alive after the {_fullCollections.Count} full collection(s): at most {ToMegabytes(_fullCollections.Max(static collection => collection.LiveBytes)):F1} MB, of it {ToMegabytes(_fullCollections.Max(static collection => collection.LargeObjectHeapLiveBytes)):F1} MB on the large object heap");
        }

        Console.WriteLine($"Retained at the end: {ToMegabytes(retained.LiveBytes):F1} MB alive, of it {ToMegabytes(retained.LargeObjectHeapLiveBytes):F1} MB on the large object heap");
        Console.WriteLine($"Records written to {samplesPath} and {collectionsPath}");
    }

    private void RecordPeaks(long privateBytes, long managedBytes)
    {
        lock (_locker)
        {
            _intervalPrivatePeak = Math.Max(_intervalPrivatePeak, privateBytes);
            _intervalManagedPeak = Math.Max(_intervalManagedPeak, managedBytes);
            _runPrivatePeak = Math.Max(_runPrivatePeak, privateBytes);
            _runManagedPeak = Math.Max(_runManagedPeak, managedBytes);
            _lastPrivate = privateBytes;
        }
    }

    private string DescribePeaks(long privatePeak, long managedPeak)
    {
        return $"private now {ToMegabytes(_lastPrivate):F1} MB, peak private {ToMegabytes(privatePeak):F1} MB, "
            + $"managed with garbage {ToMegabytes(managedPeak):F1} MB";
    }

    private static double ToMegabytes(long bytes) => bytes / BytesPerMegabyte;

    private readonly record struct MemorySample(double Milliseconds, long PrivateBytes, long ManagedBytes, PdfMemoryPoolStatistics Pool);

    private readonly record struct FullCollection(
        double Milliseconds,
        long Index,
        string Kind,
        long LiveBytes,
        long FragmentedBytes,
        long LargeObjectHeapLiveBytes,
        long LargeObjectHeapFragmentedBytes);

    /// <inheritdoc />
    public void Dispose()
    {
        Stop();
        _cancellation.Dispose();
    }
}
