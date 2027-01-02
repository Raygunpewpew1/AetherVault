using AetherVault.Core;

namespace AetherVault.Services;

/// <summary>Persists which formats the card-detail legality section shows.</summary>
public static class LegalityDisplayPreferences
{
    private const string SelectedFormatsKey = "card_detail_legality_formats";

    public static event EventHandler? Changed;

    public static DeckFormat[] GetSelectedFormats() =>
        LegalityFormatSelection.Parse(Preferences.Default.Get(SelectedFormatsKey, ""));

    public static void SetSelectedFormats(IEnumerable<DeckFormat> formats)
    {
        Preferences.Default.Set(SelectedFormatsKey, LegalityFormatSelection.Serialize(formats));
        Changed?.Invoke(null, EventArgs.Empty);
    }
}
