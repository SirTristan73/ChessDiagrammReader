namespace ChessReader.Services.Localization;

/// <summary>
/// One installed language, described by the <c>_language.json</c> file inside its folder.
/// Nothing about a language is compiled into the app: adding a folder adds a language.
/// </summary>
public sealed class LanguageInfo
{
    public required string Code { get; init; }

    /// <summary>Name of the language written in that language, e.g. Українська.</summary>
    public required string NativeName { get; init; }

    /// <summary>Name of the language in English, used for sorting and diagnostics.</summary>
    public string EnglishName { get; init; } = string.Empty;

    /// <summary>Short badge shown next to the name in the language picker.</summary>
    public string Badge { get; init; } = string.Empty;

    /// <summary>Folder the translation files were loaded from.</summary>
    public string FolderPath { get; init; } = string.Empty;

    public string DisplayName => string.IsNullOrWhiteSpace(Badge)
        ? NativeName
        : $"{Badge}  {NativeName}";

    public override string ToString() => DisplayName;
}
