using AetherVault.Core;
using AetherVault.Services;

namespace AetherVault.Pages;

public partial class LegalityFormatsPage : ContentPage
{
    private readonly TaskCompletionSource<DeckFormat[]?> _tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Dictionary<DeckFormat, CheckBox> _checks = [];

    public Task<DeckFormat[]?> WaitForResultAsync() => _tcs.Task;

    public LegalityFormatsPage()
    {
        InitializeComponent();
        BuildFormatGrid();
        ApplySelection(LegalityDisplayPreferences.GetSelectedFormats());
        UpdateHint();
    }

    private void BuildFormatGrid()
    {
        var formats = LegalityFormatSelection.AllFormats;
        for (int i = 0; i < formats.Length; i++)
        {
            var format = formats[i];
            var check = new CheckBox
            {
                Color = Palette.Accent,
                VerticalOptions = LayoutOptions.Center
            };
            check.CheckedChanged += (_, _) => UpdateHint();

            var label = new Label
            {
                Text = format.ToDisplayName(),
                FontSize = 14,
                TextColor = Palette.TextPrimary,
                VerticalOptions = LayoutOptions.Center,
                LineBreakMode = LineBreakMode.WordWrap
            };

            var row = new Grid
            {
                ColumnDefinitions =
                [
                    new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Star)
                ],
                ColumnSpacing = 6,
                Padding = new Thickness(4, 6)
            };
            row.Add(check, 0);
            row.Add(label, 1);
            row.GestureRecognizers.Add(new TapGestureRecognizer
            {
                Command = new Command(() => check.IsChecked = !check.IsChecked)
            });

            Grid.SetColumn(row, i % 2);
            Grid.SetRow(row, i / 2);
            if (FormatGrid.RowDefinitions.Count <= i / 2)
                FormatGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            FormatGrid.Add(row);
            _checks[format] = check;
        }
    }

    private void ApplySelection(IEnumerable<DeckFormat> formats)
    {
        var set = formats as HashSet<DeckFormat> ?? [.. formats];
        foreach (var (format, check) in _checks)
            check.IsChecked = set.Contains(format);
        UpdateHint();
    }

    private DeckFormat[] ReadSelection() =>
        LegalityFormatSelection.Order(_checks.Where(pair => pair.Value.IsChecked).Select(pair => pair.Key));

    private void UpdateHint()
    {
        var selected = ReadSelection();
        SelectionHintLabel.Text = selected.Length == 0
            ? "Pick at least one format."
            : LegalityFormatSelection.ButtonLabel(selected);
    }

    private void OnSelectAllClicked(object? sender, EventArgs e) =>
        ApplySelection(LegalityFormatSelection.AllFormats);

    private void OnSelectPopularClicked(object? sender, EventArgs e) =>
        ApplySelection(LegalityFormatSelection.PopularFormats);

    private void OnDoneClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnDoneClickedAsync, "LegalityFormats.Done");

    private async Task OnDoneClickedAsync()
    {
        var selected = ReadSelection();
        if (selected.Length == 0)
            return;

        _tcs.TrySetResult(selected);
        await Navigation.PopModalAsync();
    }

    private void OnCancelClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnCancelClickedAsync, "LegalityFormats.Cancel");

    private async Task OnCancelClickedAsync()
    {
        _tcs.TrySetResult(null);
        await Navigation.PopModalAsync();
    }

    protected override bool OnBackButtonPressed()
    {
        _tcs.TrySetResult(null);
        return base.OnBackButtonPressed();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _tcs.TrySetResult(null);
    }
}
