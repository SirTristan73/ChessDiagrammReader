using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChessReader.Chess;

/// <summary>
/// A chess position that is edited as a diagram rather than played out.
/// Squares are indexed the way python-chess indexes them: 0 = a1, 7 = h1, 63 = h8.
/// Every mutation raises <see cref="Changed"/> so the UI never has to be refreshed by hand.
/// </summary>
public sealed class ChessPosition
{
    public const int SquareCount = 64;

    private readonly Piece?[] _squares = new Piece?[SquareCount];
    private int _suppressDepth;
    private bool _changedWhileSuppressed;

    private PieceColor _sideToMove = PieceColor.White;
    private CastlingRights _castlingRights = CastlingRights.None;
    private int? _enPassantSquare;
    private int _halfmoveClock;
    private int _fullmoveNumber = 1;

    /// <summary>Raised after any change to the position.</summary>
    public event EventHandler? Changed;

    public PieceColor SideToMove
    {
        get => _sideToMove;
        set
        {
            if (_sideToMove == value)
            {
                return;
            }

            _sideToMove = value;
            RaiseChanged();
        }
    }

    public CastlingRights CastlingRights
    {
        get => _castlingRights;
        set
        {
            if (_castlingRights == value)
            {
                return;
            }

            _castlingRights = value;
            RaiseChanged();
        }
    }

    public int? EnPassantSquare
    {
        get => _enPassantSquare;
        set
        {
            if (_enPassantSquare == value)
            {
                return;
            }

            _enPassantSquare = value;
            RaiseChanged();
        }
    }

    public int HalfmoveClock
    {
        get => _halfmoveClock;
        set
        {
            int clamped = Math.Max(0, value);
            if (_halfmoveClock == clamped)
            {
                return;
            }

            _halfmoveClock = clamped;
            RaiseChanged();
        }
    }

    public int FullmoveNumber
    {
        get => _fullmoveNumber;
        set
        {
            int clamped = Math.Max(1, value);
            if (_fullmoveNumber == clamped)
            {
                return;
            }

            _fullmoveNumber = clamped;
            RaiseChanged();
        }
    }

    /// <summary>True when there is not a single piece on the board.</summary>
    public bool IsEmpty
    {
        get
        {
            foreach (Piece? piece in _squares)
            {
                if (piece.HasValue)
                {
                    return false;
                }
            }

            return true;
        }
    }

    public Piece? this[int square]
    {
        get => _squares[square];
        set
        {
            if (Nullable.Equals(_squares[square], value))
            {
                return;
            }

            _squares[square] = value;
            RaiseChanged();
        }
    }

    public static int SquareIndex(int file, int rank) => (rank * 8) + file;

    public static int FileOf(int square) => square % 8;

    public static int RankOf(int square) => square / 8;

    /// <summary>Algebraic name of a square, e.g. e4.</summary>
    public static string SquareName(int square) =>
        string.Concat((char)('a' + FileOf(square)), (char)('1' + RankOf(square)));

