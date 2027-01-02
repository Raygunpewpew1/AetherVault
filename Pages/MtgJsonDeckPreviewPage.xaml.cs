using AetherVault.Core;
using AetherVault.ViewModels;

namespace AetherVault.Pages;

[QueryProperty(nameof(FileName), "fileName")]
[QueryProperty(nameof(DeckName), "name")]
public partial class MtgJsonDeckPreviewPage : ContentPage
{
    private readonly MtgJsonDeckPreviewViewModel _viewModel;
    private string _fileName = "";
    private string _deckName = "";
    private string _loadedFileName = "";

    public MtgJsonDeckPreviewPage(MtgJsonDeckPreviewViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    public string FileName
    {
        get => _fileName;
        set => _fileName = Uri.UnescapeDataString(value ?? "");
    }

    public string DeckName
    {
        get => _deckName;
        set => _deckName = Uri.UnescapeDataString(value ?? "");
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (string.Equals(_loadedFileName, _fileName, StringComparison.Ordinal) && _viewModel.Groups.Count > 0)
            return;

        _loadedFileName = _fileName;
        SafeAsync.Run(() => _viewModel.LoadAsync(_fileName, _deckName), "MtgJsonDeckPreview.OnAppearing");
    }
}
