using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace ChessReader.Services.Localization;

/// <summary>
/// Loads every user visible string from <c>Localization/&lt;language&gt;/&lt;purpose&gt;.json</c>.
/// A key is written as <c>purpose.name</c>, for example <c>commands.open_image</c>, and is
/// resolved against the active language first and against the fallback language after that.
/// </summary>
public sealed class LocalizationService
{
    private const string IndexFileName = "index.json";
    private const string LanguageMetaFileName = "_language.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly Dictionary<string, LanguageInfo> _languages = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Dictionary<string, string>> _tables = new(StringComparer.OrdinalIgnoreCase);

    private Dictionary<string, string> _current = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _fallback = new(StringComparer.OrdinalIgnoreCase);

    public static LocalizationService Instance { get; } = new();

    /// <summary>Raised after the active language changed and all tables are in place.</summary>
    public event EventHandler? LanguageChanged;

    public IReadOnlyList<LanguageInfo> AvailableLanguages { get; private set; } = Array.Empty<LanguageInfo>();

    public LanguageInfo? CurrentLanguage { get; private set; }

    /// <summary>Language used whenever a key is missing from the active language.</summary>
    public string FallbackLanguageCode { get; private set; } = "en";

    /// <summary>Language selected on the very first run, before the user picks one.</summary>
    public string DefaultLanguageCode { get; private set; } = "en";

    /// <summary>Folder the translations were loaded from. Empty when loading failed.</summary>
    public string RootFolder { get; private set; } = string.Empty;

    /// <summary>Problems met while loading, surfaced by the diagnostics panel.</summary>
    public IReadOnlyList<string> LoadDiagnostics { get; private set; } = Array.Empty<string>();

    public string this[string key] => Get(key);

