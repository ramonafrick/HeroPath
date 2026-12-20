using HeroPath.Maui.Services;
using HeroPath.Modules.Game.UI;
using HeroPath.Modules.Levels.Domain;
using HeroPath.Modules.Levels.Infrastructure;
using HeroPath.Modules.Levels.UI;
using HeroPath.Shared.Application.Contracts;
using HeroPath.Shared.UI;

namespace HeroPath.Maui;

public static class MauiProgram
{
    // Same bound as StorageCustomLevelStore: all custom levels plus array brackets and commas.
    private const int MaxStoredLength = (LevelLimits.MaxCustomLevels + 1) * LevelJson.MaxJsonLength;

    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        builder.Services.AddMauiBlazorWebView();

        builder.Services
            .AddSharedUI()
            .AddLevelsModule()
            .AddGameModule();

        // Registered after AddSharedUI() so the host wins over the silent default of IDocumentLanguage.
        builder.Services.AddSingleton<IAppStorage>(_ => new FileAppStorage(Path.Combine(FileSystem.AppDataDirectory, "storage"), MaxStoredLength));
        builder.Services.AddScoped<IDocumentLanguage, MauiDocumentLanguage>();
        builder.Services.AddScoped<IFileDownload, MauiFileDownload>();
        builder.Services.AddScoped<ISoundPlayer, MauiSoundPlayer>();
        builder.Services.AddScoped<IKeyboardShortcuts, NoOpKeyboardShortcuts>();

        return builder.Build();
    }
}
