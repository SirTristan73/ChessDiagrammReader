using System;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Streams;

namespace ChessReader.Services;

/// <summary>A picture taken from the clipboard.</summary>
/// <param name="Bytes">The encoded picture.</param>
/// <param name="FileName">File name when the clipboard held a file, otherwise null.</param>
public sealed record ClipboardImage(byte[] Bytes, string? FileName);

/// <summary>Reads pictures from and writes text to the Windows clipboard.</summary>
public static class ClipboardService
{
    /// <summary>
    /// Returns the picture on the clipboard, either a bitmap copied from another app or
    /// the first image file copied in Explorer. Returns null when there is no picture.
    /// </summary>
    public static async Task<ClipboardImage?> TryGetImageAsync(Func<string, bool> isSupportedExtension)
    {
        DataPackageView view = Clipboard.GetContent();

        if (view.Contains(StandardDataFormats.Bitmap))
        {
            RandomAccessStreamReference reference = await view.GetBitmapAsync();
            using IRandomAccessStreamWithContentType stream = await reference.OpenReadAsync();
            byte[] bytes = await ReadAllBytesAsync(stream);
            if (bytes.Length > 0)
            {
                return new ClipboardImage(bytes, null);
            }
        }

        if (view.Contains(StandardDataFormats.StorageItems))
        {
            foreach (IStorageItem item in await view.GetStorageItemsAsync())
            {
                if (item is not StorageFile file || !isSupportedExtension(file.FileType))
                {
                    continue;
                }

                using IRandomAccessStream stream = await file.OpenReadAsync();
                byte[] bytes = await ReadAllBytesAsync(stream);
                if (bytes.Length > 0)
                {
                    return new ClipboardImage(bytes, file.Name);
                }
            }
        }

        return null;
    }

    /// <summary>Puts text on the clipboard and flushes it so it survives closing the app.</summary>
    public static bool TrySetText(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        try
        {
            var package = new DataPackage { RequestedOperation = DataPackageOperation.Copy };
            package.SetText(text);
            Clipboard.SetContent(package);

            try
            {
                Clipboard.Flush();
            }
            catch (Exception)
            {
                // Flushing is best effort: some shells refuse it while another app owns the clipboard.
            }

            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static async Task<byte[]> ReadAllBytesAsync(IRandomAccessStream stream)
    {
        uint length = (uint)stream.Size;
        if (length == 0)
        {
            return Array.Empty<byte>();
        }

        using var reader = new DataReader(stream.GetInputStreamAt(0));
        await reader.LoadAsync(length);

        var bytes = new byte[length];
        reader.ReadBytes(bytes);
        return bytes;
    }
}
