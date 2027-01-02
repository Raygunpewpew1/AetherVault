using AetherVault.Core;
using AetherVault.Services;

namespace AetherVault.Pages;

public partial class PasteDecklistPage : ContentPage
{
    private readonly TaskCompletionSource<DeckImportSheetResult> _tcs =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private bool _linkMode;

    public PasteDecklistPage()
    {
        InitializeComponent();
    }

    public Task<DeckImportSheetResult> WaitForResultAsync() => _tcs.Task;

    /// <summary>Kept so older call sites that still expect pasted text keep compiling.</summary>
    public async Task<string?> WaitForTextAsync()
    {
        var result = await WaitForResultAsync();
        return result.Kind == DeckImportSheetKind.PasteText ? result.Text : null;
    }

    private void OnTextModeClicked(object? sender, EventArgs e) => SetLinkMode(false);

    private void OnLinkModeClicked(object? sender, EventArgs e) => SetLinkMode(true);

    private void SetLinkMode(bool linkMode)
    {
        _linkMode = linkMode;
        TextPane.IsVisible = !linkMode;
        LinkPane.IsVisible = linkMode;
        ApplyModeButtonStyles();
        ErrorLabel.IsVisible = false;
    }

    private void ApplyModeButtonStyles()
    {
        if (_linkMode)
        {
            LinkModeButton.BackgroundColor = GetAccent();
            LinkModeButton.TextColor = GetOnPrimary();
            LinkModeButton.FontAttributes = FontAttributes.Bold;
            TextModeButton.BackgroundColor = GetCardBackground();
            TextModeButton.TextColor = GetTextPrimary();
            TextModeButton.FontAttributes = FontAttributes.None;
        }
        else
        {
            TextModeButton.BackgroundColor = GetAccent();
            TextModeButton.TextColor = GetOnPrimary();
            TextModeButton.FontAttributes = FontAttributes.Bold;
            LinkModeButton.BackgroundColor = GetCardBackground();
            LinkModeButton.TextColor = GetTextPrimary();
            LinkModeButton.FontAttributes = FontAttributes.None;
        }
    }

    private void OnPasteClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnPasteClickedAsync, "PasteDecklist.OnPasteClicked");

    private async Task OnPasteClickedAsync()
    {
        string? clip = await Clipboard.Default.GetTextAsync();
        if (string.IsNullOrWhiteSpace(clip))
        {
            ErrorLabel.Text = "Clipboard is empty.";
            ErrorLabel.IsVisible = true;
            return;
        }

        string trimmed = clip.Trim();
        if (LooksLikeUrl(trimmed))
        {
            SetLinkMode(true);
            LinkEntry.Text = trimmed;
        }
        else
        {
            SetLinkMode(false);
            DeckEditor.Text = trimmed;
        }

        ErrorLabel.IsVisible = false;
    }

    private void OnFromFileClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnFromFileClickedAsync, "PasteDecklist.OnFromFileClicked");

    private async Task OnFromFileClickedAsync()
    {
        var file = await FilePickerHelper.PickDeckImportFileAsync("Select a deck file to import (CSV or TXT)");
        if (file == null)
            return;

        await CompleteAsync(DeckImportSheetResult.FromFile(file));
    }

    private void OnImportClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnImportClickedAsync, "PasteDecklist.OnImportClicked");

    private async Task OnImportClickedAsync()
    {
        if (_linkMode)
        {
            var url = LinkEntry.Text;
            if (string.IsNullOrWhiteSpace(url))
            {
                ErrorLabel.Text = UserMessages.ImportDeckLinkEmpty;
                ErrorLabel.IsVisible = true;
                return;
            }

            await CompleteAsync(DeckImportSheetResult.FromPasteLink(url.Trim()));
            return;
        }

        var raw = DeckEditor.Text;
        if (string.IsNullOrWhiteSpace(raw))
        {
            ErrorLabel.Text = UserMessages.ImportDeckPasteEmpty;
            ErrorLabel.IsVisible = true;
            return;
        }

        await CompleteAsync(DeckImportSheetResult.FromPasteText(raw));
    }

    private void OnCancelClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnCancelClickedAsync, "PasteDecklist.OnCancelClicked");

    private async Task OnCancelClickedAsync()
    {
        await CompleteAsync(DeckImportSheetResult.Cancelled);
    }

    private async Task CompleteAsync(DeckImportSheetResult result)
    {
        ErrorLabel.IsVisible = false;
        _tcs.TrySetResult(result);
        await Navigation.PopModalAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _tcs.TrySetResult(DeckImportSheetResult.Cancelled);
    }

    private static bool LooksLikeUrl(string text) =>
        text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
        text.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    private Color GetAccent() => GetResourceColor("Accent", Colors.Cyan);
    private Color GetOnPrimary() => GetResourceColor("OnPrimary", Colors.Black);
    private Color GetCardBackground() => GetResourceColor("CardBackground", Colors.DimGray);
    private Color GetTextPrimary() => GetResourceColor("TextPrimary", Colors.White);

    private static Color GetResourceColor(string key, Color fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color)
            return color;
        return fallback;
    }
}
