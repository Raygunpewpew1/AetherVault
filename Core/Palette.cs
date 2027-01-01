namespace AetherVault.Core;

/// <summary>
/// Code-side mirror of <c>Resources/Styles/AppColors.xaml</c>.
/// Keep hex values in sync with that file; do not scatter new literals elsewhere.
/// </summary>
public static class Palette
{
    public static readonly Color Primary = Color.FromArgb("#52E3FF");
    /// <summary>Darker cyan for pressed/hover — not Uranium "Primary in dark theme".</summary>
    public static readonly Color PrimaryDark = Color.FromArgb("#1FB8D6");
    /// <summary>Secondary violet accent paired with cyan Primary.</summary>
    public static readonly Color Accent = Color.FromArgb("#A78BFA");
    public static readonly Color OnPrimary = Color.FromArgb("#061023");
    public static readonly Color Background = Color.FromArgb("#070B1A");
    public static readonly Color Surface = Color.FromArgb("#0E1430");
    public static readonly Color CardBackground = Color.FromArgb("#161D3F");
    public static readonly Color PanelStroke = Color.FromArgb("#2A3560");
    public static readonly Color IconMuted = Color.FromArgb("#4A5A96");
    public static readonly Color PrimaryTint = Color.FromArgb("#2652E3FF");
    public static readonly Color WarningTint = Color.FromArgb("#33FFD166");
    public static readonly Color TextPrimary = Color.FromArgb("#EEF3FF");
    public static readonly Color TextSecondary = Color.FromArgb("#98A6D4");
    public static readonly Color ErrorColor = Color.FromArgb("#FF6B8A");
    public static readonly Color LegalGreen = Color.FromArgb("#4ADE80");
    public static readonly Color BannedRed = Color.FromArgb("#FF5C7A");
    public static readonly Color RestrictedYellow = Color.FromArgb("#FFD166");
    public static readonly Color RarityCommon = Color.FromArgb("#C7D2E8");
    public static readonly Color RarityUncommon = Color.FromArgb("#9FC4FF");
    public static readonly Color RarityRare = Color.FromArgb("#FFD166");
    public static readonly Color RarityMythic = Color.FromArgb("#FF9A5C");

    /// <summary>Chart series (same order as ChartPalette in AppColors.xaml).</summary>
    public static readonly Color[] ChartPalette =
    [
        Color.FromArgb("#8B7CFF"),
        Color.FromArgb("#52E3FF"),
        Color.FromArgb("#FF6B9D"),
        Color.FromArgb("#FFD166"),
        Color.FromArgb("#4ADE80"),
        Color.FromArgb("#FB7185"),
        Color.FromArgb("#C084FC"),
        Color.FromArgb("#38BDF8"),
    ];
}
