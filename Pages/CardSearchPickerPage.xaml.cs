using AetherVault.Core;
using AetherVault.Models;
using AetherVault.Services;
using AetherVault.ViewModels;

namespace AetherVault.Pages;

public partial class CardSearchPickerPage : ContentPage
{
    private readonly CardSearchPickerViewModel _viewModel;
    private readonly CardManager _cardManager;
    private readonly ISearchFiltersOpener _filtersOpener;
    private TaskCompletionSource<Card?> _tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public CardSearchPickerPage(CardSearchPickerViewModel viewModel, CardManager cardManager, ISearchFiltersOpener filtersOpener)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _cardManager = cardManager;
        _filtersOpener = filtersOpener;
        BindingContext = _viewModel;

        _viewModel.CardSelected += OnCardSelected;
        SearchBar.FiltersTapped += OnFiltersTapped;

        // Add a close button to toolbar
        ToolbarItems.Add(new ToolbarItem("Cancel", null, () =>
        {
            if (!_tcs.Task.IsCompleted)
            {
                _tcs.TrySetResult(null);
            }

            _ = Navigation.PopModalAsync();
        }));
    }

    private void OnFiltersTapped(object? sender, EventArgs e) =>
        SafeAsync.Run(() => _filtersOpener.OpenAsync(_viewModel, _cardManager), "CardSearchPicker.OnFiltersTapped");

    protected override void OnAppearing()
    {
        base.OnAppearing();
        MainThread.BeginInvokeOnMainThread(() => SearchBar.FocusSearch());
    }

    public Task<Card?> WaitForResultAsync()
    {
        return _tcs.Task;
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _viewModel.CardSelected -= OnCardSelected;
        SearchBar.FiltersTapped -= OnFiltersTapped;
    }

    private void OnCardSelected(Card card) =>
        SafeAsync.Run(() => OnCardSelectedAsync(card), "CardSearchPicker.OnCardSelected");

    private async Task OnCardSelectedAsync(Card card)
    {
        await Navigation.PopModalAsync();

        if (!_tcs.Task.IsCompleted)
        {
            _tcs.TrySetResult(card);
        }
    }

    protected override bool OnBackButtonPressed()
    {
        if (!_tcs.Task.IsCompleted)
        {
            _tcs.TrySetResult(null);
        }

        return base.OnBackButtonPressed();
    }
}