using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TorchSharp;
using static TorchSharp.torch;

namespace ChessReader.Services.Recognition;

/// <summary>
/// Runs the Fenify TorchScript model through TorchSharp. The model reads a 300x300
/// greyscale board and returns 13 scores for each of the 64 squares in one pass, so no
/// square splitting or board detection happens on our side.
/// </summary>
public sealed class FenifyBoardRecognizer : IBoardRecognizer
{
    private readonly RecognitionOptions _options;
    private readonly string _applicationFolder;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private jit.ScriptModule<Tensor, Tensor>? _model;
    private bool _disposed;

    public FenifyBoardRecognizer(RecognitionOptions options, string applicationFolder)
    {
        _options = options;
        _applicationFolder = applicationFolder;
    }

    public bool IsModelLoaded => _model is not null;

    public string? ModelPath { get; private set; }

    public int InputSize => _options.InputSize;

    /// <summary>Searches the configured folders and returns the first model file found.</summary>
    public string? FindModelFile()
    {
        foreach (string folder in _options.ResolveSearchFolders(_applicationFolder))
        {
            if (!Directory.Exists(folder))
            {
                continue;
            }

            string? candidate = Directory
                .EnumerateFiles(folder, _options.ModelFilePattern, SearchOption.TopDirectoryOnly)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();

            if (candidate is not null)
            {
                return candidate;
            }
        }

        return null;
    }

    public async Task LoadModelAsync(string? preferredPath, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            string? path = !string.IsNullOrWhiteSpace(preferredPath) && File.Exists(preferredPath)
                ? preferredPath
                : FindModelFile();

            if (path is null)
            {
                throw new RecognitionException("model_not_found");
            }

            if (_model is not null && string.Equals(ModelPath, path, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            jit.ScriptModule<Tensor, Tensor> loaded;
            try
            {
                loaded = await Task.Run(() =>
                {
                    jit.ScriptModule<Tensor, Tensor> module = jit.load<Tensor, Tensor>(path);
                    module.eval();
                    return module;
                }, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                throw new RecognitionException("model_load_failed", exception);
            }

            _model?.Dispose();
            _model = loaded;
            ModelPath = path;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<BoardRecognition> RecognizeAsync(
        ModelInput input,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (input.Size != _options.InputSize)
        {
            throw new RecognitionException("model_input_size");
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            jit.ScriptModule<Tensor, Tensor> model = _model ?? throw new RecognitionException("model_not_loaded");

            return await Task.Run(() => Run(model, input), cancellationToken).ConfigureAwait(false);
        }
        catch (RecognitionException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            throw new RecognitionException("recognition_failed", exception);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _model?.Dispose();
        _model = null;
        _gate.Dispose();
    }

    private BoardRecognition Run(jit.ScriptModule<Tensor, Tensor> model, ModelInput input)
    {
        int size = input.Size;
        int plane = size * size;

        // The training pipeline converted to greyscale, then normalised the single
        // intensity with the ImageNet constants once per colour channel.
        var data = new float[3 * plane];
        for (int channel = 0; channel < 3; channel++)
        {
            float mean = _options.NormalizationMean[channel];
            float std = _options.NormalizationStd[channel];
            int offset = channel * plane;

            for (int i = 0; i < plane; i++)
            {
                data[offset + i] = (input.Pixels[i] - mean) / std;
            }
        }

        var stopwatch = Stopwatch.StartNew();

        // The scripted model already ends in a softmax, so its output is a probability
        // per class and the winning class is simply the largest of the 13 values.
        using IDisposable noGrad = no_grad();
        using Tensor batch = tensor(data, new long[] { 1, 3, size, size });
        using Tensor output = model.call(batch);
        using Tensor squeezed = output.squeeze();
        using Tensor predicted = squeezed.argmax(dim: 1).to(ScalarType.Int64).contiguous();

        long[] classes = predicted.data<long>().ToArray();

        stopwatch.Stop();

        if (classes.Length != Chess.ChessPosition.SquareCount)
        {
            throw new RecognitionException("model_output_shape");
        }

        return new BoardRecognition(
            classes.Select(value => (int)value).ToArray(),
            stopwatch.Elapsed);
    }
}
