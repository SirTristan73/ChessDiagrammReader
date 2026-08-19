using System;
using ChessReader.Chess;
using ChessReader.Services.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace ChessReader.Controls;

/// <summary>Describes an edit the user made on one square.</summary>
public sealed class SquareEditedEventArgs : EventArgs
{
    public SquareEditedEventArgs(int square, Piece? piece)
    {
        Square = square;
        Piece = piece;
    }

    public int Square { get; }

    /// <summary>The piece that now stands there, or null when the square was emptied.</summary>
    public Piece? Piece { get; }
}

/// <summary>
/// An editable chessboard drawn from vector text glyphs, with square coordinates, a
/// flip-the-view switch and optional markers on the squares the model was unsure about.
/// Clicking a square opens a piece picker; right clicking empties it.
/// </summary>
public sealed class ChessBoardView : UserControl
{
    private const double DesignSize = 408;
    private const double SquareSize = DesignSize / 8;
    private const string GlyphFontFamily = "Segoe UI Symbol, Segoe UI Emoji, Arial Unicode MS";

    private readonly Border[] _squareBorders = new Border[ChessPosition.SquareCount];
    private readonly TextBlock[] _pieceFills = new TextBlock[ChessPosition.SquareCount];
    private readonly TextBlock[] _pieceOutlines = new TextBlock[ChessPosition.SquareCount];
    private readonly TextBlock[] _fileLabels = new TextBlock[ChessPosition.SquareCount];
    private readonly TextBlock[] _rankLabels = new TextBlock[ChessPosition.SquareCount];

    private ChessPosition? _attachedPosition;

    public static readonly DependencyProperty PositionProperty = DependencyProperty.Register(
        nameof(Position),
        typeof(ChessPosition),
        typeof(ChessBoardView),
        new PropertyMetadata(null, OnPositionChanged));

    public static readonly DependencyProperty IsFlippedProperty = DependencyProperty.Register(
        nameof(IsFlipped),
        typeof(bool),
        typeof(ChessBoardView),
        new PropertyMetadata(false, OnVisualPropertyChanged));

    /// <summary>Raised after the user placed or removed a piece.</summary>
    public event EventHandler<SquareEditedEventArgs>? SquareEdited;

    public ChessBoardView()
    {
        Content = BuildLayout();
        LocalizationService.Instance.LanguageChanged += OnLanguageChanged;
        Unloaded += (_, _) => LocalizationService.Instance.LanguageChanged -= OnLanguageChanged;
    }

    /// <summary>The position being edited. The board follows its change notifications.</summary>
    public ChessPosition? Position
    {
        get => (ChessPosition?)GetValue(PositionProperty);
        set => SetValue(PositionProperty, value);
    }

    /// <summary>Draws the board from the black side without touching the position.</summary>
    public bool IsFlipped
    {
        get => (bool)GetValue(IsFlippedProperty);
        set => SetValue(IsFlippedProperty, value);
    }

