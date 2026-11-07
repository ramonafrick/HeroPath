using HeroPath.Maui.Services;
using HeroPath.Modules.Game.UI;
using HeroPath.Modules.Levels.UI;
using HeroPath.Shared.Application.Contracts;
using HeroPath.Shared.UI;

namespace HeroPath.Maui;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        builder.Services.AddMauiBlazorWebView();

        builder.Services
            .AddSharedUI()
            .AddLevelsModule()
            .AddGameModule();

        // S1 placeholders so the app starts. S3 replaces them with real platform services.
        builder.Services.AddSingleton<IAppStorage, PlaceholderAppStorage>();
        builder.Services.AddScoped<IDocumentLanguage, PlaceholderDocumentLanguage>();
        builder.Services.AddScoped<IFileDownload, PlaceholderFileDownload>();
        builder.Services.AddScoped<ISoundPlayer, PlaceholderSoundPlayer>();
        builder.Services.AddScoped<IKeyboardShortcuts, PlaceholderKeyboardShortcuts>();

        return builder.Build();
    }
}
