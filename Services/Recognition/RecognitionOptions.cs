using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace ChessReader.Services.Recognition;

/// <summary>
/// Everything about the neural network that is not code: input size, normalisation
/// constants and where to look for the model file. Loaded from
/// <c>Config/recognition.json</c> so a different model can be used without rebuilding.
/// </summary>
public sealed class RecognitionOptions
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public int InputSize { get; set; } = 300;

    public float[] NormalizationMean { get; set; } = { 0.485f, 0.456f, 0.406f };

    public float[] NormalizationStd { get; set; } = { 0.229f, 0.224f, 0.225f };

    public string ModelFilePattern { get; set; } = "*.pt";

    /// <summary>
    /// Folders searched for the model file, in order. Relative entries are resolved
    /// against the application folder and environment variables are expanded.
    /// </summary>
    public string[] ModelSearchPaths { get; set; } =
    {
        "Models",
        "fenify-main"
    };

    public static RecognitionOptions Load(string configPath)
    {
        if (!File.Exists(configPath))
        {
            return new RecognitionOptions();
        }

        try
        {
            using FileStream stream = File.OpenRead(configPath);
            return JsonSerializer.Deserialize<RecognitionOptions>(stream, JsonOptions) ?? new RecognitionOptions();
        }
        catch (Exception)
        {
            return new RecognitionOptions();
        }
    }

    /// <summary>Expands the configured search paths into absolute folder paths.</summary>
    public IEnumerable<string> ResolveSearchFolders(string applicationFolder)
    {
        foreach (string entry in ModelSearchPaths)
        {
            if (string.IsNullOrWhiteSpace(entry))
            {
                continue;
            }

            string expanded = Environment.ExpandEnvironmentVariables(entry);
            yield return Path.IsPathRooted(expanded)
                ? Path.GetFullPath(expanded)
                : Path.GetFullPath(Path.Combine(applicationFolder, expanded));
        }
    }
}
