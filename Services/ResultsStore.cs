using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ChessReader.Services;

/// <summary>One saved position, as stored in the results file.</summary>
public sealed record SavedResult(string Source, string Fen);

/// <summary>
/// Appends recognised positions to a plain text file, one record per line, in the
/// <c>source | FEN</c> format the previous version produced so existing files keep working.
/// </summary>
public sealed class ResultsStore
{
    private const string Separator = " | ";

    private readonly object _sync = new();

    public ResultsStore(string filePath)
    {
        FilePath = filePath;
    }

    public string FilePath { get; private set; }

    /// <summary>Number of records currently in the file.</summary>
    public int Count { get; private set; }

    /// <summary>Points the store at another file and recounts its records.</summary>
    public void SetFilePath(string filePath)
    {
        lock (_sync)
        {
            FilePath = filePath;
        }

        Refresh();
    }

    /// <summary>Re-reads the record count from disk, for instance after an external edit.</summary>
    public void Refresh()
    {
        lock (_sync)
        {
            Count = CountLines();
        }
    }

    /// <summary>
    /// Appends one record. Line breaks inside the source name or the FEN are folded into
    /// spaces so a record can never span two lines.
    /// </summary>
    public async Task<SavedResult> AppendAsync(string source, string fen)
    {
        var record = new SavedResult(Sanitize(source), Sanitize(fen));
        string line = record.Source + Separator + record.Fen + Environment.NewLine;

        string path;
        lock (_sync)
        {
            path = FilePath;
        }

        string? folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }

        await File.AppendAllTextAsync(path, line, new UTF8Encoding(false)).ConfigureAwait(false);

        lock (_sync)
        {
            Count++;
        }

        return record;
    }

    /// <summary>Reads back the most recent records, newest first.</summary>
    public IReadOnlyList<SavedResult> ReadRecent(int maximum)
    {
        string path;
        lock (_sync)
        {
            path = FilePath;
        }

        if (!File.Exists(path))
        {
            return Array.Empty<SavedResult>();
        }

        try
        {
            return File.ReadLines(path)
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .Reverse()
                .Take(maximum)
                .Select(ParseLine)
                .ToList();
        }
        catch (IOException)
        {
            return Array.Empty<SavedResult>();
        }
    }

    private static SavedResult ParseLine(string line)
    {
        int index = line.IndexOf(Separator, StringComparison.Ordinal);
        return index < 0
            ? new SavedResult(string.Empty, line.Trim())
            : new SavedResult(line[..index].Trim(), line[(index + Separator.Length)..].Trim());
    }

    private static string Sanitize(string value) =>
        value.Replace('\r', ' ').Replace('\n', ' ').Trim();

    private int CountLines()
    {
        try
        {
            return File.Exists(FilePath)
                ? File.ReadLines(FilePath).Count(line => !string.IsNullOrWhiteSpace(line))
                : 0;
        }
        catch (IOException)
        {
            return 0;
        }
    }
}
