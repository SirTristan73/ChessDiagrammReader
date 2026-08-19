using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChessReader.Services;

/// <summary>Which colour scheme the window should use.</summary>
public enum AppThemeMode
{
    System,
    Light,
    Dark
}

/// <summary>
/// User preferences, stored as JSON next to the results file. Recognition and copying
/// behave the same whichever way a picture arrived, so these switches are global rather
/// than per source.
/// </summary>
public sealed class AppSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Empty means: follow the operating system language on first run.</summary>
    public string LanguageCode { get; set; } = string.Empty;

    public AppThemeMode Theme { get; set; } = AppThemeMode.System;

    /// <summary>Recognise a diagram as soon as it is opened, pasted, dropped or stepped to.</summary>
    public bool AutoRecognize { get; set; } = true;

    /// <summary>Copy the FEN to the clipboard after every recognition and every edit.</summary>
    public bool AutoCopyFen { get; set; } = true;

    /// <summary>Diagrams rarely carry castling or en passant information, so drop it by default.</summary>
    public bool ResetMoveDataOnRecognize { get; set; } = true;

    /// <summary>Keep the board drawn from the black side.</summary>
    public bool BoardFlipped { get; set; }

    /// <summary>Id of the board colour scheme from <c>Config/board-themes.json</c>.</summary>
    public string BoardThemeId { get; set; } = string.Empty;

    /// <summary>Explicit model file chosen by the user; empty means search the configured folders.</summary>
    public string ModelPath { get; set; } = string.Empty;

    /// <summary>Where saved positions are appended.</summary>
    public string ResultsFilePath { get; set; } = string.Empty;

    /// <summary>Folder the last picture was opened from, used to pre-select the file picker.</summary>
    public string LastImageFolder { get; set; } = string.Empty;

    [JsonIgnore]
    public string EffectiveResultsFilePath => string.IsNullOrWhiteSpace(ResultsFilePath)
        ? AppPaths.DefaultResultsFilePath
        : ResultsFilePath;

    public static AppSettings Load()
    {
        try
        {
            string path = AppPaths.SettingsFilePath;
            if (!File.Exists(path))
            {
                return new AppSettings();
            }

            using FileStream stream = File.OpenRead(path);
            return JsonSerializer.Deserialize<AppSettings>(stream, JsonOptions) ?? new AppSettings();
        }
        catch (Exception)
        {
            return new AppSettings();
        }
    }

    public void Save()
    {
        try
        {
            AppPaths.EnsureUserDataFolder();
            string json = JsonSerializer.Serialize(this, JsonOptions);
            File.WriteAllText(AppPaths.SettingsFilePath, json);
        }
        catch (Exception)
        {
            // Preferences are a convenience: a locked or full disk must not break the app.
        }
    }
}
