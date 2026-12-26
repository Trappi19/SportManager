using SportManager.Mobile.Pages;
using SportManager.Mobile.Services;

namespace SportManager.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>().ConfigureFonts(polices =>
        {
            polices.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
            polices.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
        });

        // Partagés par toute l'application
        builder.Services.AddSingleton<ApiClient>();
        builder.Services.AddSingleton<TempsReel>();
        builder.Services.AddSingleton<Session>();
        builder.Services.AddSingleton<AppShell>();

        builder.Services.AddTransient<ConnexionPage>();
        builder.Services.AddTransient<EquipePage>();
        builder.Services.AddTransient<IaPage>();
        builder.Services.AddTransient<SalonsPage>();
        builder.Services.AddTransient<HistoriquePage>();
        builder.Services.AddTransient<ComptePage>();
        builder.Services.AddTransient<ResultatPage>();

        return builder.Build();
    }
}
