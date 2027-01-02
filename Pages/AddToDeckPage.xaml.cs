using AetherVault.Core;
using AetherVault.Models;
using AetherVault.Services.DeckBuilder;

namespace AetherVault.Pages;

public record AddToDeckResult(int DeckId, string DeckName, string Section, int Quantity);

public partial class AddToDeckPage : ContentPage
{
    private readonly DeckBuilderService _deckService;
    private readonly IServiceProvider _serviceProvider;
    private int _quantity = 1;
    private List<DeckEntity> _decks = [];
    private List<string> _deckLabels = [];
    private readonly TaskCompletionSource<AddToDeckResult?> _tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _suppressPickerEvents;
    private bool _awaitingCreateResult;

    /// <summary>Set by caller after resolving from DI; used when opening for a specific card.</summary>
    public string CardUuid { get; set; } = "";

    /// <summary>Set by caller after resolving from DI; displayed as title.</summary>
    public string CardName { get; set; } = "";

    /// <summary>Optional; preselect this deck when available.</summary>
    public int? InitialDeckId { get; set; }

    /// <summary>Optional; preselect this section (e.g. "Main", "Sideboard").</summary>
    public string? InitialSection { get; set; }

    public Task<AddToDeckResult?> WaitForResultAsync() => _tcs.Task;

    public AddToDeckPage(DeckBuilderService deckService, IServiceProvider serviceProvider)
    {
        InitializeComponent();
        _deckService = deckService;
        _serviceProvider = serviceProvider;
        ApplySectionOptions(DeckFormat.Standard, requestedSection: DeckFormatRules.AddToDeckMainSection);
        SectionPicker.SelectedItemChanged += (_, _) =>
        {
            if (!_suppressPickerEvents)
                UpdateConfirmText();
        };
        DeckPicker.SelectedItemChanged += (_, _) =>
        {
            if (_suppressPickerEvents)
                return;
            RefreshSectionsForSelectedDeck();
            UpdateConfirmText();
        };
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        SafeAsync.Run(OnAppearingAsync, "AddToDeck.OnAppearing");
    }

    private async Task OnAppearingAsync()
    {
        TitleLabel.Text = CardName;
        QuantitySelector.Quantity = _quantity;
        QuantitySelector.Minimum = 1;
        QuantitySelector.Maximum = 999;
        QuantitySelector.QuantityChanged += OnQuantitySelectorQuantityChanged;
        QuantitySelector.EditRequested += OnQuantitySelectorEditRequested;
        UpdateQuantityUi();
        await LoadDecksAsync();
    }

    private void OnQuantitySelectorQuantityChanged(object? sender, int newQuantity)
    {
        _quantity = newQuantity;
        UpdateQuantityUi();
    }

    private void OnQuantitySelectorEditRequested(object? sender, EventArgs e) =>
        SafeAsync.Run(OnQuantitySelectorEditRequestedAsync, "AddToDeck.OnQuantitySelectorEditRequested");

    private async Task OnQuantitySelectorEditRequestedAsync()
    {
        string current = QuantitySelector.Quantity.ToString();
        string? input = await DisplayPromptAsync(
            "Set Quantity",
            "Enter desired number of copies:",
            accept: "OK",
            cancel: "Cancel",
            keyboard: Keyboard.Numeric,
            initialValue: current);

        if (string.IsNullOrWhiteSpace(input))
            return;

        if (int.TryParse(input, out int value) && value >= 1)
        {
            _quantity = Math.Min(value, QuantitySelector.Maximum);
            QuantitySelector.Quantity = _quantity;
            UpdateQuantityUi();
        }
    }

