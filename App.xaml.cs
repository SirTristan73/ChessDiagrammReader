using ChessReader.Services;
using ChessReader.Services.Appearance;
using ChessReader.Services.Imaging;
using ChessReader.Services.Localization;
using ChessReader.Services.Recognition;
using Microsoft.UI.Xaml;

namespace ChessReader;

/// <summary>
/// Application entry point. Configuration, translations and the recognition model are
/// wired up here and handed to the window, so nothing reaches for a global singleton.
/// </summary>
public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
    }

    /// <summary>Settings loaded from disk, shared by the window and the view model.</summary>
    public AppSettings Settings { get; private set; } = new();

    /// <summary>Picture formats the app is willing to open.</summary>
    public ImageFormatOptions ImageFormats { get; private set; } = new();

    /// <summary>Board colour schemes offered in the settings.</summary>
    public BoardThemeCatalog BoardThemes { get; private set; } = null!;

    /// <summary>The recognizer, created once and reused for the whole session.</summary>
    public IBoardRecognizer Recognizer { get; private set; } = null!;

    /// <summary>Where recognised positions are appended.</summary>
    public ResultsStore Results { get; private set; } = null!;

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        AppPaths.EnsureUserDataFolder();

        Settings = AppSettings.Load();

        LocalizationService localization = LocalizationService.Instance;
        localization.Load(AppPaths.LocalizationFolder);
        localization.SetLanguage(localization.ResolveStartupLanguage(Settings.LanguageCode));

        ImageFormats = ImageFormatOptions.Load(AppPaths.ImagesConfigPath);
        BoardThemes = BoardThemeCatalog.Load(AppPaths.BoardThemesConfigPath);

        RecognitionOptions recognitionOptions = RecognitionOptions.Load(AppPaths.RecognitionConfigPath);
        Recognizer = new FenifyBoardRecognizer(recognitionOptions, AppPaths.ApplicationFolder);

        Results = new ResultsStore(Settings.EffectiveResultsFilePath);

        _window = new MainWindow(Settings, ImageFormats, BoardThemes, Recognizer, Results);
        _window.Activate();
    }
}
