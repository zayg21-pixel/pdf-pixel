using PdfPixel.Demo.Wpf.ViewModels;
using PdfPixel.Diagnostics;
using PdfPixel.Memory;
using PdfPixel.PanelDiagnostics.Scripting;
using PdfPixel.PdfPanel;
using PdfPixel.PdfPanel.Mvvm;
using PdfPixel.PdfPanel.Wpf;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace PdfPixel.Demo.Wpf.Diagnostics;

/// <summary>
/// Replays a panel script against the demo's main window: every command acts on the selected tab and its panel as a
/// user would, and the log goes into a file next to the script; the demo closes when the script ends.
/// </summary>
internal sealed class WpfPanelScriptExecutor : PanelScriptExecutor
{
    private const string LogFileName = "wpf-replay.log";

    private readonly Window _window;
    private readonly MainWindowViewModel _viewModel;

    private WpfPanelScriptExecutor(Window window, MainWindowViewModel viewModel)
    {
        _window = window;
        _viewModel = viewModel;
    }

    /// <inheritdoc />
    protected override PdfMemoryPool MemoryPool => _viewModel.SelectedTab.MemoryPool;

    /// <inheritdoc />
    protected override PdfPanelContext Context
    {
        get
        {
            // TODO: temporary read of the panel's context, which the WPF panel does not expose, for the panel state log.
            FieldInfo contextField = typeof(WpfPdfPanel).GetField("_context", BindingFlags.NonPublic | BindingFlags.Instance);

            return contextField?.GetValue(FindVisiblePanel(_window)) as PdfPanelContext;
        }
    }

    /// <summary>
    /// Replays the script at <paramref name="scriptPath"/> against <paramref name="pdfPath"/> in the selected tab of
    /// <paramref name="window"/> on a thread of its own, profiled as <paramref name="profile"/> asks, then closes the
    /// demo.
    /// </summary>
    public static void Start(Window window, MainWindowViewModel viewModel, string pdfPath, string scriptPath, ProfileMode profile)
    {
        Thread thread = new(() => Replay(window, viewModel, pdfPath, scriptPath, profile))
        {
            IsBackground = true,
            Name = "Script replay"
        };

        thread.Start();
    }

    /// <inheritdoc />
    protected override void InvokeOnHostThread(Action action) => _window.Dispatcher.Invoke(action);

