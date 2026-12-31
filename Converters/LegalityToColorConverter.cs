using AetherVault.Core;

namespace AetherVault.Converters;

/// <summary>
/// Converts <see cref="LegalityStatus"/> to a display color for format legality labels.
/// </summary>
public class LegalityToColorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
    {
        if (value is not LegalityStatus status)
            return Palette.TextSecondary;

        return status switch
        {
            LegalityStatus.Legal => Palette.LegalGreen,
            LegalityStatus.Banned => Palette.BannedRed,
            LegalityStatus.Restricted => Palette.RestrictedYellow,
            _ => Palette.TextSecondary
        };
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
        => throw new NotImplementedException();
}
