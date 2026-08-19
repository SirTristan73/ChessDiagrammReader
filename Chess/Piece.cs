namespace ChessReader.Chess;

/// <summary>Colour of a piece or of the side to move.</summary>
public enum PieceColor
{
    White,
    Black
}

/// <summary>Piece kinds, numbered the same way python-chess numbers them.</summary>
public enum PieceType
{
    Pawn = 1,
    Knight = 2,
    Bishop = 3,
    Rook = 4,
    Queen = 5,
    King = 6
}

/// <summary>A single piece: a kind plus a colour.</summary>
public readonly record struct Piece(PieceType Type, PieceColor Color)
{
    private const string WhiteSymbols = "PNBRQK";
    private const string BlackSymbols = "pnbrqk";

    /// <summary>FEN letter for this piece (upper case = white).</summary>
    public char Symbol => Color == PieceColor.White
        ? WhiteSymbols[(int)Type - 1]
        : BlackSymbols[(int)Type - 1];

    /// <summary>Filled chess glyph. Used for the body of the piece on the board.</summary>
    public char SolidGlyph => (char)('\u265F' - ((int)Type - 1));

    /// <summary>Outlined chess glyph. Drawn over <see cref="SolidGlyph"/> to give a contour.</summary>
    public char OutlineGlyph => (char)('\u2659' - ((int)Type - 1));

    /// <summary>Parses a FEN letter. Returns null for anything else.</summary>
    public static Piece? FromSymbol(char symbol)
    {
        int white = WhiteSymbols.IndexOf(symbol);
        if (white >= 0)
        {
            return new Piece((PieceType)(white + 1), PieceColor.White);
        }

        int black = BlackSymbols.IndexOf(symbol);
        if (black >= 0)
        {
            return new Piece((PieceType)(black + 1), PieceColor.Black);
        }

        return null;
    }

    /// <summary>
    /// Decodes the class index produced by the Fenify model:
    /// 0 = empty, 1..6 = white pawn..king, 7..12 = black pawn..king.
    /// </summary>
    public static Piece? FromModelClass(int modelClass)
    {
        if (modelClass <= 0 || modelClass > 12)
        {
            return null;
        }

        var type = (PieceType)(((modelClass - 1) % 6) + 1);
        var color = modelClass > 6 ? PieceColor.Black : PieceColor.White;
        return new Piece(type, color);
    }
}