    /// <summary>
    /// Scans the translation folder and loads every language it finds. Safe to call once
    /// at startup; later calls reload from disk, which is handy while editing translations.
    /// </summary>
    public void Load(string rootFolder)
    {
        var diagnostics = new List<string>();

        _languages.Clear();
        _tables.Clear();
        RootFolder = rootFolder;

        if (!Directory.Exists(rootFolder))
        {
            diagnostics.Add($"Translation folder not found: {rootFolder}");
            LoadDiagnostics = diagnostics;
            AvailableLanguages = Array.Empty<LanguageInfo>();
            return;
        }

        ReadIndex(rootFolder, diagnostics);

        foreach (string folder in Directory.EnumerateDirectories(rootFolder))
        {
            LanguageInfo? language = ReadLanguage(folder, diagnostics, out Dictionary<string, string> table);
            if (language is null)
            {
                continue;
            }

            _languages[language.Code] = language;
            _tables[language.Code] = table;
        }

        AvailableLanguages = _languages.Values
            .OrderBy(language => language.EnglishName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(language => language.Code, StringComparer.OrdinalIgnoreCase)
            .ToList();

        _fallback = _tables.TryGetValue(FallbackLanguageCode, out Dictionary<string, string>? fallbackTable)
            ? fallbackTable
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        LoadDiagnostics = diagnostics;
    }

    /// <summary>
    /// Picks the language to start with: the stored preference, then the operating system
    /// language, then the default from <c>index.json</c>, then whatever is installed.
    /// </summary>
    public string ResolveStartupLanguage(string? preferredCode)
    {
        if (!string.IsNullOrWhiteSpace(preferredCode) && _languages.ContainsKey(preferredCode))
        {
            return preferredCode;
        }

        string systemCode = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        if (_languages.ContainsKey(systemCode))
        {
            return systemCode;
        }

        if (_languages.ContainsKey(DefaultLanguageCode))
        {
            return DefaultLanguageCode;
        }

        return AvailableLanguages.Count > 0 ? AvailableLanguages[0].Code : DefaultLanguageCode;
    }

    /// <summary>Switches the active language and notifies every localized element.</summary>
    public bool SetLanguage(string code)
    {
        if (string.IsNullOrWhiteSpace(code) ||
            !_languages.TryGetValue(code, out LanguageInfo? language) ||
            !_tables.TryGetValue(code, out Dictionary<string, string>? table))
        {
            return false;
        }

        if (CurrentLanguage is not null && string.Equals(CurrentLanguage.Code, language.Code, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        CurrentLanguage = language;
        _current = table;

        LanguageChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>
    /// Returns the translated string for <paramref name="key"/>. Missing keys come back
    /// bracketed so a gap in a translation file is obvious instead of silently empty.
    /// </summary>
    public string Get(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return string.Empty;
        }

        if (_current.TryGetValue(key, out string? value))
        {
            return value;
        }

        return _fallback.TryGetValue(key, out string? fallbackValue) ? fallbackValue : $"[{key}]";
    }

    /// <summary>Translated string with <c>{0}</c> style placeholders filled in.</summary>
    public string Format(string key, params object?[] arguments)
    {
        string pattern = Get(key);
        if (arguments.Length == 0)
        {
            return pattern;
        }

        try
        {
            return string.Format(CultureInfo.CurrentCulture, pattern, arguments);
        }
        catch (FormatException)
        {
            return pattern;
        }
    }

    /// <summary>True when the active language defines the key itself.</summary>
    public bool Contains(string key) => _current.ContainsKey(key);

    private void ReadIndex(string rootFolder, ICollection<string> diagnostics)
    {
        string indexPath = Path.Combine(rootFolder, IndexFileName);
        if (!File.Exists(indexPath))
        {
            return;
        }

        try
        {
            using FileStream stream = File.OpenRead(indexPath);
            LocalizationIndex? index = JsonSerializer.Deserialize<LocalizationIndex>(stream, JsonOptions);
            if (index is null)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(index.DefaultLanguage))
            {
                DefaultLanguageCode = index.DefaultLanguage;
            }

            if (!string.IsNullOrWhiteSpace(index.FallbackLanguage))
            {
                FallbackLanguageCode = index.FallbackLanguage;
            }
        }
        catch (Exception exception)
        {
            diagnostics.Add($"{IndexFileName}: {exception.Message}");
        }
    }

    private static LanguageInfo? ReadLanguage(
        string folder,
        ICollection<string> diagnostics,
        out Dictionary<string, string> table)
    {
        table = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        string metaPath = Path.Combine(folder, LanguageMetaFileName);
        if (!File.Exists(metaPath))
        {
            diagnostics.Add($"{Path.GetFileName(folder)}: {LanguageMetaFileName} is missing, folder skipped.");
            return null;
        }

        LanguageMeta? meta;
        try
        {
            using FileStream stream = File.OpenRead(metaPath);
            meta = JsonSerializer.Deserialize<LanguageMeta>(stream, JsonOptions);
        }
        catch (Exception exception)
        {
            diagnostics.Add($"{Path.GetFileName(folder)}/{LanguageMetaFileName}: {exception.Message}");
            return null;
        }

        if (meta is null)
        {
            return null;
        }

        string code = string.IsNullOrWhiteSpace(meta.Code) ? Path.GetFileName(folder) : meta.Code;

        foreach (string file in Directory.EnumerateFiles(folder, "*.json"))
        {
            string purpose = Path.GetFileNameWithoutExtension(file);
            if (purpose.StartsWith('_'))
            {
                continue;
            }

            try
            {
                using FileStream stream = File.OpenRead(file);
                Dictionary<string, string>? entries =
                    JsonSerializer.Deserialize<Dictionary<string, string>>(stream, JsonOptions);

                if (entries is null)
                {
                    continue;
                }

                foreach ((string name, string value) in entries)
                {
                    table[$"{purpose}.{name}"] = value;
                }
            }
            catch (Exception exception)
            {
                diagnostics.Add($"{code}/{Path.GetFileName(file)}: {exception.Message}");
            }
        }

        return new LanguageInfo
        {
            Code = code,
            NativeName = string.IsNullOrWhiteSpace(meta.NativeName) ? code : meta.NativeName,
            EnglishName = meta.EnglishName ?? code,
            Badge = meta.Badge ?? string.Empty,
            FolderPath = folder
        };
    }

    private sealed class LocalizationIndex
    {
        public string? DefaultLanguage { get; set; }

        public string? FallbackLanguage { get; set; }
    }

    private sealed class LanguageMeta
    {
        public string? Code { get; set; }

        public string? NativeName { get; set; }

        public string? EnglishName { get; set; }

        public string? Badge { get; set; }
    }
}