    /// <summary>Parses an algebraic square name back into an index, or null when it is not a square.</summary>
    public static int? ParseSquareName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length != 2)
        {
            return null;
        }

        char file = char.ToLowerInvariant(name[0]);
        char rank = name[1];
        if (file < 'a' || file > 'h' || rank < '1' || rank > '8')
        {
            return null;
        }

        return SquareIndex(file - 'a', rank - '1');
    }

    /// <summary>Removes every piece and resets the move counters.</summary>
    public void Clear()
    {
        using (BeginBatch())
        {
            Array.Clear(_squares);
            _castlingRights = CastlingRights.None;
            _enPassantSquare = null;
            _halfmoveClock = 0;
            _fullmoveNumber = 1;
            MarkChanged();
        }
    }

    /// <summary>Replaces the whole board with the contents of <paramref name="other"/>.</summary>
    public void CopyFrom(ChessPosition other)
    {
        ArgumentNullException.ThrowIfNull(other);

        using (BeginBatch())
        {
            Array.Copy(other._squares, _squares, SquareCount);
            _sideToMove = other._sideToMove;
            _castlingRights = other._castlingRights;
            _enPassantSquare = other._enPassantSquare;
            _halfmoveClock = other._halfmoveClock;
            _fullmoveNumber = other._fullmoveNumber;
            MarkChanged();
        }
    }

    /// <summary>Fills the board from 64 model class indices ordered a1..h8.</summary>
    public void SetFromModelClasses(IReadOnlyList<int> classes)
    {
        ArgumentNullException.ThrowIfNull(classes);
        if (classes.Count != SquareCount)
        {
            throw new ArgumentException($"Expected {SquareCount} predictions, got {classes.Count}.", nameof(classes));
        }

        using (BeginBatch())
        {
            for (int square = 0; square < SquareCount; square++)
            {
                _squares[square] = Piece.FromModelClass(classes[square]);
            }

            MarkChanged();
        }
    }

    /// <summary>
    /// Turns the position upside down. Unlike flipping the view this really changes the
    /// position, which is what is needed when a diagram was printed from the black side.
    /// </summary>
    public void Rotate180()
    {
        using (BeginBatch())
        {
            for (int square = 0; square < SquareCount / 2; square++)
            {
                int mirrored = SquareCount - 1 - square;
                (_squares[square], _squares[mirrored]) = (_squares[mirrored], _squares[square]);
            }

            _enPassantSquare = null;
            MarkChanged();
        }
    }

    /// <summary>Mirrors the board vertically and swaps the colour of every piece.</summary>
    public void SwapColors()
    {
        using (BeginBatch())
        {
            var mirrored = new Piece?[SquareCount];
            for (int square = 0; square < SquareCount; square++)
            {
                Piece? piece = _squares[square];
                int target = SquareIndex(FileOf(square), 7 - RankOf(square));
                mirrored[target] = piece.HasValue
                    ? new Piece(
                        piece.Value.Type,
                        piece.Value.Color == PieceColor.White ? PieceColor.Black : PieceColor.White)
                    : null;
            }

            Array.Copy(mirrored, _squares, SquareCount);
            _sideToMove = _sideToMove == PieceColor.White ? PieceColor.Black : PieceColor.White;
            _enPassantSquare = null;
            MarkChanged();
        }
    }

    /// <summary>Serialises the position as a full six field FEN string.</summary>
    public string ToFen()
    {
        var builder = new StringBuilder(80);

        for (int rank = 7; rank >= 0; rank--)
        {
            int empty = 0;
            for (int file = 0; file < 8; file++)
            {
                Piece? piece = _squares[SquareIndex(file, rank)];
                if (piece is null)
                {
                    empty++;
                    continue;
                }

                if (empty > 0)
                {
                    builder.Append(empty.ToString(CultureInfo.InvariantCulture));
                    empty = 0;
                }

                builder.Append(piece.Value.Symbol);
            }

            if (empty > 0)
            {
                builder.Append(empty.ToString(CultureInfo.InvariantCulture));
            }

            if (rank > 0)
            {
                builder.Append('/');
            }
        }

        builder.Append(' ').Append(_sideToMove == PieceColor.White ? 'w' : 'b');
        builder.Append(' ').Append(FormatCastlingRights(_castlingRights));
        builder.Append(' ').Append(_enPassantSquare.HasValue ? SquareName(_enPassantSquare.Value) : "-");
        builder.Append(' ').Append(_halfmoveClock.ToString(CultureInfo.InvariantCulture));
        builder.Append(' ').Append(_fullmoveNumber.ToString(CultureInfo.InvariantCulture));

        return builder.ToString();
    }

    /// <summary>The position drawn as text, one rank per line, a dot for an empty square.</summary>
    public string ToAscii()
    {
        var builder = new StringBuilder(8 * 16);

        for (int rank = 7; rank >= 0; rank--)
        {
            for (int file = 0; file < 8; file++)
            {
                if (file > 0)
                {
                    builder.Append(' ');
                }

                Piece? piece = _squares[SquareIndex(file, rank)];
                builder.Append(piece?.Symbol ?? '.');
            }

            if (rank > 0)
            {
                builder.Append('\n');
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// Reads a FEN string. Only the piece placement field is required; the remaining
    /// fields fall back to defaults so partial FENs pasted from other tools still load.
    /// </summary>
    public static bool TryParseFen(string? fen, out ChessPosition position, out string errorKey)
    {
        position = new ChessPosition();
        errorKey = string.Empty;

        if (string.IsNullOrWhiteSpace(fen))
        {
            errorKey = "fen_empty";
            return false;
        }

        string[] fields = fen.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string[] ranks = fields[0].Split('/');
        if (ranks.Length != 8)
        {
            errorKey = "fen_rank_count";
            return false;
        }

        var squares = new Piece?[SquareCount];
        for (int i = 0; i < 8; i++)
        {
            int rank = 7 - i;
            int file = 0;

            foreach (char symbol in ranks[i])
            {
                if (char.IsDigit(symbol))
                {
                    file += symbol - '0';
                    continue;
                }

                Piece? piece = Piece.FromSymbol(symbol);
                if (piece is null)
                {
                    errorKey = "fen_bad_symbol";
                    return false;
                }

                if (file > 7)
                {
                    errorKey = "fen_rank_length";
                    return false;
                }

                squares[SquareIndex(file, rank)] = piece;
                file++;
            }

            if (file != 8)
            {
                errorKey = "fen_rank_length";
                return false;
            }
        }

        Array.Copy(squares, position._squares, SquareCount);

        if (fields.Length > 1)
        {
            if (fields[1] is "w" or "W")
            {
                position._sideToMove = PieceColor.White;
            }
            else if (fields[1] is "b" or "B")
            {
                position._sideToMove = PieceColor.Black;
            }
            else
            {
                errorKey = "fen_bad_side";
                return false;
            }
        }

        if (fields.Length > 2 && !TryParseCastlingRights(fields[2], out position._castlingRights))
        {
            errorKey = "fen_bad_castling";
            return false;
        }

        if (fields.Length > 3 && fields[3] != "-")
        {
            int? square = ParseSquareName(fields[3]);
            if (square is null)
            {
                errorKey = "fen_bad_en_passant";
                return false;
            }

            position._enPassantSquare = square;
        }

        if (fields.Length > 4 &&
            int.TryParse(fields[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out int halfmove))
        {
            position._halfmoveClock = Math.Max(0, halfmove);
        }

        if (fields.Length > 5 &&
            int.TryParse(fields[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out int fullmove))
        {
            position._fullmoveNumber = Math.Max(1, fullmove);
        }

        return true;
    }

    /// <summary>
    /// Reports everything that makes this an impossible chess position. Book diagrams are
    /// allowed to be unusual, so most findings are warnings rather than hard errors.
    /// </summary>
    public IReadOnlyList<PositionIssue> Validate()
    {
        var issues = new List<PositionIssue>();

        int whiteKings = 0;
        int blackKings = 0;
        int whitePawns = 0;
        int blackPawns = 0;
        int whitePieces = 0;
        int blackPieces = 0;
        int whiteKingSquare = -1;
        int blackKingSquare = -1;
        bool pawnOnBackRank = false;

        for (int square = 0; square < SquareCount; square++)
        {
            if (_squares[square] is not { } piece)
            {
                continue;
            }

            bool isWhite = piece.Color == PieceColor.White;
            if (isWhite)
            {
                whitePieces++;
            }
            else
            {
                blackPieces++;
            }

            switch (piece.Type)
            {
                case PieceType.King when isWhite:
                    whiteKings++;
                    whiteKingSquare = square;
                    break;

                case PieceType.King:
                    blackKings++;
                    blackKingSquare = square;
                    break;

                case PieceType.Pawn:
                    if (isWhite)
                    {
                        whitePawns++;
                    }
                    else
                    {
                        blackPawns++;
                    }

                    if (RankOf(square) is 0 or 7)
                    {
                        pawnOnBackRank = true;
                    }

                    break;
            }
        }

        if (whiteKings == 0)
        {
            issues.Add(PositionIssue.Error("no_white_king"));
        }
        else if (whiteKings > 1)
        {
            issues.Add(PositionIssue.Error("too_many_white_kings", whiteKings));
        }

        if (blackKings == 0)
        {
            issues.Add(PositionIssue.Error("no_black_king"));
        }
        else if (blackKings > 1)
        {
            issues.Add(PositionIssue.Error("too_many_black_kings", blackKings));
        }

        if (whitePawns > 8)
        {
            issues.Add(PositionIssue.Warning("too_many_white_pawns", whitePawns));
        }

        if (blackPawns > 8)
        {
            issues.Add(PositionIssue.Warning("too_many_black_pawns", blackPawns));
        }

        if (whitePieces > 16)
        {
            issues.Add(PositionIssue.Warning("too_many_white_pieces", whitePieces));
        }

        if (blackPieces > 16)
        {
            issues.Add(PositionIssue.Warning("too_many_black_pieces", blackPieces));
        }

        if (pawnOnBackRank)
        {
            issues.Add(PositionIssue.Warning("pawn_on_back_rank"));
        }

        if (whiteKingSquare >= 0 && blackKingSquare >= 0 && AreAdjacent(whiteKingSquare, blackKingSquare))
        {
            issues.Add(PositionIssue.Error("kings_adjacent"));
        }

        return issues;
    }

    /// <summary>
    /// Suspends change notifications until the returned scope is disposed, then raises a
    /// single <see cref="Changed"/> event if anything actually changed.
    /// </summary>
    public IDisposable BeginBatch() => new BatchScope(this);

    private static bool AreAdjacent(int first, int second) =>
        Math.Abs(FileOf(first) - FileOf(second)) <= 1 &&
        Math.Abs(RankOf(first) - RankOf(second)) <= 1;

    private static string FormatCastlingRights(CastlingRights rights)
    {
        if (rights == CastlingRights.None)
        {
            return "-";
        }

        var builder = new StringBuilder(4);

        if (rights.HasFlag(CastlingRights.WhiteKingSide))
        {
            builder.Append('K');
        }

        if (rights.HasFlag(CastlingRights.WhiteQueenSide))
        {
            builder.Append('Q');
        }

        if (rights.HasFlag(CastlingRights.BlackKingSide))
        {
            builder.Append('k');
        }

        if (rights.HasFlag(CastlingRights.BlackQueenSide))
        {
            builder.Append('q');
        }

        return builder.ToString();
    }

    private static bool TryParseCastlingRights(string field, out CastlingRights rights)
    {
        rights = CastlingRights.None;
        if (field == "-")
        {
            return true;
        }

        foreach (char symbol in field)
        {
            switch (symbol)
            {
                case 'K':
                    rights |= CastlingRights.WhiteKingSide;
                    break;

                case 'Q':
                    rights |= CastlingRights.WhiteQueenSide;
                    break;

                case 'k':
                    rights |= CastlingRights.BlackKingSide;
                    break;

                case 'q':
                    rights |= CastlingRights.BlackQueenSide;
                    break;

                default:
                    return false;
            }
        }

        return true;
    }

    private void MarkChanged() => _changedWhileSuppressed = true;

    private void RaiseChanged()
    {
        if (_suppressDepth > 0)
        {
            _changedWhileSuppressed = true;
            return;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private sealed class BatchScope : IDisposable
    {
        private readonly ChessPosition _position;
        private bool _disposed;

        public BatchScope(ChessPosition position)
        {
            _position = position;
            _position._suppressDepth++;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _position._suppressDepth--;

            if (_position._suppressDepth != 0 || !_position._changedWhileSuppressed)
            {
                return;
            }

            _position._changedWhileSuppressed = false;
            _position.Changed?.Invoke(_position, EventArgs.Empty);
        }
    }
}
