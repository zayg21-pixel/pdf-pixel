using PdfPixel.Diagnostics;
using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.PdfPanel;
using PdfPixel.PdfPanel.Forms;
using PdfPixel.PdfPanel.Input;
using PdfPixel.PdfPanel.Text;
using System.Diagnostics;

namespace PdfPixel.PanelDiagnostics.Scripting;

/// <summary>
/// Replays a panel script against a host: opens the PDF, applies every command through the host's overrides on the
/// host's thread, waits until the host rendered it, and logs to the console the time it took, what the panel shows and
/// the memory of the process after every command, profiled as asked. Hosts override what each command does.
/// </summary>
public abstract class PanelScriptExecutor : IDisposable
{
    private const int GrowthCount = 6;

    private ProcessMemory? _lastMemory;

    /// <summary>
    /// Initializes an executor and starts its clock.
    /// </summary>
    protected PanelScriptExecutor() => Clock = Stopwatch.StartNew();

    /// <summary>
    /// Gets the clock every log line is timed with, started when the executor was created.
    /// </summary>
    protected Stopwatch Clock { get; }

    /// <summary>
    /// Gets the memory pool the host reads its documents with; read on the host's thread.
    /// </summary>
    protected abstract PdfMemoryPool MemoryPool { get; }

    /// <summary>
    /// Gets the panel context of the open document, or <see langword="null"/> when none is open; read on the host's
    /// thread.
    /// </summary>
    protected abstract PdfPanelContext? Context { get; }

    /// <summary>
    /// Opens <paramref name="pdfPath"/> and replays the script at <paramref name="scriptPath"/> against it, profiled as
    /// <paramref name="profile"/> asks, the trace written next to the script.
    /// </summary>
    public void Run(string pdfPath, string scriptPath, ProfileMode profile)
    {
        string fullScriptPath = Path.GetFullPath(scriptPath);
        List<PanelScriptLine> script = PanelScriptLine.ParseFile(fullScriptPath);
        string outputDirectory = Path.GetDirectoryName(fullScriptPath) ?? Environment.CurrentDirectory;
        PdfMemoryPool? memoryPool = null;
        InvokeOnHostThread(() => memoryPool = MemoryPool);

        if (memoryPool == null)
        {
            throw new InvalidOperationException("The host has no memory pool.");
        }

        using MemorySampler memorySampler = MemorySampler.Start(memoryPool);

        if (profile == ProfileMode.None || profile == ProfileMode.Heap)
        {
            Replay(Path.GetFullPath(pdfPath), script, memoryPool, memorySampler);
        }
        else
        {
            Profiler.Collect(profile, outputDirectory, memoryPool, () => Replay(Path.GetFullPath(pdfPath), script, memoryPool, memorySampler));
        }

        if (profile == ProfileMode.Heap)
        {
            Profiler.CollectHeapDump(outputDirectory);
        }
    }

    /// <summary>
    /// Runs <paramref name="action"/> on the host's thread; the default runs it on the calling thread.
    /// </summary>
    protected virtual void InvokeOnHostThread(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        action();
    }

    /// <summary>
    /// Waits until the host has rendered what the last command changed; called off the host's thread.
    /// </summary>
    protected abstract void WaitUntilRendered();

    /// <summary>
    /// Lets the host run for <paramref name="duration"/>; called off the host's thread. The default blocks the calling
    /// thread.
    /// </summary>
    protected virtual void Sleep(TimeSpan duration) => Thread.Sleep(duration);

    /// <summary>
    /// Opens the PDF at <paramref name="path"/> in place of the open document.
    /// </summary>
    protected abstract void Open(string path);

    /// <summary>
    /// Closes the open document.
    /// </summary>
    protected abstract void Close();

    /// <summary>
    /// Sizes the panel to <paramref name="width"/> by <paramref name="height"/> device pixels.
    /// </summary>
    protected abstract void Resize(float width, float height);

    /// <summary>
    /// Zooms the panel about its center to <paramref name="scale"/>, the scale of the panel context.
    /// </summary>
    protected abstract void Zoom(float scale);

    /// <summary>
    /// Fits the pages to the panel's width, or its height when <paramref name="width"/> is <see langword="false"/>.
    /// </summary>
    protected abstract void Fit(bool width);

    /// <summary>
    /// Scrolls the panel to the offsets <paramref name="horizontalOffset"/> and <paramref name="verticalOffset"/>.
    /// </summary>
    protected abstract void Scroll(float horizontalOffset, float verticalOffset);

    /// <summary>
    /// Turns the mouse wheel by <paramref name="horizontalDistance"/> and <paramref name="verticalDistance"/>, in panel
    /// pixels.
    /// </summary>
    protected abstract void ScrollBy(float horizontalDistance, float verticalDistance);

    /// <summary>
    /// Scrolls the panel to the page of <paramref name="pageNumber"/>.
    /// </summary>
    protected abstract void ScrollToPage(int pageNumber);

    /// <summary>
    /// Searches the document for <paramref name="query"/>.
    /// </summary>
    protected abstract void Search(string query);

