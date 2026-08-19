using System;
using System.IO;

namespace ChessReader.Services;

/// <summary>
/// The handful of folders the app works with. Everything the user can change lives
/// under LocalAppData so the app keeps working when it is installed read only.
/// </summary>
public static class AppPaths
{
    /// <summary>Folder the executable and its data files were deployed to.</summary>
    public static string ApplicationFolder { get; } = AppContext.BaseDirectory;

    /// <summary>Translation files, one subfolder per language.</summary>
    public static string LocalizationFolder { get; } = Path.Combine(ApplicationFolder, "Localization");

    /// <summary>Configuration files that ship with the app.</summary>
    public static string ConfigFolder { get; } = Path.Combine(ApplicationFolder, "Config");

    /// <summary>Writable folder for settings, saved results and user supplied models.</summary>
    public static string UserDataFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ChessReader");

    public static string SettingsFilePath => Path.Combine(UserDataFolder, "settings.json");

    public static string DefaultResultsFilePath => Path.Combine(UserDataFolder, "results.txt");

    public static string RecognitionConfigPath => Path.Combine(ConfigFolder, "recognition.json");

    public static string ImagesConfigPath => Path.Combine(ConfigFolder, "images.json");

    public static string BoardThemesConfigPath => Path.Combine(ConfigFolder, "board-themes.json");

    /// <summary>Creates the writable folder if it is not there yet.</summary>
    public static void EnsureUserDataFolder() => Directory.CreateDirectory(UserDataFolder);
}
