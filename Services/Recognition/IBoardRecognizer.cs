using System;
using System.Threading;
using System.Threading.Tasks;

namespace ChessReader.Services.Recognition;

/// <summary>A greyscale image already scaled to the size the model expects.</summary>
/// <param name="Pixels">Row major intensities in the range 0..1, length = Size * Size.</param>
/// <param name="Size">Width and height of the square image.</param>
public readonly record struct ModelInput(float[] Pixels, int Size);

/// <summary>The model output for one board.</summary>
/// <param name="Classes">64 class indices ordered a1..h8, 0 = empty square.</param>
/// <param name="Duration">How long inference took, shown in the status line.</param>
public sealed record BoardRecognition(int[] Classes, TimeSpan Duration);

/// <summary>
/// Turns a picture of a chessboard into per square predictions. Kept behind an interface
/// so the rest of the app never depends on the machine learning runtime being present.
/// </summary>
public interface IBoardRecognizer : IDisposable
{
    /// <summary>True once a model file has been found and loaded into memory.</summary>
    bool IsModelLoaded { get; }

    /// <summary>Full path of the loaded model, or null when nothing is loaded yet.</summary>
    string? ModelPath { get; }

    /// <summary>Pixel size of the square image the model expects.</summary>
    int InputSize { get; }

    /// <summary>
    /// Finds and loads the model. <paramref name="preferredPath"/> wins when it exists,
    /// otherwise the configured search folders are scanned.
    /// </summary>
    Task LoadModelAsync(string? preferredPath, CancellationToken cancellationToken = default);

    /// <summary>Runs the model. Call <see cref="LoadModelAsync"/> first.</summary>
    Task<BoardRecognition> RecognizeAsync(ModelInput input, CancellationToken cancellationToken = default);
}

/// <summary>Raised for every recognition failure the user can act on.</summary>
public sealed class RecognitionException : Exception
{
    public RecognitionException(string messageKey, Exception? innerException = null)
        : base(messageKey, innerException)
    {
        MessageKey = messageKey;
    }

    /// <summary>Key inside <c>errors.json</c> describing what went wrong.</summary>
    public string MessageKey { get; }
}
