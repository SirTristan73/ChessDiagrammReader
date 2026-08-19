using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ChessReader.Chess;
using ChessReader.Services;
using ChessReader.Services.Appearance;
using ChessReader.Services.Imaging;
using ChessReader.Services.Localization;
using ChessReader.Services.Recognition;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace ChessReader.ViewModels;

/// <summary>
/// Drives the whole window. Every way of getting a picture into the app - opening a file,
/// pasting, dropping, stepping through a folder - ends in the same method, so recognition
/// and clipboard behaviour cannot differ between them.
/// </summary>
public sealed class MainViewModel : ObservableBase
{
    private readonly LocalizationService _localization = LocalizationService.Instance;
    private readonly AppSettings _settings;
    private readonly ImageFormatOptions _imageFormats;
    private readonly BoardThemeCatalog _boardThemes;
    private readonly IBoardRecognizer _recognizer;
    private readonly ResultsStore _results;
    private readonly IAppShell _shell;

    private readonly List<string> _folderImages = new();
    private int _folderIndex = -1;
    private int _clipboardCounter;

    private byte[]? _imageBytes;
    private string? _imageFilePath;
    private string _sourceName = string.Empty;

    private bool _syncingFen;
    private string _statusKey = "status.ready";
    private object?[] _statusArguments = Array.Empty<object?>();
    private bool _statusIncludesCopy;

    private BitmapImage? _previewImage;
    private string _sourceDetails = string.Empty;
    private string _fen = string.Empty;
    private string _ascii = string.Empty;
    private string _statusMessage = string.Empty;
    private InfoBarSeverity _statusSeverity = InfoBarSeverity.Informational;
    private bool _isBusy;
    private string _validationMessage = string.Empty;
    private InfoBarSeverity _validationSeverity = InfoBarSeverity.Success;
    private bool _hasValidationMessage;
    private string _lastSavedSource = string.Empty;
    private bool _isWhiteToMove = true;
    private LanguageInfo? _selectedLanguage;
    private BoardTheme _selectedBoardTheme = null!;
    private ImageSize? _imageSize;

    public MainViewModel(
        AppSettings settings,
        ImageFormatOptions imageFormats,
        BoardThemeCatalog boardThemes,
        IBoardRecognizer recognizer,
        ResultsStore results,
        IAppShell shell)
    {
        _settings = settings;
        _imageFormats = imageFormats;
        _boardThemes = boardThemes;
        _recognizer = recognizer;
        _results = results;
        _shell = shell;

        Position = new ChessPosition();
        Position.Changed += OnPositionChanged;

        Languages = new ObservableCollection<LanguageInfo>(_localization.AvailableLanguages);
        BoardThemes = new ObservableCollection<BoardTheme>(_boardThemes.Themes);
        _selectedBoardTheme = _boardThemes.Resolve(settings.BoardThemeId);
        _selectedLanguage = _localization.CurrentLanguage;
        _localization.LanguageChanged += (_, _) => RefreshLocalizedText();

        _results.Refresh();
        _lastSavedSource = _results.ReadRecent(1).FirstOrDefault()?.Source ?? string.Empty;
        _fen = Position.ToFen();
        _ascii = Position.ToAscii();

        RefreshLocalizedText();
    }

    /// <summary>The position shown on the board. The same instance for the whole session.</summary>
    public ChessPosition Position { get; }

    public ObservableCollection<LanguageInfo> Languages { get; }

    public ObservableCollection<BoardTheme> BoardThemes { get; }

    /// <summary>Colour scheme the board is drawn with.</summary>
    public BoardTheme SelectedBoardTheme
    {
        get => _selectedBoardTheme;
        set
        {
            if (value is null || !SetProperty(ref _selectedBoardTheme, value))
            {
                return;
            }

            _settings.BoardThemeId = value.Id;
            _settings.Save();
        }
    }

    public BitmapImage? PreviewImage
    {
        get => _previewImage;
        private set
        {
            if (SetProperty(ref _previewImage, value))
            {
                OnPropertyChanged(nameof(HasImage));
            }
        }
    }

