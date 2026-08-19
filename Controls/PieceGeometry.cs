using System.Collections.Generic;
using ChessReader.Chess;

namespace ChessReader.Controls;

/// <summary>How one outline of a piece is painted.</summary>
public enum PiecePathRole
{
    /// <summary>Filled with the piece colour and outlined with its contrast colour.</summary>
    Body,

    /// <summary>Painted in the contrast colour: the bishop slit, the knight eye.</summary>
    Detail
}

/// <summary>One outline of a piece, in the 100 by 100 design box.</summary>
public sealed record PiecePath(string Data, PiecePathRole Role);

/// <summary>
/// Vector artwork for the six piece kinds, drawn in a 100 by 100 box with the base
/// resting near the bottom edge. Paths beat the Unicode chess glyphs here: they stay
/// sharp at any board size, they centre exactly inside a square instead of sitting on a
/// font baseline, and they do not depend on which symbol font Windows happens to pick.
/// </summary>
public static class PieceGeometry
{
    /// <summary>Width and height of the coordinate space the paths are drawn in.</summary>
    public const double DesignSize = 100;

    private static readonly PiecePath[] Pawn =
    {
        new("M 50 13 C 58.3 13 65 19.7 65 28 C 65 32.6 62.9 36.7 59.6 39.4 " +
            "C 65.5 44.3 69 52 69 60 L 31 60 C 31 52 34.5 44.3 40.4 39.4 " +
            "C 37.1 36.7 35 32.6 35 28 C 35 19.7 41.7 13 50 13 Z", PiecePathRole.Body),
        new("M 28 64 L 72 64 C 72 73 76 81 82 87 L 18 87 C 24 81 28 73 28 64 Z", PiecePathRole.Body)
    };

    private static readonly PiecePath[] Rook =
    {
        new("M 21 12 L 35 12 L 35 21 L 43 21 L 43 12 L 57 12 L 57 21 L 65 21 L 65 12 " +
            "L 79 12 L 79 33 L 70 42 L 70 62 L 80 73 L 80 87 L 20 87 L 20 73 L 30 62 " +
            "L 30 42 L 21 33 Z", PiecePathRole.Body)
    };

    // The knight looks left. Drawn clockwise from the ear: down the forehead, along the
    // muzzle to the nose, back under the jaw to the chest, across the neck, then up the
    // mane. It stands on the same base as the other pieces so the set reads as one set.
    private static readonly PiecePath[] Knight =
    {
        new("M 70 6 L 62 18 L 51 11 C 44 15 36 18 29 23 C 20 30 12 40 7 49 " +
            "C 4 54 7 61 13 62 L 28 59 C 32 64 36 68 40 69 C 45 68 47 64 47 59 " +
            "C 47 64 44 69 42 74 L 70 74 C 71 60 74 46 77 32 C 80 20 77 9 70 6 Z",
            PiecePathRole.Body),
        new("M 30 74 L 70 74 C 70 80 75 85 82 88 L 18 88 C 25 85 30 80 30 74 Z",
            PiecePathRole.Body),
        new("M 30 30 C 32.8 30 35 32.2 35 35 C 35 37.8 32.8 40 30 40 " +
            "C 27.2 40 25 37.8 25 35 C 25 32.2 27.2 30 30 30 Z", PiecePathRole.Detail)
    };

    private static readonly PiecePath[] Bishop =
    {
        new("M 50 6 C 53.9 6 57 9.1 57 13 C 57 16.9 53.9 20 50 20 " +
            "C 46.1 20 43 16.9 43 13 C 43 9.1 46.1 6 50 6 Z", PiecePathRole.Body),
        new("M 50 18 C 63 28 72 43 72 54 C 72 62 63 67 50 67 " +
            "C 37 67 28 62 28 54 C 28 43 37 28 50 18 Z", PiecePathRole.Body),
        new("M 27 70 L 73 70 C 73 78 77 83 82 87 L 18 87 C 23 83 27 78 27 70 Z", PiecePathRole.Body),
        new("M 47 29 L 58 43 L 54 46 L 43 32 Z", PiecePathRole.Detail)
    };

    private static readonly PiecePath[] Queen =
    {
        new("M 15 12 A 6 6 0 1 0 15 24 A 6 6 0 1 0 15 12 Z", PiecePathRole.Body),
        new("M 32 6 A 6 6 0 1 0 32 18 A 6 6 0 1 0 32 6 Z", PiecePathRole.Body),
        new("M 50 3 A 6 6 0 1 0 50 15 A 6 6 0 1 0 50 3 Z", PiecePathRole.Body),
        new("M 68 6 A 6 6 0 1 0 68 18 A 6 6 0 1 0 68 6 Z", PiecePathRole.Body),
        new("M 85 12 A 6 6 0 1 0 85 24 A 6 6 0 1 0 85 12 Z", PiecePathRole.Body),
        new("M 15 24 L 25 55 L 75 55 L 85 24 L 71 41 L 62 16 L 50 37 L 38 16 L 29 41 Z",
            PiecePathRole.Body),
        new("M 24 58 L 76 58 L 76 66 L 24 66 Z", PiecePathRole.Body),
        new("M 26 69 L 74 69 C 74 77 78 83 83 87 L 17 87 C 22 83 26 77 26 69 Z", PiecePathRole.Body)
    };

    // The king carries a cross, a wide head and a collar band. The collar is what keeps
    // it from reading as a bishop once the piece is only a few dozen pixels tall.
    private static readonly PiecePath[] King =
    {
        new("M 45 3 L 55 3 L 55 13 L 65 13 L 65 23 L 55 23 L 55 32 L 45 32 L 45 23 " +
            "L 35 23 L 35 13 L 45 13 Z", PiecePathRole.Body),
        new("M 50 30 C 65 30 76 39 76 50 C 76 57 71 62 64 65 L 36 65 " +
            "C 29 62 24 57 24 50 C 24 39 35 30 50 30 Z", PiecePathRole.Body),
        new("M 30 68 L 70 68 L 70 75 L 30 75 Z", PiecePathRole.Body),
        new("M 27 78 L 73 78 C 73 82 77 85 82 88 L 18 88 C 23 85 27 82 27 78 Z", PiecePathRole.Body)
    };

    /// <summary>The outlines that make up one piece kind, drawn back to front.</summary>
    public static IReadOnlyList<PiecePath> For(PieceType type) => type switch
    {
        PieceType.King => King,
        PieceType.Queen => Queen,
        PieceType.Rook => Rook,
        PieceType.Bishop => Bishop,
        PieceType.Knight => Knight,
        _ => Pawn
    };
}
