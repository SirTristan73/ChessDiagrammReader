using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ChessReader.Controls;
using ChessReader.Services;
using ChessReader.Services.Appearance;
using ChessReader.Services.Imaging;
using ChessReader.Services.Localization;
using ChessReader.Services.Recognition;
using ChessReader.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace ChessReader;

/// <summary>
/// The single window of the app. It owns the window level services - pickers, dialogs,
/// the title bar and the colour scheme - and forwards everything else to the view model.
/// </summary>
public sealed partial class MainWindow : Window, IAppShell
{
    private readonly AppSettings _settings;
    private readonly ImageFormatOptions _imageFormats;
    private readonly LocalizationService _localization = LocalizationService.Instance;

    public MainWindow(
        AppSettings settings,
        ImageFormatOptions imageFormats,
        BoardThemeCatalog boardThemes,
        IBoardRecognizer recognizer,
        ResultsStore results)
    {
        _settings = settings;
        _imageFormats = imageFormats;

        ViewModel = new MainViewModel(settings, imageFormats, boardThemes, recognizer, results, this);

        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        AppWindow.Resize(new Windows.Graphics.SizeInt32(1400, 980));

        ViewModel.ThemeChanged += (_, mode) => ApplyTheme(mode);
        _localization.LanguageChanged += (_, _) => UpdateWindowTitle();

        ApplyTheme(_settings.Theme);
        UpdateWindowTitle();
        ShowTranslationWarningIfNeeded();

        RootGrid.Loaded += async (_, _) =>
        {
            // Keyboard accelerators are dispatched from the focused element upwards, so
            // the shell needs focus for Ctrl+V to work before anything has been clicked.
            RootGrid.Focus(FocusState.Programmatic);
            await ViewModel.InitializeAsync();
        };
    }

    public MainViewModel ViewModel { get; }

    /// <summary>Helper for x:Bind: shows an element when the flag is true.</summary>
    public Visibility Show(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Helper for x:Bind: shows an element when the flag is false.</summary>
    public Visibility Hide(bool value) => value ? Visibility.Collapsed : Visibility.Visible;

    public async Task<string?> PickImageFileAsync(string suggestedFolder)
    {
        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = Directory.Exists(suggestedFolder)
                ? PickerLocationId.Unspecified
                : PickerLocationId.PicturesLibrary,
            ViewMode = PickerViewMode.Thumbnail
        };

        foreach (string extension in _imageFormats.PickerExtensions)
        {
            picker.FileTypeFilter.Add(extension);
        }

        if (picker.FileTypeFilter.Count == 0)
        {
            picker.FileTypeFilter.Add("*");
        }

        InitializeWithWindow(picker);

        StorageFile? file = await picker.PickSingleFileAsync();
        return file?.Path;
    }

    public async Task<string?> PickModelFileAsync()
    {
        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.ComputerFolder
        };

        picker.FileTypeFilter.Add(".pt");
        picker.FileTypeFilter.Add(".pth");

        InitializeWithWindow(picker);