    public bool HasImage => _imageBytes is not null;

    /// <summary>File name or clipboard label of the picture currently shown.</summary>
    public string SourceName
    {
        get => _sourceName;
        private set => SetProperty(ref _sourceName, value);
    }

    /// <summary>Pixel size and folder of the current picture.</summary>
    public string SourceDetails
    {
        get => _sourceDetails;
        private set => SetProperty(ref _sourceDetails, value);
    }

    /// <summary>Position in FEN. Editing this text applies it to the board straight away.</summary>
    public string Fen
    {
        get => _fen;
        set
        {
            if (SetProperty(ref _fen, value))
            {
                ApplyFenText(value);
            }
        }
    }

    public string Ascii
    {
        get => _ascii;
        private set => SetProperty(ref _ascii, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public InfoBarSeverity StatusSeverity
    {
        get => _statusSeverity;
        private set => SetProperty(ref _statusSeverity, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(IsIdle));
            }
        }
    }

    public bool IsIdle => !_isBusy;

    /// <summary>What is wrong with the position, or a confirmation that it is fine.</summary>
    public string ValidationMessage
    {
        get => _validationMessage;
        private set => SetProperty(ref _validationMessage, value);
    }

    public InfoBarSeverity ValidationSeverity
    {
        get => _validationSeverity;
        private set => SetProperty(ref _validationSeverity, value);
    }

    public bool HasValidationMessage
    {
        get => _hasValidationMessage;
        private set => SetProperty(ref _hasValidationMessage, value);
    }

    public string CounterText => _folderImages.Count > 0
        ? _localization.Format("labels.counter", _folderIndex + 1, _folderImages.Count)
        : _localization.Get("labels.counter_empty");

    public bool HasFolder => _folderImages.Count > 1;

    public string SavedCountText => _localization.Format("labels.saved_count", _results.Count);

    public string LastSavedText => string.IsNullOrEmpty(_lastSavedSource)
        ? string.Empty
        : _localization.Format("labels.last_saved", _lastSavedSource);

    public string ModelPathText => _recognizer.ModelPath
                                   ?? (string.IsNullOrWhiteSpace(_settings.ModelPath)
                                       ? _localization.Get("labels.model_missing")
                                       : _settings.ModelPath);

    public string ResultsPathText => _results.FilePath;

    public bool IsWhiteToMove
    {
        get => _isWhiteToMove;
        set
        {
            if (!SetProperty(ref _isWhiteToMove, value))
            {
                return;
            }

            OnPropertyChanged(nameof(IsBlackToMove));

            PieceColor side = value ? PieceColor.White : PieceColor.Black;
            if (Position.SideToMove == side)
            {
                return;
            }

            Position.SideToMove = side;
            ReportEdit("status.side_changed", _localization.Get(value ? "commands.white" : "commands.black"));
        }
    }

    public bool IsBlackToMove
    {
        get => !_isWhiteToMove;
        set
        {
            if (value)
            {
                IsWhiteToMove = false;
            }
        }
    }

    public bool IsBoardFlipped
    {
        get => _settings.BoardFlipped;
        set
        {
            if (_settings.BoardFlipped == value)
            {
                return;
            }

            _settings.BoardFlipped = value;
            _settings.Save();
            OnPropertyChanged();
            SetStatus(value ? "status.view_flipped" : "status.view_normal", InfoBarSeverity.Informational);
        }
    }

