using AetherVault.Core;
using AetherVault.Models;
using AetherVault.Services;
using AetherVault.ViewModels;
#if ANDROID
using Android.OS;
#endif

namespace AetherVault.Pages;

public partial class MtgJsonDecksPage : ContentPage
{
    private readonly MtgJsonDecksViewModel _viewModel;

    public MtgJsonDecksPage(MtgJsonDecksViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        SafeAsync.Run(OnAppearingAsync, "MtgJsonDecks.OnAppearing");
    }

    private async Task OnAppearingAsync()
    {

#if ANDROID
        var apiLevel = (int)Build.VERSION.SdkInt;
#else
        const int apiLevel = 0;
#endif
        Logger.LogStuff(
            $"[MtgJsonDecks] Page appear manufacturer={DeviceInfo.Manufacturer} model={DeviceInfo.Model} " +
            $"version={DeviceInfo.VersionString} idiom={DeviceInfo.Idiom} apiLevel={apiLevel} logFile={AppDataManager.GetLogPath()}",
            LogLevel.Info);

        if (_viewModel.Decks.Count == 0 && !_viewModel.IsBusy)
            await _viewModel.LoadDeckListAsync(false);
    }

    private void OnDeckSelectionChanged(object? sender, SelectionChangedEventArgs e) =>
        SafeAsync.Run(() => OnDeckSelectionChangedAsync(sender, e), "MtgJsonDecks.OnDeckSelectionChanged");

    private async Task OnDeckSelectionChangedAsync(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection?.FirstOrDefault() is MtgJsonDeckListEntry entry)
        {
            Logger.LogStuff($"[MtgJsonDecks] Row selected file={entry.FileName}", LogLevel.Info);
            if (sender is CollectionView cv)
                cv.SelectedItem = null;

            string file = Uri.EscapeDataString(entry.FileName ?? "");
            string name = Uri.EscapeDataString(entry.Name ?? "");
            await Shell.Current.GoToAsync($"mtgjsondeckpreview?fileName={file}&name={name}");
        }
    }
}