    /// <inheritdoc />
    protected override void WaitUntilRendered() => _window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));

    /// <inheritdoc />
    protected override void Open(string path) => _viewModel.SelectedTab.Load(DocumentTabRequest.FromFile(path));

    /// <inheritdoc />
    protected override void Close() => _viewModel.SelectedTab.CloseDocument();

    /// <inheritdoc />
    protected override void Resize(float width, float height)
    {
        DpiScale windowDpi = VisualTreeHelper.GetDpi(_window);
        _window.WindowState = WindowState.Normal;
        _window.Left = 0;
        _window.Top = 0;
        _window.Width = width / windowDpi.DpiScaleX;
        _window.Height = height / windowDpi.DpiScaleY;
    }

    /// <inheritdoc />
    protected override void Zoom(float scale)
    {
        WpfPdfPanel panel = FindPanel();
        _viewModel.SelectedTab.AutoScaleMode = PdfPanelAutoScaleMode.NoAutoScale;
        panel.Scale = scale / (PdfPanelContext.DefaultReferenceScale * VisualTreeHelper.GetDpi(panel).DpiScaleX);
    }

    /// <inheritdoc />
    protected override void Fit(bool width)
    {
        if (width)
        {
            _viewModel.SelectedTab.AutoScaleMode = PdfPanelAutoScaleMode.ScaleToWidth;
        }
        else
        {
            _viewModel.SelectedTab.AutoScaleMode = PdfPanelAutoScaleMode.ScaleToHeight;
        }
    }

    /// <inheritdoc />
    protected override void Scroll(float horizontalOffset, float verticalOffset)
    {
        WpfPdfPanel panel = FindPanel();
        panel.SetHorizontalOffset(horizontalOffset);
        panel.SetVerticalOffset(verticalOffset);
    }

    /// <inheritdoc />
    protected override void ScrollBy(float horizontalDistance, float verticalDistance)
    {
        WpfPdfPanel panel = FindPanel();
        panel.SetHorizontalOffset(panel.HorizontalOffset + horizontalDistance);
        panel.SetVerticalOffset(panel.VerticalOffset + verticalDistance);
    }

    /// <inheritdoc />
    protected override void ScrollToPage(int pageNumber) => FindPanel().ScrollToPage(pageNumber);

    /// <inheritdoc />
    protected override void Search(string query) => _viewModel.SelectedTab.SearchQuery = query;

    /// <inheritdoc />
    protected override void ShowThumbnails(bool visible)
    {
        if (visible)
        {
            _viewModel.SelectedTab.SidePanel = DocumentSidePanel.Thumbnails;
        }
        else
        {
            _viewModel.SelectedTab.SidePanel = DocumentSidePanel.None;
        }
    }

    /// <inheritdoc />
    protected override void ScrollThumbnails(float offset)
    {
        ListBox thumbnailList = FindThumbnailList(_window);

        if (thumbnailList == null)
        {
            throw new InvalidOperationException("The window shows no thumbnails.");
        }

        FindDescendant<ScrollViewer>(thumbnailList).ScrollToVerticalOffset(offset);
    }

    private static void Replay(Window window, MainWindowViewModel viewModel, string pdfPath, string scriptPath, ProfileMode profile)
    {
        string outputDirectory = Path.GetDirectoryName(Path.GetFullPath(scriptPath)) ?? Environment.CurrentDirectory;
        using StreamWriter log = new(Path.Combine(outputDirectory, LogFileName)) { AutoFlush = true };
        Console.SetOut(log);

        try
        {
            using WpfPanelScriptExecutor executor = new(window, viewModel);
            Console.WriteLine($"render tier {window.Dispatcher.Invoke(() => RenderCapability.Tier >> 16)}");
            executor.Run(pdfPath, scriptPath, profile);
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
        }
        finally
        {
            window.Dispatcher.Invoke(Application.Current.Shutdown);
        }
    }

    /// <summary>
    /// Returns the visible panel of the window, the panel of the selected tab.
    /// </summary>
    private WpfPdfPanel FindPanel()
    {
        WpfPdfPanel panel = FindVisiblePanel(_window);

        if (panel == null)
        {
            throw new InvalidOperationException("The window shows no PDF panel.");
        }

        return panel;
    }

    private static ListBox FindThumbnailList(DependencyObject element)
    {
        if (element is ListBox list && list.IsVisible && list.ItemsSource is IReadOnlyList<PdfThumbnailViewModel>)
        {
            return list;
        }

        for (int childIndex = 0; childIndex < VisualTreeHelper.GetChildrenCount(element); childIndex++)
        {
            ListBox found = FindThumbnailList(VisualTreeHelper.GetChild(element, childIndex));

            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    private static T FindDescendant<T>(DependencyObject element)
        where T : DependencyObject
    {
        for (int childIndex = 0; childIndex < VisualTreeHelper.GetChildrenCount(element); childIndex++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(element, childIndex);

            if (child is T match)
            {
                return match;
            }

            T found = FindDescendant<T>(child);

            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    private static WpfPdfPanel FindVisiblePanel(DependencyObject element)
    {
        if (element is WpfPdfPanel panel && panel.IsVisible)
        {
            return panel;
        }

        for (int childIndex = 0; childIndex < VisualTreeHelper.GetChildrenCount(element); childIndex++)
        {
            WpfPdfPanel found = FindVisiblePanel(VisualTreeHelper.GetChild(element, childIndex));

            if (found != null)
            {
                return found;
            }
        }

        return null;
    }
}
