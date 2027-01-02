using Microsoft.Extensions.Logging;
using PdfPixel.Fonts.Substitution;
using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.PanelDiagnostics.Scripting;
using PdfPixel.PdfPanel;
using PdfPixel.PdfPanel.Forms;
using PdfPixel.PdfPanel.Input;
using PdfPixel.PdfPanel.Text;
using System.Diagnostics.CodeAnalysis;

namespace PdfPixel.PanelDiagnostics.Utilities;

/// <summary>
/// Replays a panel script against a bare <see cref="PdfPanelContext"/>, its notifications delivered on the replay's
/// thread, logging tile changes. Every document the script opens is read through one reader and memory pool, trimmed
/// to 32 megabytes before each, as the WPF demo's tab reads them. With placeholders, the thumbnails of the visible
/// pages are requested after every render, as a host drawing them as placeholders does.
/// </summary>
public sealed class PanelContextScriptExecutor : PanelScriptExecutor
{
    private const int DefaultPanelWidth = 1280;
    private const int DefaultPanelHeight = 960;

    private readonly ILoggerFactory _loggerFactory;
    private readonly PdfFontSubstitutor _fontSubstitutor;
    private readonly PdfMemoryPool _memoryPool = new(isThreadSafe: true);
    private readonly object _documentLocker = new();
    private readonly PdfDocumentReader _reader;
    private readonly PanelSynchronizationContext _synchronizationContext;
    private readonly bool _placeholders;
    private readonly DirectoryInfo? _thumbnailDirectory;
    private PanelOpenDocument? _openDocument;
    private float _panelWidth = DefaultPanelWidth;
    private float _panelHeight = DefaultPanelHeight;

    /// <summary>
    /// Initializes an executor that requests placeholder thumbnails when <paramref name="placeholders"/> is set, saving
    /// every produced one as a PNG file into <paramref name="thumbnailDirectory"/> when it is given.
    /// </summary>
    public PanelContextScriptExecutor(bool placeholders, DirectoryInfo? thumbnailDirectory)
    {
        _loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
        _fontSubstitutor = PdfFontSubstitutorFactory.Create(_loggerFactory);
        _reader = new PdfDocumentReader(_loggerFactory, _fontSubstitutor, _memoryPool);
        _synchronizationContext = new PanelSynchronizationContext(Clock);
        SynchronizationContext.SetSynchronizationContext(_synchronizationContext);
        _placeholders = placeholders;
        _thumbnailDirectory = thumbnailDirectory;
    }

    /// <inheritdoc />
    protected override PdfMemoryPool MemoryPool => _memoryPool;

    /// <inheritdoc />
    protected override PdfPanelContext? Context => _openDocument?.Context;

    /// <inheritdoc />
    protected override void WaitUntilRendered() => _openDocument?.Render();

    /// <inheritdoc />
    protected override void Sleep(TimeSpan duration) => _synchronizationContext.Run(duration);

    /// <inheritdoc />
    protected override void Open(string path)
    {
        if (_openDocument != null)
        {
            Close();
        }

        _openDocument = new PanelOpenDocument(path, _reader, _documentLocker, _loggerFactory, Clock, _synchronizationContext, _placeholders, _thumbnailDirectory);
        _openDocument.Context.PanelWidth = _panelWidth;
        _openDocument.Context.PanelHeight = _panelHeight;
    }

    /// <inheritdoc />
    protected override void Close()
    {
        if (_openDocument == null)
        {
            Console.WriteLine("no document is open");
            return;
        }

        _openDocument.Dispose();
        _openDocument = null;

        lock (_documentLocker)
        {
            _memoryPool.Trim();
        }

        // Notifications posted before the close are still delivered, as the host's thread would deliver them.
        _synchronizationContext.Run(TimeSpan.FromSeconds(1));
    }

    /// <inheritdoc />
    protected override void Resize(float width, float height)
    {
        _panelWidth = width;
        _panelHeight = height;

        if (TryGetContext(out PdfPanelContext? context))
        {
            context.PanelWidth = width;
            context.PanelHeight = height;
        }
    }

    /// <inheritdoc />
    protected override void Zoom(float scale)
    {
        if (TryGetContext(out PdfPanelContext? context))
        {
            context.Zoom(scale, context.PanelWidth / 2, context.PanelHeight / 2);
        }
    }

