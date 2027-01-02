using AetherVault.Core;
using AetherVault.Models;
using AetherVault.ViewModels;

namespace AetherVault.Pages;

public partial class DecksPage : ContentPage
{
    private readonly DecksViewModel _viewModel;
    private readonly IServiceProvider _serviceProvider;

    public DecksPage(DecksViewModel viewModel, IServiceProvider serviceProvider)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _serviceProvider = serviceProvider;
        BindingContext = viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        SafeAsync.Run(() => _viewModel.LoadDecksAsync(), "Decks.OnAppearing");
    }

    private void OnNewDeckClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnNewDeckClickedAsync, "Decks.OnNewDeckClicked");

    private async Task OnNewDeckClickedAsync()
    {
        var modal = _serviceProvider.GetRequiredService<CreateDeckPage>();
        await Navigation.PushModalAsync(modal);
        int? newId = await modal.WaitForResultAsync();
        if (newId.HasValue)
        {
            await _viewModel.LoadDecksAsync();
            await ShellDeckDetailNavigation.GoToAsync(newId.Value);
        }
    }

    private void OnDeckListOverflowMenuRequested(object? sender, DeckEntity deck) =>
        SafeAsync.Run(() => ShowDeckOverflowMenuAsync(deck), "Decks.OnDeckListOverflowMenuRequested");

    private void OnDeckTileOverflowClicked(object? sender, EventArgs e)
    {
        DeckEntity? deck = sender switch
        {
            ImageButton ib when ib.CommandParameter is DeckEntity d => d,
            Button btn when btn.CommandParameter is DeckEntity d => d,
            _ => null
        };
        if (deck != null)
            SafeAsync.Run(() => ShowDeckOverflowMenuAsync(deck), "Decks.OnDeckTileOverflowClicked");
    }

    private async Task ShowDeckOverflowMenuAsync(DeckEntity deck)
    {
        if (_viewModel.IsBusy)
            return;

        const string cancel = "Cancel";
        string pick = await DisplayActionSheetAsync(
            deck.Name,
            cancel,
            null,
            UserMessages.DeckHubPictureChooseCard,
            UserMessages.RenameDeckTitle,
            UserMessages.DeleteDeckTitle);

        if (pick == UserMessages.DeckHubPictureChooseCard)
            await OnDeckHubPictureSheetAsync(deck);
        else if (pick == UserMessages.RenameDeckTitle)
            await PromptRenameDeckAsync(deck);
        else if (pick == UserMessages.DeleteDeckTitle)
            await ConfirmAndDeleteDeckAsync(deck);
    }

    private async Task OnDeckHubPictureSheetAsync(DeckEntity deck)
    {
        if (_viewModel.IsBusy) return;

        var choose = UserMessages.DeckHubPictureChooseCard;
        var clear = UserMessages.DeckHubPictureClear;
        const string cancel = "Cancel";
        string pick = await DisplayActionSheetAsync(
            UserMessages.DeckHubPictureSheetTitle,
            cancel,
            null,
            choose,
            clear);

        if (pick == clear)
        {
            await _viewModel.ClearDeckHubCoverAsync(deck);
            return;
        }

        if (pick != choose) return;

        var picker = _serviceProvider.GetRequiredService<CardSearchPickerPage>();
        picker.Title = UserMessages.DeckHubPicturePickerTitle;
        await Navigation.PushModalAsync(picker);
        var card = await picker.WaitForResultAsync();
        if (card == null) return;

        await _viewModel.ApplyDeckHubCoverFromPickerAsync(deck, card);
    }

    private async Task PromptRenameDeckAsync(DeckEntity deck)
    {
        string? newName = await DisplayPromptAsync(
            UserMessages.RenameDeckTitle,
            UserMessages.RenameDeckPrompt,
            initialValue: deck.Name,
            maxLength: 80);

        if (!string.IsNullOrWhiteSpace(newName) && newName != deck.Name)
            await _viewModel.RenameDeckAsync(deck, newName.Trim());
    }

    private async Task ConfirmAndDeleteDeckAsync(DeckEntity deck)
    {
        bool confirmed = await DisplayAlertAsync(
            UserMessages.DeleteDeckTitle,
            UserMessages.DeleteDeckMessage(deck.Name),
            "Delete", "Cancel");

        if (confirmed)
            await _viewModel.DeleteDeckAsync(deck);
    }

    private void OnImportClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnImportClickedAsync, "Decks.OnImportClicked");

    private async Task OnImportClickedAsync()
    {
        if (_viewModel.IsBusy)
            return;

        var page = _serviceProvider.GetRequiredService<PasteDecklistPage>();
        await Navigation.PushModalAsync(page);
        var result = await page.WaitForResultAsync();

        switch (result.Kind)
        {
            case DeckImportSheetKind.PasteText when !string.IsNullOrWhiteSpace(result.Text):
                await _viewModel.ImportDeckFromPlainTextAsync(result.Text);
                break;
            case DeckImportSheetKind.PasteLink when !string.IsNullOrWhiteSpace(result.Url):
                await _viewModel.ImportDeckFromUrlAsync(result.Url);
                break;
            case DeckImportSheetKind.File when result.File != null:
                await _viewModel.ImportPickedFileAsync(result.File);
                break;
        }
    }

    private void OnExportClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnExportClickedAsync, "Decks.OnExportClicked");

    private async Task OnExportClickedAsync()
    {
        if (_viewModel.IsBusy)
            return;

        await _viewModel.ExportDecks();
    }

    private void OnExploreClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnExploreClickedAsync, "Decks.OnExploreClicked");

    private async Task OnExploreClickedAsync()
    {
        if (_viewModel.IsBusy)
            return;

        await Shell.Current.GoToAsync("mtgjsondecks");
    }

    private void OnDeckSelectionChanged(object? sender, SelectionChangedEventArgs e) =>
        SafeAsync.Run(() => OnDeckSelectionChangedAsync(sender, e), "Decks.OnDeckSelectionChanged");

    private async Task OnDeckSelectionChangedAsync(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection?.FirstOrDefault() is DeckEntity deck)
            await _viewModel.DeckTappedCommand.ExecuteAsync(deck);

        if (sender is CollectionView cv)
            cv.SelectedItem = null;
    }
}