    /// <summary>
    /// Clicks the panel at <paramref name="panelPosition"/>, in panel pixels; the default throws, for hosts that take the
    /// pointer from the system only.
    /// </summary>
    protected virtual void Click(PdfPoint panelPosition) => throw new NotSupportedException("The host takes no clicks from scripts.");

    /// <summary>
    /// Clicks the panel twice at <paramref name="panelPosition"/>, in panel pixels, as a double-click; the default throws, for
    /// hosts that take the pointer from the system only.
    /// </summary>
    protected virtual void DoubleClick(PdfPoint panelPosition) => throw new NotSupportedException("The host takes no clicks from scripts.");

    /// <summary>
    /// Moves the pointer to <paramref name="panelPosition"/>, in panel pixels, and leaves it there; the default throws, for
    /// hosts that take the pointer from the system only.
    /// </summary>
    protected virtual void MovePointer(PdfPoint panelPosition) => throw new NotSupportedException("The host takes no pointer from scripts.");

    /// <summary>
    /// Holds <paramref name="modifiers"/> during the next clicks; the default throws, for hosts that take the pointer from
    /// the system only.
    /// </summary>
    protected virtual void HoldModifiers(PdfPanelKeyModifiers modifiers) => throw new NotSupportedException("The host takes no modifiers from scripts.");

    /// <summary>
    /// Presses <paramref name="key"/> in the panel while <paramref name="modifiers"/> are held, and returns whether the
    /// panel handled it; the default throws, for hosts that take keys from the system only.
    /// </summary>
    protected virtual bool PressKey(PdfPanelKey key, PdfPanelKeyModifiers modifiers) => throw new NotSupportedException("The host takes no keys from scripts.");

    /// <summary>
    /// Enters <paramref name="text"/> in the panel, and returns whether the panel handled it; the default throws, for hosts
    /// that take text from the system only.
    /// </summary>
    protected virtual bool EnterText(string text) => throw new NotSupportedException("The host takes no text from scripts.");

    /// <summary>
    /// Returns the form fields of the panel for the commands of the clipboard and undo, or <see langword="null"/> when no
    /// document is open; the default throws, for hosts that take these commands from the system only.
    /// </summary>
    protected virtual PdfPanelForms? GetForms() => throw new NotSupportedException("The host edits no text from scripts.");

    /// <summary>
    /// Returns the text of the panel for the commands that select and copy it, or <see langword="null"/> when no document is
    /// open; the default throws, for hosts that take these commands from the system only.
    /// </summary>
    protected virtual PdfPanelText? GetText() => throw new NotSupportedException("The host selects no text from scripts.");

    /// <summary>
    /// Saves what the panel shows as a PNG file at <paramref name="path"/>; the default throws, for hosts that save none.
    /// </summary>
    protected virtual void SaveScreenshot(string path) => throw new NotSupportedException("The host saves no screenshots.");

    /// <summary>
    /// Shows the host's page thumbnails, or hides them when <paramref name="visible"/> is <see langword="false"/>; the
    /// default throws, for hosts that show no thumbnails.
    /// </summary>
    protected virtual void ShowThumbnails(bool visible) => throw new NotSupportedException("The host shows no thumbnails.");

    /// <summary>
    /// Scrolls the host's page thumbnails to <paramref name="offset"/>, in the host's scroll units; the default throws,
    /// for hosts that show no thumbnails.
    /// </summary>
    protected virtual void ScrollThumbnails(float offset) => throw new NotSupportedException("The host shows no thumbnails.");

    private void Replay(string pdfPath, List<PanelScriptLine> script, PdfMemoryPool memoryPool, MemorySampler memorySampler)
    {
        WaitUntilRendered();
        Log("start");
        LogState(memorySampler);
        Step($"open {Path.GetFileName(pdfPath)}", () => ApplyOnHost(() => Open(pdfPath)), memorySampler);

        foreach (PanelScriptLine line in script)
        {
            if (line.Name == "sleep")
            {
                Step(line.Text, () => Sleep(TimeSpan.FromSeconds(line.Arguments[0])), memorySampler);
            }
            else
            {
                Step(line.Text, () => ApplyOnHost(() => Apply(line)), memorySampler);
            }

            if (line.Name == "close")
            {
                Profiler.PrintPoolStatistics("after close", memoryPool.GetStatistics());
            }
            else if (line.Name == "gc")
            {
                Profiler.PrintPoolStatistics("after gc", memoryPool.GetStatistics());
            }
        }

        Log($"whole run: {memorySampler.DescribeRunPeak()}");
    }

