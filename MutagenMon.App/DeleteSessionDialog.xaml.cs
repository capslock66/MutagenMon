using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Extensions.Logging;
using MutagenMon.Core.Sessions;

namespace MutagenMon.App;

/// <summary>
/// FR-68.1: the Delete confirmation (FR-17.3) with one checkbox per side of the session — "also delete the alpha
/// folder", "also delete the beta folder" — both unchecked by default. A side that cannot be deleted (unsupported
/// transport, protected or missing folder, FR-68.3) has its checkbox disabled, with the reason below it.
/// </summary>
public partial class DeleteSessionDialog : Window
{
    private static readonly Brush WarningBrush = CreateWarningBrush();

    private readonly ILogger _logger;
    private readonly List<(CheckBox Box, SessionFolderChoice Choice)> _checkBoxes = new();

    public DeleteSessionDialog(ILogger logger)
    {
        _logger = logger;
        InitializeComponent();
    }

    private static Brush CreateWarningBrush()
    {
        var brush = new SolidColorBrush(Color.FromRgb(0xB3, 0x6B, 0x00));
        brush.Freeze();
        return brush;
    }

    /// <summary>The sides the user ticked, valid once the dialog was closed with Yes.</summary>
    public IReadOnlyList<SessionFolderChoice> SelectedFolders =>
        _checkBoxes.Where(c_ => c_.Box.IsChecked == true).Select(c_ => c_.Choice).ToList();

    /// <summary>Shows the dialog and blocks until it is closed. Returns the folders to delete together with the
    /// session (possibly none) when the user chose Yes, null when the user chose No.</summary>
    public static IReadOnlyList<SessionFolderChoice>? Show(
        Window? owner, ILogger logger, string sessionName, IReadOnlyList<SessionFolderChoice> choices, IReadOnlyList<string> warnings)
    {
        var dialog = new DeleteSessionDialog(logger) { Owner = owner };
        dialog.HeaderText.Text = $"Delete session {sessionName} ?";
        dialog.AddWarnings(warnings);
        dialog.AddFolders(choices);
        return dialog.ShowDialog() == true ? dialog.SelectedFolders : null;
    }

    private void AddWarnings(IReadOnlyList<string> warnings)
    {
        if (warnings.Count == 0)
            return;

        foreach (var warning in warnings)
            WarningsPanel.Children.Add(new TextBlock
            {
                Text = $"⚠ {warning}",
                TextWrapping = TextWrapping.Wrap,
                Foreground = WarningBrush,
                Margin = new Thickness(0, 2, 0, 0),
            });
        WarningsPanel.Visibility = Visibility.Visible;
    }

    private void AddFolders(IReadOnlyList<SessionFolderChoice> choices)
    {
        foreach (var choice in choices)
        {
            var box = new CheckBox
            {
                Content = new TextBlock { Text = $"{choice.Side}: {choice.Endpoint.Url}", TextWrapping = TextWrapping.Wrap },
                IsEnabled = choice.CanDelete,
                IsChecked = false,
                Margin = new Thickness(0, 4, 0, 0),
            };
            FoldersPanel.Children.Add(box);
            _checkBoxes.Add((box, choice));

            if (!choice.CanDelete)
                FoldersPanel.Children.Add(new TextBlock
                {
                    Text = $"Cannot delete: {choice.RefusalReason}",
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Brushes.Gray,
                    Margin = new Thickness(20, 0, 0, 0),
                });
        }
    }

    private void OnYesClick(object sender, RoutedEventArgs e)
    {
        _logger.LogInformation(
            "User action: {Title} Yes clicked (folders to delete: {Folders})",
            Title, SelectedFolders.Count == 0 ? "none" : string.Join(", ", SelectedFolders.Select(f_ => f_.Side)));
        DialogResult = true;
    }

    private void OnNoClick(object sender, RoutedEventArgs e)
    {
        _logger.LogInformation("User action: {Title} No clicked", Title);
        DialogResult = false;
    }
}
