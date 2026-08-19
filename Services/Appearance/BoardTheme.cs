using System;
using System.Globalization;
using ChessReader.Services.Localization;
using ChessReader.ViewModels;
using Microsoft.UI;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace ChessReader.Services.Appearance;

/// <summary>
/// One board colour scheme, as written in <c>Config/board-themes.json</c>. The colours are
/// deliberately independent of the light or dark app theme: a chessboard that changes with
/// the system theme is harder to read, and the diagrams being checked are always dark
/// pieces on a light board.
/// </summary>
public sealed class BoardTheme : ObservableBase
{
    /// <summary>Stable key, also the translation key inside <c>boards.json</c>.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Name used when no translation exists for <see cref="Id"/>.</summary>
    public string Name { get; set; } = string.Empty;

    public string LightSquare { get; set; } = "#EEEED2";

    public string DarkSquare { get; set; } = "#769656";

    public string CoordinateOnLight { get; set; } = "#5D7943";

    public string CoordinateOnDark { get; set; } = "#EEEED2";

    public string Frame { get; set; } = "#3F5233";

    public string WhitePieceFill { get; set; } = "#FFFFFF";

    public string WhitePieceEdge { get; set; } = "#14140F";

    public string BlackPieceFill { get; set; } = "#14140F";

    public string BlackPieceEdge { get; set; } = "#F4F4EC";

    /// <summary>Name shown in the picker, translated when <c>boards.json</c> defines the id.</summary>
    public string DisplayName
    {
        get
        {
            string key = $"boards.{Id}";
            return LocalizationService.Instance.Contains(key)
                ? LocalizationService.Instance.Get(key)
                : (string.IsNullOrWhiteSpace(Name) ? Id : Name);
        }
    }

    public SolidColorBrush LightSquareBrush => Brush(LightSquare, Colors.Beige);

    public SolidColorBrush DarkSquareBrush => Brush(DarkSquare, Colors.DarkOliveGreen);

    public SolidColorBrush CoordinateOnLightBrush => Brush(CoordinateOnLight, Colors.DarkGreen);

    public SolidColorBrush CoordinateOnDarkBrush => Brush(CoordinateOnDark, Colors.White);

    public SolidColorBrush FrameBrush => Brush(Frame, Colors.Black);

    public SolidColorBrush WhitePieceFillBrush => Brush(WhitePieceFill, Colors.White);

    public SolidColorBrush WhitePieceEdgeBrush => Brush(WhitePieceEdge, Colors.Black);

    public SolidColorBrush BlackPieceFillBrush => Brush(BlackPieceFill, Colors.Black);

    public SolidColorBrush BlackPieceEdgeBrush => Brush(BlackPieceEdge, Colors.White);

    /// <summary>Re-reads <see cref="DisplayName"/> after a language change.</summary>
    public void RefreshDisplayName() => OnPropertyChanged(nameof(DisplayName));

    public override string ToString() => DisplayName;

    private static SolidColorBrush Brush(string value, Color fallback) =>
        new(TryParseColor(value, out Color color) ? color : fallback);

    /// <summary>Parses <c>#RRGGBB</c> or <c>#AARRGGBB</c>, the forms the config file uses.</summary>
    private static bool TryParseColor(string? value, out Color color)
    {
        color = default;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        ReadOnlySpan<char> text = value.AsSpan().Trim();
        if (text.Length > 0 && text[0] == '#')
        {
            text = text[1..];
        }

        if (text.Length is not (6 or 8))
        {
            return false;
        }

        if (!uint.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint packed))
        {
            return false;
        }

        byte alpha = text.Length == 8 ? (byte)(packed >> 24) : (byte)0xFF;
        color = Color.FromArgb(alpha, (byte)(packed >> 16), (byte)(packed >> 8), (byte)packed);
        return true;
    }
}
