namespace AetherVault.Controls;

/// <summary>Centered icon + message in TextSecondary for idle / empty lists.</summary>
public partial class EmptyState : ContentView
{
    public static readonly BindableProperty MessageProperty = BindableProperty.Create(
        nameof(Message), typeof(string), typeof(EmptyState), string.Empty);

    public static readonly BindableProperty IconGlyphProperty = BindableProperty.Create(
        nameof(IconGlyph), typeof(string), typeof(EmptyState), string.Empty,
        propertyChanged: (b, _, _) => ((EmptyState)b).UpdateHasIcon());

    public static readonly BindableProperty HasIconProperty = BindableProperty.Create(
        nameof(HasIcon), typeof(bool), typeof(EmptyState), false);

    public static readonly BindableProperty SecondaryMessageProperty = BindableProperty.Create(
        nameof(SecondaryMessage), typeof(string), typeof(EmptyState), string.Empty,
        propertyChanged: (b, _, _) => ((EmptyState)b).UpdateHasSecondaryMessage());

    public static readonly BindableProperty HasSecondaryMessageProperty = BindableProperty.Create(
        nameof(HasSecondaryMessage), typeof(bool), typeof(EmptyState), false);

    public string Message
    {
        get => (string)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public string IconGlyph
    {
        get => (string)GetValue(IconGlyphProperty);
        set => SetValue(IconGlyphProperty, value);
    }

    public bool HasIcon
    {
        get => (bool)GetValue(HasIconProperty);
        private set => SetValue(HasIconProperty, value);
    }

    public string SecondaryMessage
    {
        get => (string)GetValue(SecondaryMessageProperty);
        set => SetValue(SecondaryMessageProperty, value);
    }

    public bool HasSecondaryMessage
    {
        get => (bool)GetValue(HasSecondaryMessageProperty);
        private set => SetValue(HasSecondaryMessageProperty, value);
    }

    public EmptyState()
    {
        InitializeComponent();
        UpdateHasIcon();
        UpdateHasSecondaryMessage();
    }

    private void UpdateHasIcon() => HasIcon = !string.IsNullOrEmpty(IconGlyph);

    private void UpdateHasSecondaryMessage() => HasSecondaryMessage = !string.IsNullOrWhiteSpace(SecondaryMessage);
}