        StorageFile? file = await picker.PickSingleFileAsync();
        return file?.Path;
    }

    public async Task<string?> PickResultsFileAsync()
    {
        var picker = new FileSavePicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            SuggestedFileName = "results"
        };

        picker.FileTypeChoices.Add(_localization.Get("dialogs.text_filter"), new List<string> { ".txt" });

        InitializeWithWindow(picker);

        StorageFile? file = await picker.PickSaveFileAsync();
        return file?.Path;
    }

    public async Task ShowMessageAsync(string title, string message)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            CloseButtonText = _localization.Get("dialogs.error_close"),
            XamlRoot = RootGrid.XamlRoot
        };

        await dialog.ShowAsync();
    }

    public async Task<bool> ConfirmAsync(string title, string message, string acceptText, string cancelText)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = acceptText,
            CloseButtonText = cancelText,
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = RootGrid.XamlRoot
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private void InitializeWithWindow(object picker)
    {
        nint handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, handle);
    }

    private void UpdateWindowTitle() => Title = _localization.Get("app.title");

    private void ApplyTheme(AppThemeMode mode)
    {
        if (Content is not FrameworkElement root)
        {
            return;
        }

        root.RequestedTheme = mode switch
        {
            AppThemeMode.Light => ElementTheme.Light,
            AppThemeMode.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default
        };
    }

    private void ShowTranslationWarningIfNeeded()
    {
        if (_localization.AvailableLanguages.Count > 0)
        {
            return;
        }

        // Without translation files every label would read as a raw key, so say so plainly.
        _ = ShowMessageAsync(
            "Chess Diagram Reader",
            $"No translation files were found in {AppPaths.LocalizationFolder}.");
    }

    private async void OnOpenImageClick(object sender, RoutedEventArgs args) => await ViewModel.OpenImageAsync();

    private async void OnPasteClick(object sender, RoutedEventArgs args) => await ViewModel.PasteFromClipboardAsync();

    private async void OnRecognizeClick(object sender, RoutedEventArgs args) => await ViewModel.RecognizeAsync();

    private async void OnPreviousClick(object sender, RoutedEventArgs args) => await ViewModel.PreviousImageAsync();

    private async void OnNextClick(object sender, RoutedEventArgs args) => await ViewModel.NextImageAsync();

    private void OnCopyFenClick(object sender, RoutedEventArgs args) => ViewModel.CopyFen();

    private void OnCopyAsciiClick(object sender, RoutedEventArgs args) => ViewModel.CopyAscii();

    private async void OnSaveClick(object sender, RoutedEventArgs args) => await ViewModel.SaveAsync();

    private async void OnSaveAndNextClick(object sender, RoutedEventArgs args) => await ViewModel.SaveAndNextAsync();

    private async void OnClearBoardClick(object sender, RoutedEventArgs args) => await ViewModel.ClearBoardAsync();

    private void OnRotateClick(object sender, RoutedEventArgs args) => ViewModel.RotatePosition();

    private void OnSwapColorsClick(object sender, RoutedEventArgs args) => ViewModel.SwapColors();

    private void OnFlipViewClick(object sender, RoutedEventArgs args) =>
        ViewModel.IsBoardFlipped = !ViewModel.IsBoardFlipped;

    private void OnReloadTranslationsClick(object sender, RoutedEventArgs args) => ViewModel.ReloadTranslations();

    private async void OnChooseModelClick(object sender, RoutedEventArgs args) => await ViewModel.ChooseModelAsync();

    private async void OnChooseResultsFileClick(object sender, RoutedEventArgs args) =>
        await ViewModel.ChooseResultsFileAsync();

    private async void OnOpenResultsFileClick(object sender, RoutedEventArgs args) =>
        await ViewModel.OpenResultsFileAsync();

    private async void OnOpenResultsFolderClick(object sender, RoutedEventArgs args) =>
        await ViewModel.OpenResultsFolderAsync();

    private void OnSquareEdited(object? sender, SquareEditedEventArgs args) =>
        ViewModel.ReportSquareEdited(args.Square, args.Piece);

    private void OnFenKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key != Windows.System.VirtualKey.Enter)
        {
            return;
        }

        args.Handled = true;
        ViewModel.CommitFenText();
    }

    private async void OnPasteAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        // Inside a text box Ctrl+V has to keep meaning "paste text".
        if (IsTextInputFocused())
        {
            return;
        }

        args.Handled = true;
        await ViewModel.PasteFromClipboardAsync();
    }

    private async void OnOpenAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await ViewModel.OpenImageAsync();
    }

    private async void OnRecognizeAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await ViewModel.RecognizeAsync();
    }

    private async void OnSaveAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await ViewModel.SaveAsync();
    }

    private async void OnSaveAndNextAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await ViewModel.SaveAndNextAsync();
    }

    private bool IsTextInputFocused() =>
        Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(RootGrid.XamlRoot) is TextBox or RichEditBox;

    private void OnDragOver(object sender, DragEventArgs args)
    {
        if (!args.DataView.Contains(StandardDataFormats.StorageItems))
        {
            args.AcceptedOperation = DataPackageOperation.None;
            return;
        }

        args.AcceptedOperation = DataPackageOperation.Copy;
        args.DragUIOverride.IsCaptionVisible = false;
    }

    private async void OnDrop(object sender, DragEventArgs args)
    {
        if (!args.DataView.Contains(StandardDataFormats.StorageItems))
        {
            return;
        }

        DragOperationDeferral deferral = args.GetDeferral();

        try
        {
            IReadOnlyList<IStorageItem> items = await args.DataView.GetStorageItemsAsync();
            string? path = items
                .OfType<StorageFile>()
                .Select(file => file.Path)
                .FirstOrDefault(_imageFormats.IsSupportedFile);

            if (path is not null)
            {
                await ViewModel.LoadDroppedFileAsync(path);
            }
        }
        finally
        {
            deferral.Complete();
        }
    }
}
