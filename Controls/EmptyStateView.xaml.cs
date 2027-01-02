namespace AetherVault.Controls;

/// <summary>
/// Reusable empty state: tinted SVG icon (<see cref="Core.Icons"/>) + message + optional secondary.
/// Set <see cref="ActionText"/> to show a primary action button.
/// </summary>
public partial class EmptyStateView : ContentView
{
    public static readonly BindableProperty MessageProperty = BindableProperty.Create(
        nameof(Message), typeof(string), typeof(EmptyStateView), string.Empty);

    public static readonly BindableProperty SecondaryMessageProperty = BindableProperty.Create(
        nameof(SecondaryMessage), typeof(string), typeof(EmptyStateView), string.Empty);

    public static readonly BindableProperty IconGlyphProperty = BindableProperty.Create(
        nameof(IconGlyph), typeof(string), typeof(EmptyStateView), string.Empty,
        propertyChanged: (b, _, _) => ((EmptyStateView)b).UpdateIconVisibility());

    public static readonly BindableProperty ActionTextProperty = BindableProperty.Create(
        nameof(ActionText), typeof(string), typeof(EmptyStateView), string.Empty,
        propertyChanged: (b, _, _) => ((EmptyStateView)b).UpdateActionVisibility());

    public event EventHandler? ActionClicked;

    public string Message
    {
        get => (string)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public string SecondaryMessage
    {
        get => (string)GetValue(SecondaryMessageProperty);
        set => SetValue(SecondaryMessageProperty, value);
    }

    /// <summary>MauiImage SVG name from <see cref="Core.Icons"/>.</summary>
    public string IconGlyph
    {
        get => (string)GetValue(IconGlyphProperty);
        set => SetValue(IconGlyphProperty, value);
    }

    /// <summary>When set, shows a primary action button with this label.</summary>
    public string ActionText
    {
        get => (string)GetValue(ActionTextProperty);
        set => SetValue(ActionTextProperty, value);
    }

    public EmptyStateView()
    {
        InitializeComponent();
    }

    private void UpdateIconVisibility()
    {
        if (IconImage != null)
            IconImage.IsVisible = !string.IsNullOrEmpty(IconGlyph);
    }

    private void UpdateActionVisibility()
    {
        if (ActionButton != null)
            ActionButton.IsVisible = !string.IsNullOrWhiteSpace(ActionText);
    }

    private void OnActionButtonClicked(object? sender, EventArgs e) =>
        ActionClicked?.Invoke(this, e);

    protected override void OnParentSet()
    {
        base.OnParentSet();
        UpdateIconVisibility();
        UpdateActionVisibility();
    }
}