    /// <inheritdoc />
    protected override void Fit(bool width)
    {
        if (TryGetContext(out PdfPanelContext? context))
        {
            if (width)
            {
                context.AutoScaleMode = PdfPanelAutoScaleMode.ScaleToWidth;
            }
            else
            {
                context.AutoScaleMode = PdfPanelAutoScaleMode.ScaleToHeight;
            }
        }
    }

    /// <inheritdoc />
    protected override void Scroll(float horizontalOffset, float verticalOffset)
    {
        if (TryGetContext(out PdfPanelContext? context))
        {
            context.HorizontalOffset = horizontalOffset;
            context.VerticalOffset = verticalOffset;
        }
    }

    /// <inheritdoc />
    protected override void ScrollBy(float horizontalDistance, float verticalDistance)
    {
        if (TryGetContext(out PdfPanelContext? context))
        {
            context.Input.Scroll(horizontalDistance, verticalDistance);
        }
    }

    /// <inheritdoc />
    protected override void ScrollToPage(int pageNumber)
    {
        if (TryGetContext(out PdfPanelContext? context))
        {
            context.ScrollToPage(pageNumber);
        }
    }

    /// <inheritdoc />
    protected override void Search(string query)
    {
        if (TryGetContext(out PdfPanelContext? context))
        {
            context.Text.ExtractText = true;
            context.Search.Query = query;
        }
    }

    /// <inheritdoc />
    protected override void Click(PdfPoint panelPosition) => Click(panelPosition, clickCount: 1);

    /// <inheritdoc />
    protected override void DoubleClick(PdfPoint panelPosition)
    {
        Click(panelPosition, clickCount: 1);
        Click(panelPosition, clickCount: 2);
    }

    private void Click(PdfPoint panelPosition, int clickCount)
    {
        if (_openDocument == null)
        {
            Console.WriteLine("no document is open");
            return;
        }

        // The panel sees the pointer once per render: it moves there, presses, releases and leaves.
        PdfPanelInput input = _openDocument.Context.Input;
        input.PointerPosition = panelPosition;
        input.PointerState = PdfPanelButtonState.Default;
        _openDocument.Render();
        input.PointerClickCount = clickCount;
        input.PointerState = PdfPanelButtonState.Pressed;
        _openDocument.Render();
        input.PointerState = PdfPanelButtonState.Default;
        _openDocument.Render();
        input.PointerPosition = null;
        _openDocument.Render();
    }

    /// <inheritdoc />
    protected override void MovePointer(PdfPoint panelPosition)
    {
        if (TryGetContext(out PdfPanelContext? context))
        {
            context.Input.PointerPosition = panelPosition;
        }
    }

    /// <inheritdoc />
    protected override void HoldModifiers(PdfPanelKeyModifiers modifiers)
    {
        if (TryGetContext(out PdfPanelContext? context))
        {
            context.Input.PointerModifiers = modifiers;
        }
    }

    /// <inheritdoc />
    protected override bool PressKey(PdfPanelKey key, PdfPanelKeyModifiers modifiers)
        => TryGetContext(out PdfPanelContext? context) && context.Input.PressKey(key, modifiers);

    /// <inheritdoc />
    protected override bool EnterText(string text)
        => TryGetContext(out PdfPanelContext? context) && context.Input.EnterText(text);

    /// <inheritdoc />
    protected override PdfPanelForms? GetForms() => TryGetContext(out PdfPanelContext? context) ? context.Forms : null;

    /// <inheritdoc />
    protected override PdfPanelText? GetText() => TryGetContext(out PdfPanelContext? context) ? context.Text : null;

    /// <inheritdoc />
    protected override void SaveScreenshot(string path)
    {
        if (TryGetContext(out PdfPanelContext? context))
        {
            PanelScreenshot.Save(context, path);
        }
    }

    /// <summary>
    /// Returns the panel context of the open document, logging that none is open when there is none.
    /// </summary>
    private bool TryGetContext([NotNullWhen(true)] out PdfPanelContext? context)
    {
        context = _openDocument?.Context;

        if (context == null)
        {
            Console.WriteLine("no document is open");
        }

        return context != null;
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _openDocument?.Dispose();
            _synchronizationContext.Dispose();
            _fontSubstitutor.Dispose();
            _memoryPool.Dispose();
            _loggerFactory.Dispose();
        }

        base.Dispose(disposing);
    }
}
