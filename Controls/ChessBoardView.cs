using System;
using System.Collections.Generic;
using ChessReader.Chess;
using ChessReader.Services.Appearance;
using ChessReader.Services.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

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
/// An editable chessboard. Pieces are vector artwork scaled into each square, so they sit
/// exactly in the middle of the square at any board size. Clicking a square opens a piece
/// picker; right clicking empties it.
/// </summary>
public sealed class ChessBoardView : UserControl
{
    private const double DesignSize = 408;
    private const double SquareSize = DesignSize / 8;

    // Share of the square left empty around a piece.
    private const double PieceInset = 0.11;

    private readonly Border[] _squareBorders = new Border[ChessPosition.SquareCount];
    private readonly ContentPresenter[] _pieceHosts = new ContentPresenter[ChessPosition.SquareCount];
    private readonly TextBlock[] _fileLabels = new TextBlock[ChessPosition.SquareCount];
    private readonly TextBlock[] _rankLabels = new TextBlock[ChessPosition.SquareCount];
    private readonly Rectangle[] _hoverOverlays = new Rectangle[ChessPosition.SquareCount];

    private Border? _frame;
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

    public static readonly DependencyProperty ThemeProperty = DependencyProperty.Register(
        nameof(Theme),
        typeof(BoardTheme),
        typeof(ChessBoardView),
        new PropertyMetadata(null, OnVisualPropertyChanged));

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

    /// <summary>Colour scheme for squares, coordinates and pieces.</summary>
    public BoardTheme? Theme
    {
        get => (BoardTheme?)GetValue(ThemeProperty);
        set => SetValue(ThemeProperty, value);
    }

    /// <summary>Redraws every square from the current position and theme.</summary>
    public void Refresh()
    {
        ChessPosition? position = Position;
        BoardTheme theme = Theme ?? new BoardTheme();

        if (_frame is not null)
        {
            _frame.BorderBrush = theme.FrameBrush;
        }

        for (int row = 0; row < 8; row++)
        {
            for (int column = 0; column < 8; column++)
            {
                int cell = (row * 8) + column;
                int square = DisplayToSquare(row, column);

                bool isLight = (ChessPosition.FileOf(square) + ChessPosition.RankOf(square)) % 2 == 1;
                _squareBorders[cell].Background = isLight ? theme.LightSquareBrush : theme.DarkSquareBrush;

                Piece? piece = position?[square];
                _pieceHosts[cell].Content = piece is { } value
                    ? BuildPieceVisual(value, theme, SquareSize * (1 - (2 * PieceInset)))
                    : null;

                bool showFile = row == 7;
                bool showRank = column == 0;
                _fileLabels[cell].Visibility = showFile ? Visibility.Visible : Visibility.Collapsed;
                _rankLabels[cell].Visibility = showRank ? Visibility.Visible : Visibility.Collapsed;

                Brush coordinateBrush = isLight ? theme.CoordinateOnLightBrush : theme.CoordinateOnDarkBrush;

                if (showFile)
                {
                    _fileLabels[cell].Text = ((char)('a' + ChessPosition.FileOf(square))).ToString();
                    _fileLabels[cell].Foreground = coordinateBrush;
                }

                if (showRank)
                {
                    _rankLabels[cell].Text = ((char)('1' + ChessPosition.RankOf(square))).ToString();
                    _rankLabels[cell].Foreground = coordinateBrush;
                }

                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
                    _squareBorders[cell],
                    DescribeSquare(square, piece));
            }
        }
    }

    /// <summary>
    /// Builds the artwork for one piece at the requested size. Also used by the piece
    /// picker so the buttons show exactly what will land on the board.
    /// </summary>
    public static FrameworkElement BuildPieceVisual(Piece piece, BoardTheme theme, double size)
    {
        bool isWhite = piece.Color == PieceColor.White;
        Brush fill = isWhite ? theme.WhitePieceFillBrush : theme.BlackPieceFillBrush;
        Brush edge = isWhite ? theme.WhitePieceEdgeBrush : theme.BlackPieceEdgeBrush;

        var canvas = new Canvas
        {
            Width = PieceGeometry.DesignSize,
            Height = PieceGeometry.DesignSize
        };

        foreach (PiecePath outline in PieceGeometry.For(piece.Type))
        {
            // Mitred joins keep the sharp features - the knight ears, the rook
            // battlements, the queen crown - from being rounded away by the outline.
            var path = new Path
            {
                Data = ParseGeometry(outline.Data),
                StrokeLineJoin = PenLineJoin.Miter
            };

            if (outline.Role == PiecePathRole.Body)
            {
                path.Fill = fill;
                path.Stroke = edge;
                path.StrokeThickness = 3.4;
            }
            else
            {
                path.Fill = edge;
            }

            canvas.Children.Add(path);
        }

        return new Viewbox
        {
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            Child = canvas
        };
    }

    private static Geometry ParseGeometry(string data) =>
        (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), data);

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

        _frame = new Border
        {
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            Child = board
        };

        return new Viewbox
        {
            Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.DownOnly,
            Child = _frame
        };
    }

    private Border BuildSquare(int cell)
    {
        var layers = new Grid();

        var pieceHost = new ContentPresenter
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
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
            Fill = new SolidColorBrush(Microsoft.UI.Colors.White) { Opacity = 0.22 },
            Opacity = 0,
            IsHitTestVisible = false
        };

        layers.Children.Add(pieceHost);
        layers.Children.Add(fileLabel);
        layers.Children.Add(rankLabel);
        layers.Children.Add(hover);

        var border = new Border
        {
            Child = layers,
            Tag = cell
        };

        border.PointerEntered += (_, _) => hover.Opacity = 1;
        border.PointerExited += (_, _) => hover.Opacity = 0;
        border.PointerPressed += OnSquarePressed;

        _squareBorders[cell] = border;
        _pieceHosts[cell] = pieceHost;
        _fileLabels[cell] = fileLabel;
        _rankLabels[cell] = rankLabel;
        _hoverOverlays[cell] = hover;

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

        var layout = new StackPanel { Spacing = 8, MinWidth = 268 };

        layout.Children.Add(new TextBlock
        {
            Text = localization.Format("labels.square", ChessPosition.SquareName(square)),
            Style = Application.Current.Resources["BodyStrongTextBlockStyle"] as Style
        });

        var flyout = new Flyout { Placement = FlyoutPlacementMode.Bottom };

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

        BoardTheme theme = Theme ?? new BoardTheme();

        // The picker button shows the piece on its own square colour, so a white piece
        // stays visible whatever the flyout background happens to be.
        Brush background = color == PieceColor.White ? theme.DarkSquareBrush : theme.LightSquareBrush;

        IReadOnlyList<PieceType> order = new[]
        {
            PieceType.King, PieceType.Queen, PieceType.Rook,
            PieceType.Bishop, PieceType.Knight, PieceType.Pawn
        };

        foreach (PieceType type in order)
        {
            var piece = new Piece(type, color);
            var button = new Button
            {
                Width = 42,
                Height = 42,
                Padding = new Thickness(0),
                CornerRadius = new CornerRadius(4),
                Background = background,
                Content = BuildPieceVisual(piece, theme, 34)
            };

            string name = LocalizationService.Instance.Get(PieceKey(piece));
            ToolTipService.SetToolTip(button, name);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, name);

            button.Click += (_, _) =>
            {
                ApplyPiece(square, piece);
                flyout.Hide();
            };

            row.Children.Add(button);
        }

        return row;
    }
}
