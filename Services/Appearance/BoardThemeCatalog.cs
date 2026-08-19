using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace ChessReader.Services.Appearance;

/// <summary>
/// The board colour schemes offered in the settings, read from
/// <c>Config/board-themes.json</c>. Adding a scheme is editing that file.
/// </summary>
public sealed class BoardThemeCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private BoardThemeCatalog(IReadOnlyList<BoardTheme> themes, string defaultThemeId)
    {
        Themes = themes;
        DefaultThemeId = defaultThemeId;
    }

    public IReadOnlyList<BoardTheme> Themes { get; }

    public string DefaultThemeId { get; }

    public static BoardThemeCatalog Load(string configPath)
    {
        try
        {
            if (File.Exists(configPath))
            {
                using FileStream stream = File.OpenRead(configPath);
                CatalogFile? file = JsonSerializer.Deserialize<CatalogFile>(stream, JsonOptions);

                if (file?.Themes is { Length: > 0 })
                {
                    string fallbackId = file.Themes[0].Id;
                    return new BoardThemeCatalog(
                        file.Themes,
                        string.IsNullOrWhiteSpace(file.DefaultTheme) ? fallbackId : file.DefaultTheme);
                }
            }
        }
        catch (Exception)
        {
            // A broken config file must not stop the app: fall back to the built in scheme.
        }

        var builtIn = new BoardTheme { Id = "green", Name = "Green" };
        return new BoardThemeCatalog(new[] { builtIn }, builtIn.Id);
    }

    /// <summary>The theme with this id, the configured default, or the first one.</summary>
    public BoardTheme Resolve(string? id)
    {
        return Themes.FirstOrDefault(theme => string.Equals(theme.Id, id, StringComparison.OrdinalIgnoreCase))
               ?? Themes.FirstOrDefault(theme => string.Equals(theme.Id, DefaultThemeId, StringComparison.OrdinalIgnoreCase))
               ?? Themes[0];
    }

    /// <summary>Re-reads every display name after a language change.</summary>
    public void RefreshDisplayNames()
    {
        foreach (BoardTheme theme in Themes)
        {
            theme.RefreshDisplayName();
        }
    }

    private sealed class CatalogFile
    {
        public string? DefaultTheme { get; set; }

        public BoardTheme[]? Themes { get; set; }
    }
}
