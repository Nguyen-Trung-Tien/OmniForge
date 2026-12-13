using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using OmniForge.App.Controls.Dialogs;
using Windows.System;

namespace OmniForge.App.Controls.Shared;

public sealed record CommandPaletteItem(
    string Id,
    string Title,
    string Subtitle,
    string CategoryBadge,
    string IconGlyph,
    Action Execute);

/// <summary>
/// Global Command Palette (Ctrl+K) control with instant filtering, keyboard navigation,
/// and 100% Fluent System Icons.
/// </summary>
public sealed partial class CommandPaletteDialog : UserControl, IClosableDialogContent
{
    private readonly IReadOnlyList<CommandPaletteItem> _allItems;
    private readonly ObservableCollection<CommandPaletteItem> _filteredItems = [];

    public string SearchPlaceholder { get; }
    public bool HasResults => _filteredItems.Count > 0;
    public bool IsEmptyResults => _filteredItems.Count == 0;

    public event EventHandler<bool>? CloseRequested;

    public CommandPaletteDialog(IReadOnlyList<CommandPaletteItem> items, string searchPlaceholder)
    {
        _allItems = items ?? throw new ArgumentNullException(nameof(items));
        SearchPlaceholder = searchPlaceholder;
        InitializeComponent();

        ResultsList.ItemsSource = _filteredItems;
        ApplyFilter(string.Empty);

        Loaded += (_, _) => SearchBox.Focus(FocusState.Programmatic);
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
            ResultsList.SelectedIndex = 0;
        }

        Bindings.Update();
    }

    private void ExecuteSelected()
    {
        if (ResultsList.SelectedItem is CommandPaletteItem item)
        {
            item.Execute();
            CloseRequested?.Invoke(this, true);
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) =>
        ApplyFilter(SearchBox.Text);

    private void SearchBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Down && _filteredItems.Count > 0)
        {
            ResultsList.SelectedIndex = Math.Min(ResultsList.SelectedIndex + 1, _filteredItems.Count - 1);
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Up && _filteredItems.Count > 0)
        {
            ResultsList.SelectedIndex = Math.Max(ResultsList.SelectedIndex - 1, 0);
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Enter)
        {
            ExecuteSelected();
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Escape)
        {
            CloseRequested?.Invoke(this, false);
            e.Handled = true;
        }
    }

    private void ResultsList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is CommandPaletteItem item)
        {
            item.Execute();
            CloseRequested?.Invoke(this, true);
        }
    }
}
