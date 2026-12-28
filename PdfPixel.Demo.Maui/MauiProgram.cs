using Microsoft.Extensions.Logging;

namespace PdfPixel.Demo.Maui;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        MauiAppBuilder builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        builder.Logging.AddDebug();

        return builder.Build();
    }
}