    private void Apply(PanelScriptLine line)
    {
        float[] arguments = line.Arguments;

        switch (line.Name)
        {
            case "size":
                Resize(arguments[0], arguments[1]);
                break;
            case "zoom":
                Zoom(arguments[0]);
                break;
            case "fit":
                Fit(width: line.FitsWidth == true);
                break;
            case "scroll":
                Scroll(arguments[0], arguments[1]);
                break;
            case "scroll_relative":
                ScrollBy(arguments[0], arguments[1]);
                break;
            case "page":
                ScrollToPage((int)arguments[0]);
                break;
            case "search":
                if (line.Query != null)
                {
                    Search(line.Query);
                }

                break;
            case "click":
                Click(new PdfPoint(arguments[0], arguments[1]));
                break;
            case "double_click":
                DoubleClick(new PdfPoint(arguments[0], arguments[1]));
                break;
            case "click_field":
                if (line.FieldName != null)
                {
                    ActOnField(line.FieldName, (int)arguments[0], Click);
                }

                break;
            case "point_field":
                if (line.FieldName != null)
                {
                    ActOnField(line.FieldName, (int)arguments[0], MovePointer);
                }

                break;
            case "hold":
                HoldModifiers(line.KeyModifiers);
                break;
            case "key":
                if (line.Key != null && !PressKey(line.Key.Value, line.KeyModifiers))
                {
                    Log("the panel did not handle the key");
                }

                break;
            case "text":
                if (line.EnteredText != null && !EnterText(line.EnteredText))
                {
                    Log("the panel did not handle the text");
                }

                break;
            case "copy":
                string fieldText = GetForms()?.SelectedText ?? string.Empty;
                Log($"copied '{((fieldText.Length > 0) ? fieldText : GetText()?.SelectedText)}'");
                break;
            case "cut":
                Log($"cut '{GetForms()?.CutText()}'");
                break;
            case "paste":
                if (line.EnteredText != null)
                {
                    GetForms()?.PasteText(line.EnteredText);
                }

                break;
            case "select_all":
                if (GetForms()?.IsEditingText == true)
                {
                    GetForms()?.SelectAllText();
                }
                else
                {
                    GetText()?.SelectAll();
                }

                break;
            case "undo":
                GetForms()?.Undo();
                break;
            case "redo":
                GetForms()?.Redo();
                break;
            case "screenshot":
                if (line.Path != null)
                {
                    SaveScreenshot(line.Path);
                }

                break;
            case "open":
                if (line.Path != null)
                {
                    Open(line.Path);
                }

                break;
            case "close":
                Close();
                break;
            case "gc":
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                break;
            case "thumbnails":
                ShowThumbnails(arguments[0] != 0);
                break;
            case "thumbnails_scroll":
                ScrollThumbnails(arguments[0]);
                break;
        }
    }

    /// <summary>
    /// Calls <paramref name="action"/> with the center of a widget of the field, or logs why it has none in the panel.
    /// </summary>
    private void ActOnField(string fieldName, int widgetNumber, Action<PdfPoint> action)
    {
        PdfPanelContext? context = Context;
        PdfPoint? center = null;

        if (context != null)
        {
            center = PanelFormWidgets.FindCenter(context, fieldName, widgetNumber);
        }

        if (context == null || center == null)
        {
            Log($"no widget {widgetNumber} of field '{fieldName}' is loaded on the visible pages");
        }
        else if (!PdfRectangle.FromLocationAndSize(0, 0, context.PanelWidth, context.PanelHeight).Contains(center.Value))
        {
            Log($"widget {widgetNumber} of field '{fieldName}' is outside the panel");
        }
        else
        {
            action(center.Value);
        }
    }

    private void ApplyOnHost(Action action)
    {
        InvokeOnHostThread(action);
        WaitUntilRendered();
    }

    /// <summary>
    /// Runs <paramref name="action"/> and logs <paramref name="text"/> before it, the time it took and the state after
    /// it.
    /// </summary>
    private void Step(string text, Action action, MemorySampler memorySampler)
    {
        TimeSpan start = Clock.Elapsed;
        Log($"> {text}");
        action();
        Log($"< {text} took {(Clock.Elapsed - start).TotalMilliseconds:F1} ms");
        LogState(memorySampler);
    }

    /// <summary>
    /// Logs what the panel shows, the process memory with what changed since the last state, and the memory peaks since
    /// the last state.
    /// </summary>
    private void LogState(MemorySampler memorySampler)
    {
        string? panelState = null;

        InvokeOnHostThread(() =>
        {
            PdfPanelContext? context = Context;

            if (context != null)
            {
                panelState = PanelStateLog.Describe(context);
            }
        });

        if (panelState != null)
        {
            Log($"state {panelState}");
        }

        ProcessMemory memory = ProcessMemory.Read();
        string growth = string.Empty;

        if (_lastMemory != null)
        {
            growth = $", {memory.DescribeGrowth(_lastMemory, GrowthCount)}";
        }

        _lastMemory = memory;
        Log($"memory {memory}{growth}");
        Log($"since the last line: {memorySampler.TakeIntervalPeak()}");
    }

    private void Log(string text) => Console.WriteLine($"{Clock.Elapsed.TotalMilliseconds,10:F1} ms  {text}");

    /// <summary>
    /// Releases what the host's executor holds; the base holds nothing.
    /// </summary>
    protected virtual void Dispose(bool disposing)
    {
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }
}
