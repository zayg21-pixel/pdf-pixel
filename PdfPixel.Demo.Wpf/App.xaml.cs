using PdfPixel.Demo.Wpf.Diagnostics;
using PdfPixel.Demo.Wpf.ViewModels;
using PdfPixel.Demo.Wpf.Views;
using PdfPixel.Diagnostics;
using System;
using System.Windows;
using System.Windows.Threading;

namespace PdfPixel.Demo.Wpf;

/// <summary>
/// Interaction logic for App.xaml. Started with a PDF path, it opens the PDF; with <c>--script &lt;file&gt;</c> too, it
/// replays the panel script against it and closes, profiled as <c>--profile cpu|memory|heap</c> asks.
/// </summary>
public partial class App : Application
{
    private const string ScriptOption = "--script";
    private const string ProfileOption = "--profile";

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += App_DispatcherUnhandledException;

        MainWindowViewModel viewModel = new();
        MainWindow window = new() { DataContext = viewModel };
        MainWindow = window;
        window.Show();

        string pdfPath = null;
        string scriptPath = null;
        ProfileMode profile = ProfileMode.None;

        for (int index = 0; index < e.Args.Length; index++)
        {
            if (e.Args[index] == ScriptOption && index + 1 < e.Args.Length)
            {
                index++;
                scriptPath = e.Args[index];
            }
            else if (e.Args[index] == ProfileOption && index + 1 < e.Args.Length)
            {
                index++;
                profile = Enum.Parse<ProfileMode>(e.Args[index], ignoreCase: true);
            }
            else
            {
                pdfPath = e.Args[index];
            }
        }

        if (pdfPath != null && scriptPath != null)
        {
            WpfPanelScriptExecutor.Start(window, viewModel, pdfPath, scriptPath, profile);
        }
        else if (pdfPath != null)
        {
            viewModel.SelectedTab.Load(DocumentTabRequest.FromFile(pdfPath));
        }
    }

    private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        => e.Handled = ErrorDialog.ShowContinue(MainWindow, e.Exception);
}
