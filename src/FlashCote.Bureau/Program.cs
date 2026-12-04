using System;
using Avalonia;

namespace FlashCote.Bureau;

internal sealed class Program
{
    // Aucune API Avalonia ne doit être appelée avant le démarrage de l'application.
    [STAThread]
    public static void Main(string[] args) => BuildAvaloniaApp()
        .StartWithClassicDesktopLifetime(args);

    // Configuration Avalonia, également utilisée par l'aperçu de l'éditeur : ne pas supprimer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}
