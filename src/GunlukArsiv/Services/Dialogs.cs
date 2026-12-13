using System.Windows;
using Microsoft.Win32;

namespace GunlukArsiv.Services;

/// <summary>Standart Windows iletişim kutuları.</summary>
public static class Dialogs
{
    private static Window? Owner => Application.Current?.MainWindow is { IsLoaded: true } w ? w : null;

    private static string Title => Loc.T("App_Name");

    public static void Info(string message) => Show(message, MessageBoxButton.OK, MessageBoxImage.Information);

    public static void Error(string message) => Show(message, MessageBoxButton.OK, MessageBoxImage.Error);

    public static bool Confirm(string message, string? title = null) =>
        Show(message, MessageBoxButton.YesNo, MessageBoxImage.Warning, title, MessageBoxResult.No) == MessageBoxResult.Yes;

    public static bool AskYesNo(string message) =>
        Show(message, MessageBoxButton.YesNo, MessageBoxImage.Question, null, MessageBoxResult.No) == MessageBoxResult.Yes;

    public static MessageBoxResult AskYesNoCancel(string message) =>
        Show(message, MessageBoxButton.YesNoCancel, MessageBoxImage.Question, null, MessageBoxResult.Cancel);

    public static string? SaveFile(string defaultFileName, string filter, string? initialDirectory = null)
    {
        var dialog = new SaveFileDialog
        {
            FileName = defaultFileName,
            Filter = filter,
            AddExtension = true,
            OverwritePrompt = true,
            InitialDirectory = initialDirectory ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        return dialog.ShowDialog(Owner) == true ? dialog.FileName : null;
    }

    public static string? PickFolder(string title, string? initialDirectory = null)
    {
        var dialog = new OpenFolderDialog
        {
            Title = title,
            Multiselect = false,
        };
        if (!string.IsNullOrEmpty(initialDirectory) && Directory.Exists(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        return dialog.ShowDialog(Owner) == true ? dialog.FolderName : null;
    }

    private static MessageBoxResult Show(string message, MessageBoxButton buttons, MessageBoxImage image, string? title = null, MessageBoxResult defaultResult = MessageBoxResult.OK)
    {
        var owner = Owner;
        return owner is null
            ? MessageBox.Show(message, title ?? Title, buttons, image, defaultResult)
            : MessageBox.Show(owner, message, title ?? Title, buttons, image, defaultResult);
    }
}