    private async Task LoadDecksAsync()
    {
        _decks = await _deckService.GetDecksAsync();
        _deckLabels = _decks.Select(d => $"{d.Name} ({d.FormatDisplay})").ToList();

        bool hasDecks = _decks.Count > 0;
        NoDeckPanel.IsVisible = !hasDecks;
        DeckPickerPanel.IsVisible = hasDecks;

        _suppressPickerEvents = true;
        try
        {
            DeckPicker.ItemsSource = _deckLabels;

            if (!hasDecks)
            {
                DeckPicker.SelectedItem = null;
                ApplySectionOptions(DeckFormat.Standard, requestedSection: DeckFormatRules.AddToDeckMainSection);
                UpdateConfirmText();
                return;
            }

            int indexToSelect = 0;

            if (InitialDeckId.HasValue)
            {
                int idx = _decks.FindIndex(d => d.Id == InitialDeckId.Value);
                if (idx >= 0)
                    indexToSelect = idx;
            }
            else
            {
                var (lastDeckId, _) = _deckService.GetLastSelection();
                if (lastDeckId.HasValue)
                {
                    int lastIdx = _decks.FindIndex(d => d.Id == lastDeckId.Value);
                    if (lastIdx >= 0)
                        indexToSelect = lastIdx;
                }
            }

            DeckPicker.SelectedItem = _deckLabels[indexToSelect];

            string? section = string.IsNullOrWhiteSpace(InitialSection) ? null : InitialSection;
            if (string.IsNullOrWhiteSpace(section))
            {
                var (_, lastSection) = _deckService.GetLastSelection();
                section = lastSection;
            }

            RefreshSectionsForSelectedDeck(section);
            UpdateConfirmText();
        }
        finally
        {
            _suppressPickerEvents = false;
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        QuantitySelector.QuantityChanged -= OnQuantitySelectorQuantityChanged;
        QuantitySelector.EditRequested -= OnQuantitySelectorEditRequested;
        // Pushing Create deck can hide this modal. Keep waiting so a new deck can
        // still receive the card instead of treating the hide as a cancel.
        if (!_awaitingCreateResult && !_tcs.Task.IsCompleted)
            _tcs.TrySetResult(null);
    }

    private void UpdateQuantityUi()
    {
        UpdateConfirmText();
    }

    private void UpdateConfirmText()
    {
        string section = GetSelectedSection();
        ConfirmButton.Text = $"Add to {section}";
    }

    private string GetSelectedSection() =>
        SectionPicker.SelectedItem as string ?? DeckFormatRules.AddToDeckMainSection;

    private DeckEntity? GetSelectedDeck()
    {
        if (DeckPicker.SelectedItem is not string label)
            return null;

        int index = _deckLabels.IndexOf(label);
        if (index < 0 || index >= _decks.Count)
            return null;

        return _decks[index];
    }

    private void RefreshSectionsForSelectedDeck(string? requestedSection = null)
    {
        var deck = GetSelectedDeck();
        var format = deck is null
            ? DeckFormat.Standard
            : EnumExtensions.ParseDeckFormat(deck.Format);
        ApplySectionOptions(format, requestedSection ?? GetSelectedSection());
    }

    private void ApplySectionOptions(DeckFormat format, string? requestedSection)
    {
        var options = DeckFormatRules.AddToDeckSections(format);
        string selected = DeckFormatRules.ResolveAddToDeckSection(requestedSection, format);

        bool wasSuppressed = _suppressPickerEvents;
        _suppressPickerEvents = true;
        try
        {
            SectionPicker.ItemsSource = options.ToList();
            SectionPicker.SelectedItem = selected;
        }
        finally
        {
            _suppressPickerEvents = wasSuppressed;
        }
    }

    private void OnQuickAddOneClicked(object? sender, EventArgs e)
    {
        _quantity = Math.Min(_quantity + 1, QuantitySelector.Maximum);
        QuantitySelector.Quantity = _quantity;
        UpdateQuantityUi();
    }

    private void OnQuickAddTwoClicked(object? sender, EventArgs e)
    {
        _quantity = Math.Min(_quantity + 2, QuantitySelector.Maximum);
        QuantitySelector.Quantity = _quantity;
        UpdateQuantityUi();
    }

    private void OnQuickAddFourClicked(object? sender, EventArgs e)
    {
        _quantity = Math.Min(_quantity + 4, QuantitySelector.Maximum);
        QuantitySelector.Quantity = _quantity;
        UpdateQuantityUi();
    }

    private void OnCreateDeckClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnCreateDeckClickedAsync, "AddToDeck.OnCreateDeckClicked");

    private async Task OnCreateDeckClickedAsync()
    {
        var modal = _serviceProvider.GetRequiredService<CreateDeckPage>();
        _awaitingCreateResult = true;
        try
        {
            await Navigation.PushModalAsync(modal);
            int? newId = await modal.WaitForResultAsync();
            if (!newId.HasValue)
                return;

            InitialDeckId = newId;
            await LoadDecksAsync();

            var deck = _decks.FirstOrDefault(d => d.Id == newId.Value);
            if (deck is null)
                return;

            var format = EnumExtensions.ParseDeckFormat(deck.Format);
            string section = DeckFormatRules.ResolveAddToDeckSection(
                string.IsNullOrWhiteSpace(InitialSection) ? DeckFormatRules.AddToDeckMainSection : InitialSection,
                format);
            int quantity = Math.Max(1, QuantitySelector.Quantity > 0 ? QuantitySelector.Quantity : _quantity);

            _tcs.TrySetResult(new AddToDeckResult(deck.Id, deck.Name, section, quantity));
            await Navigation.PopModalAsync();
        }
        finally
        {
            _awaitingCreateResult = false;
        }
    }

    private void OnConfirmClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnConfirmClickedAsync, "AddToDeck.OnConfirmClicked");

    private async Task OnConfirmClickedAsync()
    {
        var deck = GetSelectedDeck();
        if (deck is null)
        {
            await DisplayAlertAsync(UserMessages.NoDeckTitle, UserMessages.PleaseSelectDeck, "OK");
            return;
        }

        string section = DeckFormatRules.ResolveAddToDeckSection(
            GetSelectedSection(),
            EnumExtensions.ParseDeckFormat(deck.Format));
        _tcs.TrySetResult(new AddToDeckResult(deck.Id, deck.Name, section, QuantitySelector.Quantity));
        await Navigation.PopModalAsync();
    }

    private void OnCancelClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnCancelClickedAsync, "AddToDeck.OnCancelClicked");

    private async Task OnCancelClickedAsync()
    {
        _tcs.TrySetResult(null);
        await Navigation.PopModalAsync();
    }
}
