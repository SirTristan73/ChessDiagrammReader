using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace ChessReader.Services.Imaging;

/// <summary>
/// Which picture formats the app accepts. Loaded from <c>Config/images.json</c> so the
/// same list drives the file picker, folder browsing and clipboard file paste.
/// </summary>
public sealed class ImageFormatOptions
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private HashSet<string> _lookup = new(StringComparer.OrdinalIgnoreCase);

    public string[] SupportedExtensions { get; set; } =
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp"
    };

    public static ImageFormatOptions Load(string configPath)
    {
        ImageFormatOptions options;

        try
        {
            if (File.Exists(configPath))
            {
                using FileStream stream = File.OpenRead(configPath);
                options = JsonSerializer.Deserialize<ImageFormatOptions>(stream, JsonOptions) ?? new ImageFormatOptions();
            }
            else
            {
                options = new ImageFormatOptions();
            }
        }
        catch (Exception)
        {
            options = new ImageFormatOptions();
        }

        options.Rebuild();
        return options;
    }

    /// <summary>True when a file extension such as <c>.png</c> is one we can decode.</summary>
    public bool IsSupported(string? extension) =>
        !string.IsNullOrWhiteSpace(extension) && _lookup.Contains(Normalize(extension));

    public bool IsSupportedFile(string path) => IsSupported(Path.GetExtension(path));

    /// <summary>Extensions in the form the file picker expects.</summary>
    public IReadOnlyList<string> PickerExtensions => _lookup.OrderBy(value => value, StringComparer.Ordinal).ToList();

    private void Rebuild() =>
        _lookup = SupportedExtensions
            .Where(extension => !string.IsNullOrWhiteSpace(extension))
            .Select(Normalize)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static string Normalize(string extension)
    {
        string trimmed = extension.Trim();
        return trimmed.StartsWith('.') ? trimmed.ToLowerInvariant() : "." + trimmed.ToLowerInvariant();
    }
}
