using System;
using System.Threading.Tasks;
using ChessReader.Services.Recognition;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace ChessReader.Services.Imaging;

/// <summary>Width and height of a decoded picture, in pixels.</summary>
public readonly record struct ImageSize(uint Width, uint Height);

/// <summary>
/// Decoding and preprocessing of diagram pictures. The preprocessing mirrors the
/// transform chain the model was trained with: greyscale, squashed to a square, scaled
/// to 0..1. Normalisation itself belongs to the recognizer.
/// </summary>
public static class ImageService
{
    // Rec. 601 luma, the same weights PIL uses when converting to greyscale.
    private const int RedWeight = 299;
    private const int GreenWeight = 587;
    private const int BlueWeight = 114;

    /// <summary>Reads the pixel dimensions without decoding the whole picture.</summary>
    public static async Task<ImageSize> GetSizeAsync(byte[] encodedImage)
    {
        using IRandomAccessStream stream = await CreateStreamAsync(encodedImage).ConfigureAwait(false);
        BitmapDecoder decoder = await BitmapDecoder.CreateAsync(stream);
        return new ImageSize(decoder.PixelWidth, decoder.PixelHeight);
    }

    /// <summary>
    /// Produces the square greyscale buffer the model expects. Transparent areas are
    /// composited onto white so diagrams copied with an alpha channel still read as
    /// dark pieces on a light board.
    /// </summary>
    public static async Task<ModelInput> PrepareForModelAsync(byte[] encodedImage, int size)
    {
        using IRandomAccessStream stream = await CreateStreamAsync(encodedImage).ConfigureAwait(false);
        BitmapDecoder decoder = await BitmapDecoder.CreateAsync(stream);

        var transform = new BitmapTransform
        {
            ScaledWidth = (uint)size,
            ScaledHeight = (uint)size,
            InterpolationMode = BitmapInterpolationMode.Fant
        };

        PixelDataProvider provider = await decoder.GetPixelDataAsync(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Straight,
            transform,
            ExifOrientationMode.RespectExifOrientation,
            ColorManagementMode.DoNotColorManage);

        byte[] bgra = provider.DetachPixelData();
        int pixelCount = size * size;

        if (bgra.Length < pixelCount * 4)
        {
            throw new RecognitionException("image_decode_failed");
        }

        var grayscale = new float[pixelCount];
        for (int i = 0; i < pixelCount; i++)
        {
            int offset = i * 4;
            int blue = bgra[offset];
            int green = bgra[offset + 1];
            int red = bgra[offset + 2];
            int alpha = bgra[offset + 3];

            if (alpha < 255)
            {
                int inverse = 255 - alpha;
                red = ((red * alpha) + (255 * inverse)) / 255;
                green = ((green * alpha) + (255 * inverse)) / 255;
                blue = ((blue * alpha) + (255 * inverse)) / 255;
            }

            int luma = ((red * RedWeight) + (green * GreenWeight) + (blue * BlueWeight)) / 1000;
            grayscale[i] = luma / 255f;
        }

        return new ModelInput(grayscale, size);
    }

    /// <summary>Copies raw bytes into a stream the Windows imaging APIs can read.</summary>
    public static async Task<IRandomAccessStream> CreateStreamAsync(byte[] encodedImage)
    {
        ArgumentNullException.ThrowIfNull(encodedImage);

        var stream = new InMemoryRandomAccessStream();
        try
        {
            using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
            {
                writer.WriteBytes(encodedImage);
                await writer.StoreAsync();
                await writer.FlushAsync();
                writer.DetachStream();
            }

            stream.Seek(0);
            return stream;
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }
}
