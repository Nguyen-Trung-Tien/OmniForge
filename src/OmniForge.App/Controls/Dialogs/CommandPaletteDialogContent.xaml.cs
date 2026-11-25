using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace OmniForge.App.Controls.Dialogs;

public sealed record CommandPaletteItem(
    string Id,
    string Title,
    string Subtitle,
    string CategoryBadge,
    string IconGlyph,
    Action Execute);

public sealed partial class CommandPaletteDialogContent : UserControl, IClosableDialogContent
{
    private readonly IReadOnlyList<CommandPaletteItem> _allItems;
    private readonly ObservableCollection<CommandPaletteItem> _filteredItems = [];

    public string SearchPlaceholder { get; }
    public CommandPaletteItem? SelectedCommand { get; private set; }
    public event EventHandler? CommandExecuted;
    public event EventHandler<bool>? CloseRequested;

    public CommandPaletteDialogContent(IReadOnlyList<CommandPaletteItem> items, string searchPlaceholder)
    {
        _allItems = items ?? throw new ArgumentNullException(nameof(items));
        SearchPlaceholder = searchPlaceholder;
        InitializeComponent();

        ResultsListView.ItemsSource = _filteredItems;
        ApplyFilter(string.Empty);

        Loaded += (_, _) =>
        {
            SearchTextBox.Focus(FocusState.Programmatic);
        };
    }

    private void ApplyFilter(string query)
    {
        _filteredItems.Clear();
        var trimmed = query.Trim();

        foreach (var item in _allItems)
        {
            if (string.IsNullOrEmpty(trimmed) ||
                item.Title.Contains(trimmed, StringComparison.OrdinalIgnoreCase) ||
                item.Subtitle.Contains(trimmed, StringComparison.OrdinalIgnoreCase) ||
                item.CategoryBadge.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
            {
                _filteredItems.Add(item);
            }
        }

        if (_filteredItems.Count > 0)
        {
            ResultsListView.SelectedIndex = 0;
        }
    }

    private void ExecuteCurrentSelection()
    {
        if (ResultsListView.SelectedItem is CommandPaletteItem item)
        {
            SelectedCommand = item;
            item.Execute();
            CommandExecuted?.Invoke(this, EventArgs.Empty);
            CloseRequested?.Invoke(this, true);
        }
    }

    private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        ApplyFilter(SearchTextBox.Text);
    }

    private void SearchTextBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Down && _filteredItems.Count > 0)
        {
            ResultsListView.SelectedIndex = Math.Min(ResultsListView.SelectedIndex + 1, _filteredItems.Count - 1);
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Up && _filteredItems.Count > 0)
        {
            ResultsListView.SelectedIndex = Math.Max(ResultsListView.SelectedIndex - 1, 0);
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Enter)
        {
            ExecuteCurrentSelection();
            e.Handled = true;
        }
    }

    private void ResultsListView_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is CommandPaletteItem item)
        {
            SelectedCommand = item;
            item.Execute();
            CommandExecuted?.Invoke(this, EventArgs.Empty);
            CloseRequested?.Invoke(this, true);
        }
    }

    private void ResultsListView_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            ExecuteCurrentSelection();
            e.Handled = true;
        }
    }
}
