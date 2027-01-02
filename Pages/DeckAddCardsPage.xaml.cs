using AetherVault.Core;
using AetherVault.ViewModels;

namespace AetherVault.Pages;

public partial class DeckAddCardsPage : ContentPage
{
    private readonly DeckAddCardsViewModel _addCardsVm;
    private Func<Task>? _dismissModal;

    public DeckAddCardsPage(DeckAddCardsViewModel addCardsVm)
    {
        InitializeComponent();
        _addCardsVm = addCardsVm;
        AddResultsCardGrid.CardClicked += OnAddResultCardClicked;
    }

    private void OnAddResultCardClicked(string cardUuid) => _addCardsVm.OnResultCardClicked(cardUuid);

    /// <summary>Strategy chip: pick a commander archetype for the suggestion engine.</summary>
    private void OnStrategyChipClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnStrategyChipClickedAsync, "DeckAddCards.OnStrategyChipClicked");

    private async Task OnStrategyChipClickedAsync()
    {
        const string cancel = "Cancel";
        string pick = await DisplayActionSheetAsync(
            Constants.UserMessages.DeckAddStrategySheetTitle,
            cancel,
            null,
            _addCardsVm.CommanderArchetypePickerItems);
        if (string.IsNullOrEmpty(pick) || pick == cancel) return;

        int index = Array.IndexOf(_addCardsVm.CommanderArchetypePickerItems, pick);
        if (index >= 0)
            _addCardsVm.CommanderArchetypePickerIndex = index;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _addCardsVm.AttachGrid(AddResultsCardGrid);
        AddResultsCardGrid.OnResume();
        _addCardsVm.NotifyAddCardsSheetAppeared();
    }

    /// <summary>Pops the modal using the same navigation object that opened it.</summary>
    public void Init(DeckDetailViewModel deckVm, Func<Task> dismissModal)
    {
        _addCardsVm.PrepareModalTarget(deckVm.ConsumePendingAddModalTargetSection());
        _addCardsVm.AttachHost(deckVm);

        BindingContext = _addCardsVm;
        _dismissModal = dismissModal;
        _addCardsVm.AddCardsModalDismissAction = async () =>
        {
            _addCardsVm.ClearAddCardSearch();
            await dismissModal();
        };
    }

    protected override void OnDisappearing()
    {
        _addCardsVm.AddCardsModalDismissAction = null;
        _addCardsVm.DetachHost();
        _addCardsVm.DetachGrid();
        _addCardsVm.ClearAddCardSearch();
        base.OnDisappearing();
    }

    protected override bool OnBackButtonPressed()
    {
        if (_addCardsVm.HasStagedAddItems)
        {
            SafeAsync.Run(OnDoneClickedAsync, "DeckAddCards.OnBackButtonPressed");
            return true;
        }

        return base.OnBackButtonPressed();
    }

    private void OnDoneClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnDoneClickedAsync, "DeckAddCards.OnDoneClicked");

    private async Task OnDoneClickedAsync()
    {
        if (_addCardsVm.HasStagedAddItems)
        {
            const string cancel = "Cancel";
            string pick = await DisplayActionSheetAsync(
                Constants.UserMessages.DeckAddStagedDoneTitle,
                cancel,
                null,
                Constants.UserMessages.DeckAddStagedDoneAdd,
                Constants.UserMessages.DeckAddStagedDoneDiscard);
            if (string.IsNullOrEmpty(pick) || pick == cancel)
                return;
            if (pick == Constants.UserMessages.DeckAddStagedDoneAdd)
            {
                await _addCardsVm.AddStagedCardsToDeckCommand.ExecuteAsync(null);
                if (_addCardsVm.HasStagedAddItems)
                    return;
            }
        }

        _addCardsVm.ClearAddCardSearch();

        if (_dismissModal != null)
            await _dismissModal();
        else
            await Navigation.PopModalAsync();
    }
}
