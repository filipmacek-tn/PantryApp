using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using PanrtyApp.DataBase;
using PanrtyApp.ViewModels;

namespace PanrtyApp;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });
        builder.Services.AddSingleton<DatabaseService>();
        
        builder.Services.AddTransient<IngredientsPageViewModel>();
        builder.Services.AddTransient<IngredientsPage>();
        builder.UseMauiCommunityToolkit();

        return builder.Build();

    }
}