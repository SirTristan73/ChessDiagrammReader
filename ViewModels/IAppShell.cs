using System.Threading.Tasks;

namespace ChessReader.ViewModels;

/// <summary>
/// The few things the view model cannot do on its own because they need a window:
/// file pickers and modal dialogs.
/// </summary>
public interface IAppShell
{
    /// <summary>Asks for a picture file. Returns the chosen path, or null when cancelled.</summary>
    Task<string?> PickImageFileAsync(string suggestedFolder);

    /// <summary>Asks for the model file. Returns the chosen path, or null when cancelled.</summary>
    Task<string?> PickModelFileAsync();

    /// <summary>Asks where results should be written. Returns the chosen path, or null when cancelled.</summary>
    Task<string?> PickResultsFileAsync();

    /// <summary>Shows a modal message with a single close button.</summary>
    Task ShowMessageAsync(string title, string message);

    /// <summary>Shows a yes or no question and returns true when the user accepted.</summary>
    Task<bool> ConfirmAsync(string title, string message, string acceptText, string cancelText);
}