    public bool AutoRecognize
    {
        get => _settings.AutoRecognize;
        set
        {
            if (_settings.AutoRecognize == value)
            {
                return;
            }

            _settings.AutoRecognize = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public bool AutoCopyFen
    {
        get => _settings.AutoCopyFen;
        set
        {
            if (_settings.AutoCopyFen == value)
            {
                return;
            }

            _settings.AutoCopyFen = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public bool ResetMoveDataOnRecognize
    {
        get => _settings.ResetMoveDataOnRecognize;
        set
        {
            if (_settings.ResetMoveDataOnRecognize == value)
            {
                return;
            }

            _settings.ResetMoveDataOnRecognize = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public LanguageInfo? SelectedLanguage
    {
        get => _selectedLanguage;
        set
        {
            if (value is null || !SetProperty(ref _selectedLanguage, value))
            {
                return;
            }

            if (!_localization.SetLanguage(value.Code))
            {
                return;
            }

            _settings.LanguageCode = value.Code;
            _settings.Save();
            SetStatus("status.language_changed", InfoBarSeverity.Informational, value.NativeName);
        }
    }

    public bool IsThemeSystem
    {
        get => _settings.Theme == AppThemeMode.System;
        set => SelectTheme(AppThemeMode.System, value);
    }

    public bool IsThemeLight
    {
        get => _settings.Theme == AppThemeMode.Light;
        set => SelectTheme(AppThemeMode.Light, value);
    }

    public bool IsThemeDark
    {
        get => _settings.Theme == AppThemeMode.Dark;
        set => SelectTheme(AppThemeMode.Dark, value);
    }

    /// <summary>Raised when the user picked another colour scheme.</summary>
    public event EventHandler<AppThemeMode>? ThemeChanged;

    /// <summary>Loads the model in the background so the first recognition is not the slow one.</summary>
    public async Task InitializeAsync()
    {
        SetStatus("status.ready", InfoBarSeverity.Informational);
        await EnsureModelAsync(quiet: true);
    }

    /// <summary>Opens a picture chosen in the file picker and scans the rest of its folder.</summary>
    public async Task OpenImageAsync()
    {
        string? path = await _shell.PickImageFileAsync(_settings.LastImageFolder);
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        ScanFolder(path);
        await LoadFileAsync(path, "status.image_opened");
    }

    /// <summary>Takes the picture that is on the clipboard.</summary>
    public async Task PasteFromClipboardAsync()
    {
        ClipboardImage? image;
        try
        {
            image = await ClipboardService.TryGetImageAsync(extension => _imageFormats.IsSupported(extension));
        }
        catch (Exception exception)
        {
            await ShowErrorAsync("errors.clipboard_failed", exception.Message);
            return;
        }

        if (image is null)
        {
            SetStatus("errors.clipboard_empty", InfoBarSeverity.Warning);
            return;
        }

        _clipboardCounter++;
        ClearFolder();

        string name = image.FileName ?? _localization.Format("labels.clipboard_source", _clipboardCounter);
        await LoadImageAsync(image.Bytes, name, null, "status.image_pasted");
    }

    /// <summary>Takes a picture that was dropped onto the window.</summary>
    public async Task LoadDroppedFileAsync(string path)
    {
        if (!_imageFormats.IsSupportedFile(path))
        {
            return;
        }

        ScanFolder(path);
        await LoadFileAsync(path, "status.image_dropped");
    }

    public Task PreviousImageAsync() => StepAsync(-1);

    public Task NextImageAsync() => StepAsync(1);

    /// <summary>Reads the position from the current picture.</summary>
    public async Task RecognizeAsync()
    {
        if (_imageBytes is null)
        {
            SetStatus("errors.no_image", InfoBarSeverity.Warning);
            return;
        }

        if (!await EnsureModelAsync(quiet: false))
        {
            return;
        }

        IsBusy = true;
        SetStatus("status.recognizing", InfoBarSeverity.Informational);

        try
        {
            ModelInput input = await ImageService.PrepareForModelAsync(_imageBytes, _recognizer.InputSize);
            BoardRecognition recognition = await _recognizer.RecognizeAsync(input);

            using (Position.BeginBatch())
            {
                Position.SetFromModelClasses(recognition.Classes);

                if (_settings.ResetMoveDataOnRecognize)
                {
                    Position.CastlingRights = CastlingRights.None;
                    Position.EnPassantSquare = null;
                    Position.HalfmoveClock = 0;
                    Position.FullmoveNumber = 1;
                }
            }

            long milliseconds = (long)Math.Round(recognition.Duration.TotalMilliseconds);

            SetStatus("status.recognized", InfoBarSeverity.Success, milliseconds);

            TryAutoCopyFen();
        }
        catch (RecognitionException exception)
        {
            await ShowErrorAsync("errors." + exception.MessageKey);
        }
        catch (Exception exception)
        {
            await ShowErrorAsync("errors.recognition_failed", exception.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Copies the FEN, whatever the user did to get to it.</summary>
    public void CopyFen()
    {
        if (ClipboardService.TrySetText(Position.ToFen()))
        {
            SetStatus("status.fen_copied", InfoBarSeverity.Success);
        }
        else
        {
            SetStatus("errors.clipboard_write_failed", InfoBarSeverity.Error);
        }
    }

    public void CopyAscii()
    {
        if (ClipboardService.TrySetText(Position.ToAscii()))
        {
            SetStatus("status.ascii_copied", InfoBarSeverity.Success);
        }
        else
        {
            SetStatus("errors.clipboard_write_failed", InfoBarSeverity.Error);
        }
    }

    /// <summary>Called by the board after the user placed or removed a piece.</summary>
    public void ReportSquareEdited(int square, Piece? piece)
    {
        string name = ChessPosition.SquareName(square);

        if (piece is { } value)
        {
            string pieceName = _localization.Get(PieceKey(value));
            ReportEdit("status.square_set", name, pieceName);
        }
        else
        {
            ReportEdit("status.square_cleared", name);
        }
    }

    public async Task ClearBoardAsync()
    {
        if (!Position.IsEmpty)
        {
            bool confirmed = await _shell.ConfirmAsync(
                _localization.Get("dialogs.confirm_clear_title"),
                _localization.Get("dialogs.confirm_clear_message"),
                _localization.Get("dialogs.confirm_clear_accept"),
                _localization.Get("dialogs.confirm_clear_cancel"));

            if (!confirmed)
            {
                return;
            }
        }

        Position.Clear();
        ReportEdit("status.board_cleared");
    }

    public void RotatePosition()
    {
        Position.Rotate180();
        ReportEdit("status.position_rotated");
    }

    public void SwapColors()
    {
        Position.SwapColors();
        ReportEdit("status.colors_swapped");
    }

    /// <summary>Applies the FEN text after the user finished typing it.</summary>
    public void CommitFenText()
    {
        if (!ChessPosition.TryParseFen(_fen, out ChessPosition parsed, out _))
        {
            return;
        }

        Position.CopyFrom(parsed);
        SetStatus("status.fen_loaded", InfoBarSeverity.Success);
        TryAutoCopyFen();
    }

    public Task SaveAsync() => SaveCoreAsync(advance: false);

    public Task SaveAndNextAsync() => SaveCoreAsync(advance: true);

    /// <summary>Lets the user point at the model file, then loads it.</summary>
    public async Task ChooseModelAsync()
    {
        string? path = await _shell.PickModelFileAsync();
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        _settings.ModelPath = path;
        _settings.Save();

        await LoadModelAsync(path, quiet: false);
    }

    /// <summary>Lets the user choose another results file.</summary>
    public async Task ChooseResultsFileAsync()
    {
        string? path = await _shell.PickResultsFileAsync();
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        _settings.ResultsFilePath = path;
        _settings.Save();
        _results.SetFilePath(path);

        OnPropertyChanged(nameof(ResultsPathText));
        OnPropertyChanged(nameof(SavedCountText));
        SetStatus("status.results_file_changed", InfoBarSeverity.Success, path);
    }

    public Task OpenResultsFileAsync() => OpenInShellAsync(_results.FilePath, isFolder: false);

    public Task OpenResultsFolderAsync() =>
        OpenInShellAsync(Path.GetDirectoryName(_results.FilePath) ?? AppPaths.UserDataFolder, isFolder: true);

    /// <summary>Re-reads the translation files from disk without restarting.</summary>
    public void ReloadTranslations()
    {
        string current = _localization.CurrentLanguage?.Code ?? _settings.LanguageCode;
        _localization.Load(AppPaths.LocalizationFolder);

        Languages.Clear();
        foreach (LanguageInfo language in _localization.AvailableLanguages)
        {
            Languages.Add(language);
        }

        _localization.SetLanguage(_localization.ResolveStartupLanguage(current));
        _selectedLanguage = _localization.CurrentLanguage;
        OnPropertyChanged(nameof(SelectedLanguage));

        RefreshLocalizedText();
        SetStatus("status.translations_reloaded", InfoBarSeverity.Success);
    }

    private void SelectTheme(AppThemeMode mode, bool selected)
    {
        if (!selected || _settings.Theme == mode)
        {
            return;
        }

        _settings.Theme = mode;
        _settings.Save();

        OnPropertyChanged(nameof(IsThemeSystem));
        OnPropertyChanged(nameof(IsThemeLight));
        OnPropertyChanged(nameof(IsThemeDark));

        ThemeChanged?.Invoke(this, mode);
    }

    private static string PieceKey(Piece piece)
    {
        string color = piece.Color == PieceColor.White ? "white" : "black";
        string type = piece.Type switch
        {
            PieceType.King => "king",
            PieceType.Queen => "queen",
            PieceType.Rook => "rook",
            PieceType.Bishop => "bishop",
            PieceType.Knight => "knight",
            _ => "pawn"
        };

        return $"pieces.{color}_{type}";
    }

    private async Task StepAsync(int offset)
    {
        if (_folderImages.Count == 0)
        {
            return;
        }

        int count = _folderImages.Count;
        _folderIndex = ((_folderIndex + offset) % count + count) % count;

        await LoadFileAsync(_folderImages[_folderIndex], "status.image_opened");
    }

    private async Task LoadFileAsync(string path, string statusKey)
    {
        byte[] bytes;
        try
        {
            bytes = await File.ReadAllBytesAsync(path);
        }
        catch (Exception exception)
        {
            await ShowErrorAsync("errors.image_open_failed", exception.Message);
            return;
        }

        _settings.LastImageFolder = Path.GetDirectoryName(path) ?? string.Empty;
        _settings.Save();

        await LoadImageAsync(bytes, Path.GetFileName(path), path, statusKey, Path.GetFileName(path));
    }

    /// <summary>
    /// The single entry point for every picture. Opening, pasting, dropping and stepping
    /// all pass through here, which is what keeps their behaviour identical.
    /// </summary>
    private async Task LoadImageAsync(
        byte[] bytes,
        string sourceName,
        string? filePath,
        string statusKey,
        params object?[] statusArguments)
    {
        _imageBytes = bytes;
        _imageFilePath = filePath;
        SourceName = sourceName;

        try
        {
            var preview = new BitmapImage();
            using (Windows.Storage.Streams.IRandomAccessStream stream = await ImageService.CreateStreamAsync(bytes))
            {
                await preview.SetSourceAsync(stream);
            }

            PreviewImage = preview;

            _imageSize = await ImageService.GetSizeAsync(bytes);
            UpdateSourceDetails();
        }
        catch (Exception exception)
        {
            _imageBytes = null;
            PreviewImage = null;
            _imageSize = null;
            UpdateSourceDetails();
            await ShowErrorAsync("errors.image_open_failed", exception.Message);
            return;
        }

        OnPropertyChanged(nameof(HasImage));
        OnPropertyChanged(nameof(CounterText));
        OnPropertyChanged(nameof(HasFolder));

        SetStatus(statusKey, InfoBarSeverity.Informational, statusArguments);

        if (_settings.AutoRecognize)
        {
            await RecognizeAsync();
        }
    }

    private void ScanFolder(string path)
    {
        _folderImages.Clear();
        _folderIndex = -1;

        try
        {
            string? folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
            {
                _folderImages.AddRange(Directory
                    .EnumerateFiles(folder)
                    .Where(_imageFormats.IsSupportedFile)
                    .OrderBy(name => name, StringComparer.OrdinalIgnoreCase));

                _folderIndex = _folderImages.FindIndex(
                    candidate => string.Equals(candidate, path, StringComparison.OrdinalIgnoreCase));
            }
        }
        catch (Exception)
        {
            _folderImages.Clear();
            _folderIndex = -1;
        }

        OnPropertyChanged(nameof(CounterText));
        OnPropertyChanged(nameof(HasFolder));
    }

    private void ClearFolder()
    {
        _folderImages.Clear();
        _folderIndex = -1;
        OnPropertyChanged(nameof(CounterText));
        OnPropertyChanged(nameof(HasFolder));
    }

    private async Task<bool> EnsureModelAsync(bool quiet)
    {
        if (_recognizer.IsModelLoaded)
        {
            return true;
        }

        return await LoadModelAsync(
            string.IsNullOrWhiteSpace(_settings.ModelPath) ? null : _settings.ModelPath,
            quiet);
    }

    private async Task<bool> LoadModelAsync(string? path, bool quiet)
    {
        IsBusy = true;
        SetStatus("status.model_loading", InfoBarSeverity.Informational);

        try
        {
            await _recognizer.LoadModelAsync(path);
            OnPropertyChanged(nameof(ModelPathText));
            SetStatus("status.model_loaded", InfoBarSeverity.Success, Path.GetFileName(_recognizer.ModelPath));
            return true;
        }
        catch (RecognitionException exception)
        {
            OnPropertyChanged(nameof(ModelPathText));

            if (quiet)
            {
                SetStatus("errors." + exception.MessageKey, InfoBarSeverity.Warning);
            }
            else
            {
                await ShowErrorAsync("errors." + exception.MessageKey);
            }

            return false;
        }
        catch (Exception exception)
        {
            if (quiet)
            {
                SetStatus("errors.model_load_failed", InfoBarSeverity.Warning);
            }
            else
            {
                await ShowErrorAsync("errors.model_load_failed", exception.Message);
            }

            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task SaveCoreAsync(bool advance)
    {
        if (Position.IsEmpty)
        {
            SetStatus("errors.empty_board", InfoBarSeverity.Warning);
            return;
        }

        string source = ResolveSourceName();

        try
        {
            SavedResult saved = await _results.AppendAsync(source, Position.ToFen());
            _lastSavedSource = saved.Source;
        }
        catch (Exception exception)
        {
            await ShowErrorAsync("errors.save_failed", exception.Message);
            return;
        }

        OnPropertyChanged(nameof(SavedCountText));
        OnPropertyChanged(nameof(LastSavedText));

        if (!advance)
        {
            SetStatus("status.saved", InfoBarSeverity.Success, source);
            return;
        }

        if (_folderImages.Count > 0 && _folderIndex >= 0 && _folderIndex < _folderImages.Count - 1)
        {
            _folderIndex++;
            await LoadFileAsync(_folderImages[_folderIndex], "status.image_opened");
            return;
        }

        if (_folderImages.Count > 0)
        {
            SetStatus("status.saved_last_in_folder", InfoBarSeverity.Success, source);
            return;
        }

        SetStatus("status.saved_waiting_clipboard", InfoBarSeverity.Success, source);
    }

    private string ResolveSourceName()
    {
        if (_imageFilePath is not null)
        {
            return Path.GetFileName(_imageFilePath);
        }

        if (!string.IsNullOrWhiteSpace(SourceName))
        {
            return SourceName;
        }

        return _localization.Get("labels.manual_source");
    }

    private void OnPositionChanged(object? sender, EventArgs args)
    {
        Ascii = Position.ToAscii();

        bool white = Position.SideToMove == PieceColor.White;
        if (_isWhiteToMove != white)
        {
            _isWhiteToMove = white;
            OnPropertyChanged(nameof(IsWhiteToMove));
            OnPropertyChanged(nameof(IsBlackToMove));
        }

        if (!_syncingFen)
        {
            _syncingFen = true;
            try
            {
                Fen = Position.ToFen();
            }
            finally
            {
                _syncingFen = false;
            }
        }

        UpdateValidation();
    }

    private void ApplyFenText(string text)
    {
        if (_syncingFen)
        {
            return;
        }

        if (!ChessPosition.TryParseFen(text, out ChessPosition parsed, out string errorKey))
        {
            ValidationMessage = _localization.Get("validation." + errorKey);
            ValidationSeverity = InfoBarSeverity.Error;
            HasValidationMessage = true;
            return;
        }

        _syncingFen = true;
        try
        {
            Position.CopyFrom(parsed);
        }
        finally
        {
            _syncingFen = false;
        }

        UpdateValidation();
    }

    private void UpdateValidation()
    {
        if (Position.IsEmpty)
        {
            ValidationMessage = _localization.Get("labels.position_empty");
            ValidationSeverity = InfoBarSeverity.Informational;
            HasValidationMessage = true;
            return;
        }

        IReadOnlyList<PositionIssue> issues = Position.Validate();

        if (issues.Count == 0)
        {
            ValidationMessage = _localization.Get("labels.position_valid");
            ValidationSeverity = InfoBarSeverity.Success;
            HasValidationMessage = true;
            return;
        }

        var builder = new StringBuilder();
        foreach (PositionIssue issue in issues)
        {
            if (builder.Length > 0)
            {
                builder.Append(' ');
            }

            builder.Append(_localization.Format("validation." + issue.MessageKey, issue.Arguments.ToArray()));
        }

        ValidationMessage = builder.ToString();
        ValidationSeverity = issues.Any(issue => issue.Severity == PositionIssueSeverity.Error)
            ? InfoBarSeverity.Error
            : InfoBarSeverity.Warning;
        HasValidationMessage = true;
    }

    /// <summary>
    /// Reports a deliberate change of the position and copies the FEN when the user asked
    /// for automatic copying. Every editing path funnels through here so the clipboard
    /// behaves the same for recognition, corrections and board tools.
    /// </summary>
    private void ReportEdit(string statusKey, params object?[] arguments)
    {
        SetStatus(statusKey, InfoBarSeverity.Success, arguments);
        TryAutoCopyFen();
    }

    private void TryAutoCopyFen()
    {
        if (!_settings.AutoCopyFen || Position.IsEmpty)
        {
            return;
        }

        if (ClipboardService.TrySetText(Position.ToFen()))
        {
            _statusIncludesCopy = true;
            RenderStatus();
        }
        else
        {
            SetStatus("errors.clipboard_write_failed", InfoBarSeverity.Error);
        }
    }

    private void SetStatus(string key, InfoBarSeverity severity, params object?[] arguments)
    {
        _statusKey = key;
        _statusArguments = arguments;
        _statusIncludesCopy = false;
        StatusSeverity = severity;
        RenderStatus();
    }

    private void RenderStatus()
    {
        string message = _localization.Format(_statusKey, _statusArguments);

        StatusMessage = _statusIncludesCopy
            ? $"{message}  •  {_localization.Get("status.fen_copied")}"
            : message;
    }

    private void UpdateSourceDetails() =>
        SourceDetails = _imageSize is { } size
            ? _localization.Format("labels.image_size", size.Width, size.Height)
            : string.Empty;

    private void RefreshLocalizedText()
    {
        _boardThemes.RefreshDisplayNames();
        RenderStatus();
        UpdateSourceDetails();
        UpdateValidation();

        OnPropertyChanged(nameof(CounterText));
        OnPropertyChanged(nameof(SavedCountText));
        OnPropertyChanged(nameof(LastSavedText));
        OnPropertyChanged(nameof(ModelPathText));
        OnPropertyChanged(nameof(ResultsPathText));

        if (_imageFilePath is null && _imageBytes is not null && _clipboardCounter > 0)
        {
            SourceName = _localization.Format("labels.clipboard_source", _clipboardCounter);
        }
    }

    private async Task ShowErrorAsync(string messageKey, params object?[] arguments)
    {
        string message = _localization.Format(messageKey, arguments);
        SetStatus(messageKey, InfoBarSeverity.Error, arguments);
        await _shell.ShowMessageAsync(_localization.Get("errors.title"), message);
    }

    private async Task OpenInShellAsync(string path, bool isFolder)
    {
        try
        {
            if (!isFolder && !File.Exists(path))
            {
                string? folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                await File.WriteAllTextAsync(path, string.Empty);
            }

            if (isFolder)
            {
                Directory.CreateDirectory(path);
            }

            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception exception)
        {
            await ShowErrorAsync("errors.results_open_failed", exception.Message);
        }
    }
}
