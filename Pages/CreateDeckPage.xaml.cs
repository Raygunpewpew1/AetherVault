using AetherVault.Core;
using AetherVault.Services.DeckBuilder;

namespace AetherVault.Pages;

public partial class CreateDeckPage : ContentPage
{
    private readonly DeckBuilderService _deckService;
    private readonly TaskCompletionSource<int?> _tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Dictionary<DeckFormat, Button> _formatChips = [];

    private DeckFormat _selectedFormat = DeckFormat.Commander;
    private int _existingDeckCount;
    private string _defaultName = DeckDefaultName.FromDeckCount(0);

    private static readonly DeckFormat[] PrimaryFormats =
    [
        DeckFormat.Commander,
        DeckFormat.Standard,
        DeckFormat.Modern,
        DeckFormat.Pioneer,
        DeckFormat.Pauper,
    ];

    private static readonly DeckFormat[] MoreFormats =
    [
        DeckFormat.Legacy,
        DeckFormat.Vintage,
        DeckFormat.PauperCommander,
        DeckFormat.Oathbreaker,
        DeckFormat.Brawl,
        DeckFormat.Historic,
        DeckFormat.Timeless,
    ];

    public CreateDeckPage(DeckBuilderService deckService)
    {
        InitializeComponent();
        _deckService = deckService;
        BuildFormatChips();
        SelectFormat(DeckFormat.Commander);
        NameEntry.Text = _defaultName;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        SafeAsync.Run(PrefillDefaultNameAsync, "CreateDeck.OnAppearing");
    }

    private async Task PrefillDefaultNameAsync()
    {
        await RefreshDefaultNameAsync();
    }

    private async Task RefreshDefaultNameAsync()
    {
        try
        {
            var decks = await _deckService.GetDecksAsync();
            _existingDeckCount = decks.Count;
        }
        catch
        {
            _existingDeckCount = 0;
        }

        string previousDefault = _defaultName;
        _defaultName = DeckDefaultName.FromDeckCount(_existingDeckCount);

        string current = NameEntry.Text?.Trim() ?? string.Empty;
        if (current.Length == 0 || current == previousDefault)
            NameEntry.Text = _defaultName;
    }

    private void BuildFormatChips()
    {
        foreach (var format in PrimaryFormats)
            PrimaryFormatChips.Add(CreateFormatChip(format));

        foreach (var format in MoreFormats)
            MoreFormatChips.Add(CreateFormatChip(format));
    }

    private Button CreateFormatChip(DeckFormat format)
    {
        var chip = new Button
        {
            Text = format.ToDisplayName(),
            FontSize = 13,
            Padding = new Thickness(12, 8),
            CornerRadius = 16,
            Margin = new Thickness(0, 0, 8, 8),
            BorderWidth = 1,
            CommandParameter = format,
        };
        chip.Clicked += OnFormatChipClicked;
        _formatChips[format] = chip;
        return chip;
    }

    private void OnFormatChipClicked(object? sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: DeckFormat format })
            SelectFormat(format);
    }

    private void SelectFormat(DeckFormat format)
    {
        _selectedFormat = format;
        foreach (var (chipFormat, chip) in _formatChips)
        {
            bool selected = chipFormat == format;
            chip.BackgroundColor = selected ? Palette.Accent : Palette.CardBackground;
            chip.TextColor = selected ? Palette.OnPrimary : Palette.TextPrimary;
            chip.BorderColor = selected ? Palette.Primary : Palette.PanelStroke;
            chip.FontAttributes = selected ? FontAttributes.Bold : FontAttributes.None;
        }

        FormatDescriptionLabel.Text = GetFormatDescription(format);
    }

    /// <summary>Short, friendly primer per format so first-time builders know what they're signing up for.</summary>
    private static string GetFormatDescription(DeckFormat format) => format switch
    {
        DeckFormat.Commander =>
            "100 cards, all different (except basic lands), built around a legendary commander. Cards must match your commander's colors.",
        DeckFormat.PauperCommander =>
            "Commander, but with common cards only — 100 singleton cards behind an uncommon commander.",
        DeckFormat.Oathbreaker =>
            "60 singleton cards led by a planeswalker and a signature spell.",
        DeckFormat.Brawl =>
            "Commander's little sibling: 60 singleton Standard-legal cards behind a legendary commander.",
        DeckFormat.Standard =>
            "60+ cards from the most recent sets, up to 4 copies each, plus an optional 15-card sideboard.",
        DeckFormat.Modern =>
            "60+ cards from 2003 onward, up to 4 copies each, plus an optional 15-card sideboard.",
        DeckFormat.Pioneer =>
            "60+ cards from 2012 onward, up to 4 copies each, plus an optional 15-card sideboard.",
        DeckFormat.Legacy =>
            "60+ cards from all of Magic's history (with a ban list), up to 4 copies each.",
        DeckFormat.Vintage =>
            "60+ cards, nearly everything is legal — some powerful cards are restricted to 1 copy.",
        DeckFormat.Pauper =>
            "60+ cards using commons only, up to 4 copies each.",
        DeckFormat.Historic =>
            "60+ cards from MTG Arena's full catalog, up to 4 copies each.",
        DeckFormat.Timeless =>
            "60+ cards, MTG Arena's most open format, up to 4 copies each.",
        _ => "60+ cards, up to 4 copies each."
    };

    /// <summary>Awaitable result: new deck ID, or null if cancelled.</summary>
    public Task<int?> WaitForResultAsync() => _tcs.Task;

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _tcs.TrySetResult(null);
    }

    private void OnCreateClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnCreateClickedAsync, "CreateDeck.OnCreateClicked");

    private async Task OnCreateClickedAsync()
    {
        await RefreshDefaultNameAsync();
        var name = DeckDefaultName.Resolve(NameEntry.Text, _existingDeckCount);
        ErrorLabel.IsVisible = false;

        try
        {
            int newId = await _deckService.CreateDeckAsync(name, _selectedFormat);
            _tcs.TrySetResult(newId);
            await Navigation.PopModalAsync();
        }
        catch (Exception ex)
        {
            ErrorLabel.Text = $"Failed: {ex.Message}";
            ErrorLabel.IsVisible = true;
        }
    }

    private void OnCancelClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnCancelClickedAsync, "CreateDeck.OnCancelClicked");

    private async Task OnCancelClickedAsync()
    {
        _tcs.TrySetResult(null);
        await Navigation.PopModalAsync();
    }
}