    /// <summary>Redraws every square from the current position.</summary>
    public void Refresh()
    {
        ChessPosition? position = Position;

        for (int row = 0; row < 8; row++)
        {
            for (int column = 0; column < 8; column++)
            {
                int cell = (row * 8) + column;
                int square = DisplayToSquare(row, column);

                bool isLight = (ChessPosition.FileOf(square) + ChessPosition.RankOf(square)) % 2 == 1;
                _squareBorders[cell].Background = Brush(isLight ? "BoardLightSquareBrush" : "BoardDarkSquareBrush");

                Piece? piece = position?[square];
                if (piece is { } value)
                {
                    bool isWhite = value.Color == PieceColor.White;
                    _pieceFills[cell].Text = value.SolidGlyph.ToString();
                    _pieceFills[cell].Foreground = Brush(isWhite ? "PieceWhiteFillBrush" : "PieceBlackFillBrush");
                    _pieceOutlines[cell].Text = value.OutlineGlyph.ToString();
                    _pieceOutlines[cell].Foreground = Brush(isWhite ? "PieceWhiteEdgeBrush" : "PieceBlackEdgeBrush");
                    _pieceFills[cell].Visibility = Visibility.Visible;
                    _pieceOutlines[cell].Visibility = Visibility.Visible;
                }
                else
                {
                    _pieceFills[cell].Visibility = Visibility.Collapsed;
                    _pieceOutlines[cell].Visibility = Visibility.Collapsed;
                }

                bool showFile = row == 7;
                bool showRank = column == 0;
                _fileLabels[cell].Visibility = showFile ? Visibility.Visible : Visibility.Collapsed;
                _rankLabels[cell].Visibility = showRank ? Visibility.Visible : Visibility.Collapsed;

                if (showFile)
                {
                    _fileLabels[cell].Text = ((char)('a' + ChessPosition.FileOf(square))).ToString();
                    _fileLabels[cell].Foreground =
                        Brush(isLight ? "BoardCoordinateOnLightBrush" : "BoardCoordinateOnDarkBrush");
                }

                if (showRank)
                {
                    _rankLabels[cell].Text = ((char)('1' + ChessPosition.RankOf(square))).ToString();
                    _rankLabels[cell].Foreground =
                        Brush(isLight ? "BoardCoordinateOnLightBrush" : "BoardCoordinateOnDarkBrush");
                }

                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
                    _squareBorders[cell],
                    DescribeSquare(square, piece));
            }
        }
    }

    private static void OnPositionChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var view = (ChessBoardView)sender;

        if (view._attachedPosition is not null)
        {
            view._attachedPosition.Changed -= view.OnPositionMutated;
        }

        view._attachedPosition = args.NewValue as ChessPosition;

        if (view._attachedPosition is not null)
        {
            view._attachedPosition.Changed += view.OnPositionMutated;
        }

        view.Refresh();
    }

    private static void OnVisualPropertyChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) =>
        ((ChessBoardView)sender).Refresh();

    private void OnPositionMutated(object? sender, EventArgs args)
    {
        if (DispatcherQueue is null || DispatcherQueue.HasThreadAccess)
        {
            Refresh();
            return;
        }

        DispatcherQueue.TryEnqueue(Refresh);
    }

    private void OnLanguageChanged(object? sender, EventArgs args) => Refresh();

    private int DisplayToSquare(int row, int column) => IsFlipped
        ? ChessPosition.SquareIndex(7 - column, row)
        : ChessPosition.SquareIndex(column, 7 - row);

    private static string DescribeSquare(int square, Piece? piece)
    {
        LocalizationService localization = LocalizationService.Instance;
        string name = ChessPosition.SquareName(square);
        string content = piece is { } value ? localization.Get(PieceKey(value)) : localization.Get("pieces.empty");
        return $"{name}: {content}";
    }

    private static string PieceKey(Piece piece)
    {
        string color = piece.Color == PieceColor.White ? "white" : "black";
        string type = piece.Type switch
        {
            PieceType.King => "king",
            PieceType.Queen => "queen",
            PieceType.Rook => "rook",
            PieceType.Bishop => "bishop",
            PieceType.Knight => "knight",
            _ => "pawn"
        };

        return $"pieces.{color}_{type}";
    }

    private static Brush Brush(string resourceKey) =>
        Application.Current.Resources[resourceKey] as Brush ?? new SolidColorBrush(Microsoft.UI.Colors.Transparent);

    private FrameworkElement BuildLayout()
    {
        var board = new Grid
        {
            Width = DesignSize,
            Height = DesignSize,
            CornerRadius = new CornerRadius(6)
        };

        for (int i = 0; i < 8; i++)
        {
            board.RowDefinitions.Add(new RowDefinition { Height = new GridLength(SquareSize) });
            board.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SquareSize) });
        }

        for (int row = 0; row < 8; row++)
        {
            for (int column = 0; column < 8; column++)
            {
                int cell = (row * 8) + column;
                Border square = BuildSquare(cell);
                Grid.SetRow(square, row);
                Grid.SetColumn(square, column);
                board.Children.Add(square);
            }
        }

        var frame = new Border
        {
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            BorderBrush = Brush("BoardFrameBrush"),
            Padding = new Thickness(0),
            Child = board
        };

        return new Viewbox
        {
            Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.DownOnly,
            Child = frame
        };
    }

    private Border BuildSquare(int cell)
    {
        var layers = new Grid();

        var fill = new TextBlock
        {
            FontFamily = new FontFamily(GlyphFontFamily),
            FontSize = SquareSize * 0.82,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            LineHeight = SquareSize,
            TextLineBounds = TextLineBounds.Tight
        };

        var outline = new TextBlock
        {
            FontFamily = new FontFamily(GlyphFontFamily),
            FontSize = SquareSize * 0.82,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            LineHeight = SquareSize,
            TextLineBounds = TextLineBounds.Tight
        };

        var fileLabel = new TextBlock
        {
            FontSize = 11,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 4, 1),
            IsHitTestVisible = false
        };

        var rankLabel = new TextBlock
        {
            FontSize = 11,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(4, 1, 0, 0),
            IsHitTestVisible = false
        };

        var hover = new Rectangle
        {
            Fill = Brush("BoardHoverBrush"),
            Opacity = 0,
            IsHitTestVisible = false
        };

        layers.Children.Add(fill);
        layers.Children.Add(outline);
        layers.Children.Add(fileLabel);
        layers.Children.Add(rankLabel);
        layers.Children.Add(hover);

        var border = new Border
        {
            Child = layers,
            Background = Brush("BoardLightSquareBrush"),
            Tag = cell
        };

        border.PointerEntered += (_, _) => hover.Opacity = 1;
        border.PointerExited += (_, _) => hover.Opacity = 0;
        border.PointerPressed += OnSquarePressed;

        _squareBorders[cell] = border;
        _pieceFills[cell] = fill;
        _pieceOutlines[cell] = outline;
        _fileLabels[cell] = fileLabel;
        _rankLabels[cell] = rankLabel;

        return border;
    }

    private void OnSquarePressed(object sender, PointerRoutedEventArgs args)
    {
        if (Position is null || sender is not Border border || border.Tag is not int cell)
        {
            return;
        }

        int square = DisplayToSquare(cell / 8, cell % 8);
        var point = args.GetCurrentPoint(border);

        if (point.Properties.IsRightButtonPressed)
        {
            args.Handled = true;
            ApplyPiece(square, null);
            return;
        }

        if (!point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        args.Handled = true;
        ShowPicker(border, square);
    }

    private void ApplyPiece(int square, Piece? piece)
    {
        if (Position is null)
        {
            return;
        }

        Position[square] = piece;
        SquareEdited?.Invoke(this, new SquareEditedEventArgs(square, piece));
    }

    private void ShowPicker(FrameworkElement anchor, int square)
    {
        LocalizationService localization = LocalizationService.Instance;

        var layout = new StackPanel { Spacing = 8, MinWidth = 260 };

        layout.Children.Add(new TextBlock
        {
            Text = localization.Format("labels.square", ChessPosition.SquareName(square)),
            Style = Application.Current.Resources["BodyStrongTextBlockStyle"] as Style
        });

        var flyout = new Flyout
        {
            Placement = FlyoutPlacementMode.Bottom
        };

        layout.Children.Add(BuildPieceRow(PieceColor.White, square, flyout));
        layout.Children.Add(BuildPieceRow(PieceColor.Black, square, flyout));

        var clear = new Button
        {
            Content = localization.Get("commands.clear_square"),
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        clear.Click += (_, _) =>
        {
            ApplyPiece(square, null);
            flyout.Hide();
        };

        layout.Children.Add(clear);

        flyout.Content = layout;
        flyout.ShowAt(anchor);
    }

    private StackPanel BuildPieceRow(PieceColor color, int square, Flyout flyout)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4
        };

        PieceType[] order =
        {
            PieceType.King, PieceType.Queen, PieceType.Rook,
            PieceType.Bishop, PieceType.Knight, PieceType.Pawn
        };

        foreach (PieceType type in order)
        {
            var piece = new Piece(type, color);
            var button = new Button
            {
                Width = 40,
                Height = 44,
                Padding = new Thickness(0),
                Content = BuildGlyph(piece, 26)
            };

            ToolTipService.SetToolTip(button, LocalizationService.Instance.Get(PieceKey(piece)));
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
                button,
                LocalizationService.Instance.Get(PieceKey(piece)));

            button.Click += (_, _) =>
            {
                ApplyPiece(square, piece);
                flyout.Hide();
            };

            row.Children.Add(button);
        }

        return row;
    }

    private static Grid BuildGlyph(Piece piece, double fontSize)
    {
        bool isWhite = piece.Color == PieceColor.White;
        var host = new Grid();

        host.Children.Add(new TextBlock
        {
            Text = piece.SolidGlyph.ToString(),
            FontFamily = new FontFamily(GlyphFontFamily),
            FontSize = fontSize,
            Foreground = Brush(isWhite ? "PieceWhiteFillBrush" : "PieceBlackFillBrush"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        });

        host.Children.Add(new TextBlock
        {
            Text = piece.OutlineGlyph.ToString(),
            FontFamily = new FontFamily(GlyphFontFamily),
            FontSize = fontSize,
            Foreground = Brush(isWhite ? "PieceWhiteEdgeBrush" : "PieceBlackEdgeBrush"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        });

        return host;
    }
}
