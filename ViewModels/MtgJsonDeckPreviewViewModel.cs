using AetherVault.Core;
using AetherVault.Models;
using AetherVault.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;

namespace AetherVault.ViewModels;

public partial class MtgJsonDeckPreviewViewModel : BaseViewModel
{
    private readonly MtgJsonDeckListService _deckListService;
    private readonly MtgJsonDeckImporter _importer;
    private readonly IToastService _toast;

    private MtgJsonDeck? _deck;
    private string _fileName = "";

    [ObservableProperty]
    public partial string DeckName { get; set; } = "Sample deck";

    [ObservableProperty]
    public partial string DeckMeta { get; set; } = "";

    [ObservableProperty]
    public partial ObservableCollection<MtgJsonDeckPreviewGroup> Groups { get; set; } = [];

    [ObservableProperty]
    public partial bool CanImport { get; set; }

    public MtgJsonDeckPreviewViewModel(
        MtgJsonDeckListService deckListService,
        MtgJsonDeckImporter importer,
        IToastService toast)
    {
        _deckListService = deckListService;
        _importer = importer;
        _toast = toast;
    }

    public async Task LoadAsync(string fileName, string? deckName)
    {
        _fileName = fileName?.Trim() ?? "";
        if (!string.IsNullOrWhiteSpace(deckName))
            DeckName = deckName.Trim();

        if (IsBusy) return;
        IsBusy = true;
        CanImport = false;
        StatusIsError = false;
        StatusMessage = UserMessages.LoadingDeckList;
        Groups = [];
        _deck = null;

        try
        {
            if (_fileName.Length == 0)
            {
                StatusIsError = true;
                StatusMessage = UserMessages.ImportDeckPreviewFailed;
                return;
            }

            var deck = await _deckListService.GetDeckAsync(_fileName);
            if (deck == null)
            {
                StatusIsError = true;
                StatusMessage = UserMessages.ImportDeckPreviewFailed;
                return;
            }

            _deck = deck;
            if (!string.IsNullOrWhiteSpace(deck.Name))
                DeckName = deck.Name;

            var groups = MtgJsonDeckPreviewList.Build(deck);
            int total = groups.Sum(g => g.TotalQuantity);
            string type = string.IsNullOrWhiteSpace(deck.Type) ? "Sample deck" : deck.Type;
            string code = string.IsNullOrWhiteSpace(deck.Code) ? "" : $" · {deck.Code}";
            string date = string.IsNullOrWhiteSpace(deck.ReleaseDate) ? "" : $" · {deck.ReleaseDate}";
            DeckMeta = $"{type}{code}{date} · {total} cards";

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                Groups = new ObservableCollection<MtgJsonDeckPreviewGroup>(groups);
                CanImport = groups.Count > 0;
                StatusMessage = CanImport ? UserMessages.StatusClear : UserMessages.ImportDeckPreviewFailed;
                StatusIsError = !CanImport;
            });
        }
        catch (Exception ex)
        {
            Logger.LogStuff($"Sample deck preview failed: {ex.Message}", LogLevel.Error);
            StatusIsError = true;
            StatusMessage = UserMessages.LoadFailed(ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task ImportAsync()
    {
        if (!CanImport || _deck == null || IsBusy)
            return;

        IsBusy = true;
        StatusIsError = false;
        StatusMessage = UserMessages.ImportingMtgJsonDeck;

        try
        {
            var progress = new Progress<string>(msg => MainThread.BeginInvokeOnMainThread(() => StatusMessage = msg));
            var result = await _importer.ImportDeckAsync(_deck, progress);

            if (!result.Success)
            {
                StatusIsError = true;
                StatusMessage = UserMessages.MtgJsonDeckImportFailed;
                _toast?.Show(UserMessages.MtgJsonDeckImportFailed);
                return;
            }

            StatusMessage = UserMessages.StatusClear;
            var toast = UserMessages.MtgJsonDeckImportedToast(_deck.Name, result.CardsAdded);
            if (result.MissingUuids.Count > 0)
            {
                Logger.LogStuff($"MTGJSON import: {result.MissingUuids.Count} cards not in local DB. First: {result.MissingUuids[0]}", LogLevel.Warning);
                toast += $" {result.MissingUuids.Count} card{(result.MissingUuids.Count == 1 ? "" : "s")} not found — try updating the card database.";
            }
            _toast?.Show(toast);

            await ShellDeckDetailNavigation.GoToAsync(result.DeckId);
        }
        catch (Exception ex)
        {
            Logger.LogStuff($"MTGJSON deck import failed: {ex.Message}", LogLevel.Error);
            StatusIsError = true;
            StatusMessage = UserMessages.ImportFailed(ex.Message);
            _toast?.Show(UserMessages.MtgJsonDeckImportFailed);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
