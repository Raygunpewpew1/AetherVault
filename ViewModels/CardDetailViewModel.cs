using AetherVault.Core;
using AetherVault.Data;
using AetherVault.Models;
using AetherVault.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using System.Text;
using System.Windows.Input;

namespace AetherVault.ViewModels;

public record PurchaseLink(string Label, string Url);

/// <summary>Keyword from MTGJSON <c>keywords</c> plus a short in-app summary (or fallback text).</summary>
public record KeywordHelpRow(string Keyword, string Summary);

/// <summary>One deck that claims the printing currently shown on card detail.</summary>
public record CardDetailDeckClaimRow(int DeckId, string DeckName, int Quantity)
{
    public string CopiesLabel => Quantity == 1 ? "1 copy" : $"{Quantity} copies";
}

public record LegalityItem(string Format, LegalityStatus Status)
{
    public string StatusText => Status switch
    {
        LegalityStatus.Legal => "Legal",
        LegalityStatus.Banned => "Banned",
        LegalityStatus.Restricted => "Restricted",
        _ => "Not Legal"
    };
}

/// <summary>
/// ViewModel for the card detail page (opened from search or collection). Loads full card data, images, multiple faces,
/// legalities, rulings, and prices. CardGalleryContext provides the list of UUIDs for swipe-to-next/prev from the same result set.
/// </summary>
public partial class CardDetailViewModel : BaseViewModel
{
    private int _imageLoadGeneration;
    private int _loadGeneration;
    private bool _rulingsLoaded;
    private bool _otherPrintingsStripRevealed;
    private string? _legalitiesUuid;
    private readonly ICatalogLifecycleService _catalog;
    private readonly ICardSearchService _cardSearch;
    private readonly ICollectionService _collection;
    private readonly IDeckRepository _decks;
    private readonly IPriceService _prices;
    private readonly ImageDownloadService _images;
    private readonly CardGalleryContext _galleryContext;
    private readonly DeckSynergyNavigationContext _deckSynergyNavigationContext;
    private readonly ICardImageSaveService _cardImageSave;
    private readonly IToastService _toast;
    private readonly IOtherPrintingsOpener _otherPrintingsOpener;
    private List<OtherPrintingSummary> _allOtherPrintings = [];

    // ── Bindable properties (detail UI binds to these) ──

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMultipleFaces))]
    [NotifyPropertyChangedFor(nameof(HasRulings))]
    [NotifyPropertyChangedFor(nameof(HasPurchaseLinks))]
    public partial Card Card { get; set; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentFace))]
    [NotifyPropertyChangedFor(nameof(HasMultipleFaces))]
    public partial Card[] Faces { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentFace))]
    public partial int CurrentFaceIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsImageLoading))]
    public partial SKImage? CardImage { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsImageLoading))]
    public partial bool CardImageLoadFailed { get; set; }

    public bool IsImageLoading => CardImage == null && !CardImageLoadFailed;

    [ObservableProperty]
    public partial bool IsInCollection { get; set; }

    [ObservableProperty]
    public partial string PriceDisplay { get; set; } = "";

    [ObservableProperty]
    public partial bool IsPriceVisible { get; set; }

    [ObservableProperty]
    public partial CardPriceData PriceData { get; set; } = CardPriceData.Empty;

    [ObservableProperty]
    public partial string CardPosition { get; set; } = "";

    [ObservableProperty]
    public partial Color RarityColor { get; set; } = Colors.Transparent;

    [ObservableProperty]
    public partial string CombinedText { get; set; } = "";

    [ObservableProperty]
    public partial bool IsTextVisible { get; set; }

    [ObservableProperty]
    public partial string PtText { get; set; } = "";

    [ObservableProperty]
    public partial bool IsPtVisible { get; set; }

    [ObservableProperty]
    public partial string SetInfoText { get; set; } = "";

    [ObservableProperty]
    public partial bool IsSetSymbolVisible { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowOtherPrintingsStrip))]
    public partial List<OtherPrintingSummary> OtherPrintings { get; set; } = [];

    public bool HasOtherPrintings => OtherPrintingsTotalCount > 0;

    public bool ShowOtherPrintingsStrip => OtherPrintings.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOtherPrintings))]
    [NotifyPropertyChangedFor(nameof(ShowOtherPrintingsSection))]
    [NotifyPropertyChangedFor(nameof(ShowSeeAllPrintings))]
    [NotifyPropertyChangedFor(nameof(SeeAllPrintingsLabel))]
    public partial int OtherPrintingsTotalCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowOtherPrintingsSection))]
    public partial bool IsOtherPrintingsLoading { get; set; }

    public bool ShowOtherPrintingsSection => IsOtherPrintingsLoading || OtherPrintingsTotalCount > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDeckClaims))]
    public partial List<CardDetailDeckClaimRow> DeckClaims { get; set; } = [];

    public bool HasDeckClaims => DeckClaims.Count > 0;

    public bool ShowSeeAllPrintings => OtherPrintingDisplay.ShouldOfferSeeAll(OtherPrintingsTotalCount);

    public string SeeAllPrintingsLabel => $"See all ({OtherPrintingsTotalCount})";

    [ObservableProperty]
    public partial bool IsArtistVisible { get; set; }

    [ObservableProperty]
    public partial bool IsFlavorVisible { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPurchaseLinks))]
    public partial List<PurchaseLink> PurchaseLinks { get; set; } = [];

    [ObservableProperty]
    public partial List<LegalityItem> Legalities { get; set; } = [];

    /// <summary>Union of <see cref="Card.Keywords"/> across all loaded faces, with glossary text where available.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasKeywordHelp))]
    public partial List<KeywordHelpRow> KeywordHelpRows { get; set; } = [];

    public bool HasKeywordHelp => KeywordHelpRows.Count > 0;

    public ICommand OpenLinkCommand => new Command<string>(url =>
        SafeAsync.Run(async () =>
        {
            if (!string.IsNullOrEmpty(url) && Uri.TryCreate(url, UriKind.Absolute, out var uri))
                await Launcher.OpenAsync(uri);
        }, "CardDetail.OpenLink"));

    public bool HasRulings => _rulingsLoaded && Card?.Rulings != null && Card.Rulings.Count > 0;

    public bool HasPurchaseLinks => PurchaseLinks.Count > 0;

    public bool HasMultipleFaces => Faces.Length > 1;

    public bool ShowGalleryNavigation => _galleryContext.HasContext;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowDeckSynergyHint))]
    public partial string DeckSynergyHintLine { get; set; } = "";

    public bool ShowDeckSynergyHint => !string.IsNullOrEmpty(DeckSynergyHintLine);

    public Card CurrentFace => Faces.Length > 0 && CurrentFaceIndex >= 0 && CurrentFaceIndex < Faces.Length
        ? Faces[CurrentFaceIndex]
        : Card;

    public event Action<string>? AddedToCollection;

    public CardDetailViewModel(
        ICatalogLifecycleService catalog,
        ICardSearchService cardSearch,
        ICollectionService collection,
        IDeckRepository decks,
        IPriceService prices,
        ImageDownloadService images,
        CardGalleryContext galleryContext,
        DeckSynergyNavigationContext deckSynergyNavigationContext,
        ICardImageSaveService cardImageSave,
        IToastService toast,
        IOtherPrintingsOpener otherPrintingsOpener)
    {
        _catalog = catalog;
        _cardSearch = cardSearch;
        _collection = collection;
        _decks = decks;
        _prices = prices;
        _images = images;
        _galleryContext = galleryContext;
        _deckSynergyNavigationContext = deckSynergyNavigationContext;
        _cardImageSave = cardImageSave;
        _toast = toast;
        _otherPrintingsOpener = otherPrintingsOpener;
        _prices.OnPricesUpdated += HandlePricesUpdated;
    }

    private void HandlePricesUpdated()
    {
        SafeAsync.Run(async () =>
        {
            if (Card != null && !string.IsNullOrEmpty(Card.Uuid))
            {
                await LoadPriceAsync();
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    OnPropertyChanged(nameof(CurrentFace));
                    UpdateCardDetails();
                });
            }
        }, "CardDetail.HandlePricesUpdated");
    }

    /// <summary>
    /// Releases event subscriptions and native image memory. Named Cleanup so the DI container
    /// does not treat this transient VM as <see cref="IDisposable"/> and keep every card-detail
    /// instance alive until the app exits.
    /// </summary>
    public void Cleanup()
    {
        Interlocked.Increment(ref _loadGeneration);
        Interlocked.Increment(ref _imageLoadGeneration);
        _prices.OnPricesUpdated -= HandlePricesUpdated;
        CardImage = null;
    }

    public async Task<int> GetCollectionQuantityAsync()
    {
        try
        {
            return await _collection.GetQuantityAsync(Card.Uuid);
        }
        catch
        {
            return 0;
        }
    }

    public async Task LoadCardAsync(string uuid)
    {
        if (!await _catalog.EnsureInitializedAsync()) return;

        var generation = Interlocked.Increment(ref _loadGeneration);
        IsBusy = true;
        var loadSucceeded = false;
        Interlocked.Increment(ref _imageLoadGeneration);

        try
        {
            ResetDeferredDetails();
            CardImage = null;
            CardImageLoadFailed = false;
            DeckClaims = [];

            // Show the card row and faces first. Rulings, printings, and legality cells wait.
            var package = await _cardSearch.GetFullCardPackageAsync(uuid);
            if (!IsLoadCurrent(generation)) return;

            var mainCard = package.FirstOrDefault(card => card.Uuid == uuid)
                ?? (package.Length > 0 ? package[0] : new Card());
            Card = mainCard;

            if (package.Length > 0)
            {
                // MELD CARD FILTER: Only show current card + meld result (not the other piece)
                // This makes meld cards behave like transform cards (front/back only)
                if (package.Length > 2 && mainCard.Layout == CardLayout.Meld)
                {
                    var filtered = new List<Card>();
                    // Add current piece
                    var current = package.FirstOrDefault(f => f.Uuid == uuid);
                    if (current != null) filtered.Add(current);
                    // Add meld result (side 'b')
                    var result = package.FirstOrDefault(f => f.Side == 'b');
                    if (result != null) filtered.Add(result);

                    package = [.. filtered];
                }

                // FILTER: Remove logic-only faces that don't have separate physical images
                // e.g. Adventure and Split cards. But KEEP tokens!
                // Tokens usually have layout == Token or their ScryfallId differs.
                // We keep a face if it's the main face, OR if its ScryfallId is different, OR if it's explicitly a Token, OR if it's a double-faced layout (Transform, MDFC).
                var filteredFaces = package.Where(face =>
                    face.Uuid == uuid ||
                    face.Layout.IsDoubleFaced() ||
                    face.Layout == CardLayout.Token ||
                    face.ScryfallId != mainCard.ScryfallId
                ).ToArray();

                // Show primary face first, then others
                Faces = filteredFaces;
                CurrentFaceIndex = 0;
                for (int i = 0; i < filteredFaces.Length; i++)
                {
                    if (filteredFaces[i].Uuid == uuid) { CurrentFaceIndex = i; break; }
                }
            }
            else
            {
                Faces = [Card];
                CurrentFaceIndex = 0;
            }
            // Faces setter already notifies CurrentFace via NotifyPropertyChangedFor

            UpdateCardDetails();
            UpdateGalleryState();
            loadSucceeded = !string.IsNullOrEmpty(mainCard.Uuid);
        }
        catch (Exception ex)
        {
            Logger.LogStuff($"Card detail load error: {ex.Message}", LogLevel.Error);
        }
        finally
        {
            if (IsLoadCurrent(generation))
                IsBusy = false;
        }

        if (!loadSucceeded || !IsLoadCurrent(generation))
            return;

        _ = LoadPresentationAsync(generation, uuid);
        _ = LoadRulingsAsync(generation, uuid);
        _ = LoadOtherPrintingsAsync(generation, uuid);
        _ = LoadDeckClaimsAsync(generation, uuid);
    }

    private bool IsLoadCurrent(int generation) => generation == Volatile.Read(ref _loadGeneration);

    private void ResetDeferredDetails()
    {
        _rulingsLoaded = false;
        OnPropertyChanged(nameof(HasRulings));
        Legalities = [];
        _legalitiesUuid = null;
        PurchaseLinks = [];
        KeywordHelpRows = [];
        OtherPrintings = [];
        OtherPrintingsTotalCount = 0;
        IsOtherPrintingsLoading = false;
        _allOtherPrintings = [];
        _otherPrintingsStripRevealed = false;
        PriceDisplay = "";
        IsPriceVisible = false;
        IsInCollection = false;
        CombinedText = "";
        IsTextVisible = false;
        DeckClaims = [];
    }

    /// <summary>Image, collection badge, and price can arrive after the card text is already on screen.</summary>
    private async Task LoadPresentationAsync(int generation, string uuid)
    {
        try
        {
            var imageTask = LoadCardImageAsync();
            var collectionTask = _collection.IsInCollectionAsync(uuid);
            var priceTask = LoadPriceAsync();
            await Task.WhenAll(imageTask, collectionTask, priceTask);
            if (!IsLoadCurrent(generation)) return;

            IsInCollection = await collectionTask;
        }
        catch (Exception ex)
        {
            Logger.LogStuff($"Card detail presentation load error: {ex.Message}", LogLevel.Warning);
        }
    }

    private async Task LoadRulingsAsync(int generation, string uuid)
    {
        try
        {
            var rulings = await _cardSearch.GetCardRulingsAsync(uuid);
            if (!IsLoadCurrent(generation)) return;

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                if (!IsLoadCurrent(generation)) return;
                Card.Rulings = [.. rulings];
                _rulingsLoaded = true;
                OnPropertyChanged(nameof(HasRulings));
                OnPropertyChanged(nameof(Card));
            });
        }
        catch (Exception ex)
        {
            Logger.LogStuff($"Card rulings load failed: {ex.Message}", LogLevel.Warning);
        }
    }

    /// <summary>Builds the format list the first time the legality section is opened.</summary>
    public void EnsureLegalitiesLoaded()
    {
        if (string.IsNullOrEmpty(Card.Uuid))
            return;
        if (Legalities.Count > 0 && _legalitiesUuid == Card.Uuid)
            return;

        Legalities = GetLegalityList();
        _legalitiesUuid = Card.Uuid;
    }

    /// <summary>Creates the printing thumbnails the first time that strip is on screen.</summary>
    public void RevealOtherPrintingsStrip()
    {
        if (_otherPrintingsStripRevealed)
            return;

        _otherPrintingsStripRevealed = true;
        if (_allOtherPrintings.Count > 0)
            OtherPrintings = OtherPrintingDisplay.BuildStrip(_allOtherPrintings);
    }

    /// <summary>Reloads which decks claim the printing currently on screen.</summary>
    public Task RefreshDeckClaimsAsync()
    {
        var uuid = Card?.Uuid;
        if (string.IsNullOrEmpty(uuid))
            return Task.CompletedTask;
        return LoadDeckClaimsAsync(Volatile.Read(ref _loadGeneration), uuid);
    }

    private async Task LoadDeckClaimsAsync(int generation, string uuid)
    {
        try
        {
            var claims = await _decks.GetDecksClaimingCardAsync(uuid);
            if (!IsLoadCurrent(generation) || !string.Equals(Card.Uuid, uuid, StringComparison.Ordinal))
                return;

            var rows = claims
                .Select(c => new CardDetailDeckClaimRow(c.DeckId, c.DeckName, c.Quantity))
                .ToList();

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                if (!IsLoadCurrent(generation) || !string.Equals(Card.Uuid, uuid, StringComparison.Ordinal))
                    return;
                DeckClaims = rows;
            });
        }
        catch (Exception ex)
        {
            Logger.LogStuff($"Deck claims load failed: {ex.Message}", LogLevel.Warning);
            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                if (IsLoadCurrent(generation) && string.Equals(Card.Uuid, uuid, StringComparison.Ordinal))
                    DeckClaims = [];
            });
        }
    }

    [RelayCommand]
    private async Task OpenClaimingDeck(CardDetailDeckClaimRow? row)
    {
        if (row is null || row.DeckId <= 0)
            return;

        await ShellDeckDetailNavigation.GoToAsync(row.DeckId);
    }

    private void UpdateCardDetails()
    {
        if (CurrentFace == null)
        {
            DeckSynergyHintLine = "";
            return;
        }

        // Rarity color
        RarityColor = CurrentFace.Rarity switch
        {
            CardRarity.Common => Palette.RarityCommon,
            CardRarity.Uncommon => Palette.RarityUncommon,
            CardRarity.Rare => Palette.RarityRare,
            CardRarity.Mythic => Palette.RarityMythic,
            _ => Palette.TextSecondary
        };

        // Text
        CombinedText = GetCombinedText();
        IsTextVisible = !string.IsNullOrEmpty(CombinedText);

        // P/T
        var pt = CurrentFace.GetPowerToughness();
        if (!string.IsNullOrEmpty(pt))
        {
            PtText = pt;
            IsPtVisible = true;
        }
        else if (!string.IsNullOrEmpty(CurrentFace.Loyalty))
        {
            PtText = $"Loyalty: {CurrentFace.Loyalty}";
            IsPtVisible = true;
        }
        else if (!string.IsNullOrEmpty(CurrentFace.Defense))
        {
            PtText = $"Defense: {CurrentFace.Defense}";
            IsPtVisible = true;
        }
        else
        {
            PtText = "";
            IsPtVisible = false;
        }

        // Set Info
        SetInfoText = CurrentFace.GetSetAndNumber() + "\n" + CurrentFace.SetName;
        IsSetSymbolVisible = !string.IsNullOrEmpty(CurrentFace.SetCode) && SetSvgCache.GetSymbol(CurrentFace.SetCode) != null;

        // Flavor
        IsFlavorVisible = !string.IsNullOrEmpty(CurrentFace.FlavorText);

        // Artist
        IsArtistVisible = !string.IsNullOrEmpty(CurrentFace.Artist);

        // Purchase Links
        PurchaseLinks = GetPurchaseLinks();

        // Keep an already-opened legality list in sync when the face or card changes.
        if (Legalities.Count > 0)
        {
            Legalities = GetLegalityList();
            _legalitiesUuid = Card.Uuid;
        }

        KeywordHelpRows = BuildKeywordHelpRows(Faces);

        DeckSynergyHintLine = _deckSynergyNavigationContext.GetOverlapHint(CurrentFace) ?? "";
    }

    private async Task LoadOtherPrintingsAsync(int generation, string currentUuid)
    {
        var oracleId = Card.ScryfallOracleId;
        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            if (!IsLoadCurrent(generation)) return;
            IsOtherPrintingsLoading = true;
            OtherPrintings = [];
            OtherPrintingsTotalCount = 0;
            _allOtherPrintings = [];
        });

        if (!IsLoadCurrent(generation))
            return;

        if (string.IsNullOrWhiteSpace(oracleId))
        {
            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                if (IsLoadCurrent(generation))
                    IsOtherPrintingsLoading = false;
            });
            return;
        }

        try
        {
            var rows = await _cardSearch.GetOtherPrintingsAsync(oracleId, currentUuid);
            if (!IsLoadCurrent(generation)) return;

            var all = rows.Count > 0 ? rows.ToList() : [];
            var strip = OtherPrintingDisplay.BuildStrip(all);

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                if (!IsLoadCurrent(generation)) return;
                _allOtherPrintings = all;
                OtherPrintingsTotalCount = all.Count;
                OtherPrintings = _otherPrintingsStripRevealed ? strip : [];
                IsOtherPrintingsLoading = false;
            });
        }
        catch (Exception ex)
        {
            Logger.LogStuff($"Other printings load failed: {ex.Message}", LogLevel.Warning);
            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                if (!IsLoadCurrent(generation)) return;
                OtherPrintings = [];
                OtherPrintingsTotalCount = 0;
                _allOtherPrintings = [];
                IsOtherPrintingsLoading = false;
            });
        }
    }

    [RelayCommand]
    private async Task OpenSeeAllPrintings()
    {
        if (_allOtherPrintings.Count == 0)
            return;

        var uuid = await _otherPrintingsOpener.PickAsync(_allOtherPrintings);
        if (!string.IsNullOrEmpty(uuid))
            await LoadCardAsync(uuid);
    }

    [RelayCommand]
    private async Task OpenOtherPrinting(OtherPrintingSummary? printing)
    {
        if (printing is null || string.IsNullOrEmpty(printing.Uuid))
            return;

        await LoadCardAsync(printing.Uuid);
    }

    private static List<KeywordHelpRow> BuildKeywordHelpRows(Card[] faces)
    {
        if (faces.Length == 0)
            return [];

        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var face in faces)
        {
            foreach (var k in face.GetKeywordsArray())
            {
                if (!string.IsNullOrWhiteSpace(k))
                    set.Add(k.Trim());
            }
        }

        if (set.Count == 0)
            return [];

        const string fallback =
            "No glossary entry — see reminder text on the card or the Comprehensive Rules.";

        return set
            .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
            .Select(k => new KeywordHelpRow(k, KeywordAbilityGlossary.TryGetSummary(k) ?? fallback))
            .ToList();
    }

    private void UpdateGalleryState()
    {
        CardPosition = _galleryContext.GetPositionText();
        OnPropertyChanged(nameof(ShowGalleryNavigation));
        OnPropertyChanged(nameof(HasPreviousCard));
        OnPropertyChanged(nameof(HasNextCard));
    }

    public bool HasPreviousCard => _galleryContext.GetPreviousUuid() != null;

    public bool HasNextCard => _galleryContext.GetNextUuid() != null;

    /// <param name="awaitRemoteDownload">When true (e.g. mid flip animation), wait for the CDN callback so the new face art is ready.</param>
    private async Task LoadCardImageAsync(bool awaitRemoteDownload = false)
    {
        var currentFace = CurrentFace;
        if (string.IsNullOrEmpty(currentFace.ScryfallId))
        {
            CardImageLoadFailed = true;
            return;
        }

        var faceParam = GetCurrentImageFaceParam();
        var expectedId = currentFace.ScryfallId;
        var generation = Interlocked.Increment(ref _imageLoadGeneration);

        var cached = await _images.GetCachedImageAsync(expectedId, MtgConstants.ImageSizeNormal, faceParam);
        if (cached != null)
        {
            if (!IsImageLoadCurrent(generation, expectedId, faceParam))
            {
                cached.Dispose();
                return;
            }

            CardImage = cached;
            CardImageLoadFailed = false;
            return;
        }

        CardImageLoadFailed = false;
        if (!awaitRemoteDownload)
        {
            _images.DownloadImageAsync(expectedId, (image, success) =>
            {
                MainThread.BeginInvokeOnMainThread(() =>
                    ApplyDownloadedImage(generation, expectedId, faceParam, image, success));
            }, MtgConstants.ImageSizeNormal, faceParam);
            return;
        }

        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _images.DownloadImageAsync(expectedId, (image, success) =>
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    ApplyDownloadedImage(generation, expectedId, faceParam, image, success);
                }
                finally
                {
                    tcs.TrySetResult();
                }
            });
        }, MtgConstants.ImageSizeNormal, faceParam);
        await tcs.Task;
    }

    /// <summary>Higher-resolution art for the full-screen zoom view. Caller owns (disposes) the returned image.</summary>
    public async Task<SKImage?> LoadZoomImageAsync()
    {
        var scryfallId = CurrentFace.ScryfallId;
        if (string.IsNullOrEmpty(scryfallId)) return null;

        var faceParam = GetCurrentImageFaceParam();
        var cached = await _images.GetCachedImageAsync(scryfallId, MtgConstants.ImageSizeLarge, faceParam);
        if (cached != null) return cached;

        var tcs = new TaskCompletionSource<SKImage?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _images.DownloadImageAsync(scryfallId, (image, success) =>
        {
            if (!success) image?.Dispose();
            tcs.TrySetResult(success ? image : null);
        }, MtgConstants.ImageSizeLarge, faceParam);

        return await tcs.Task;
    }

    private bool IsImageLoadCurrent(int generation, string expectedId, string expectedFace) =>
        CardImageLoadGuard.IsCurrent(
            generation,
            Volatile.Read(ref _imageLoadGeneration),
            expectedId,
            expectedFace,
            CurrentFace.ScryfallId,
            GetCurrentImageFaceParam());

    private void ApplyDownloadedImage(int generation, string expectedId, string expectedFace, SKImage? image, bool success)
    {
        if (!IsImageLoadCurrent(generation, expectedId, expectedFace))
        {
            image?.Dispose();
            return;
        }

        if (success && image != null)
        {
            CardImage = image;
            CardImageLoadFailed = false;
        }
        else
        {
            image?.Dispose();
            CardImageLoadFailed = true;
        }
    }

    /// <summary>Advances to the next face and loads its image (awaiting download when needed). Used by card-detail flip animation.</summary>
    public async Task AdvanceFaceAndLoadImageAsync()
    {
        if (Faces.Length <= 1) return;
        CurrentFaceIndex = (CurrentFaceIndex + 1) % Faces.Length;
        UpdateCardDetails();
        await LoadCardImageAsync(awaitRemoteDownload: true);
    }

    private async Task LoadPriceAsync()
    {
        if (!PricePreferences.PricesDataEnabled)
        {
            PriceDisplay = "";
            PriceData = CardPriceData.Empty;
            IsPriceVisible = false;
            return;
        }

        var (found, prices) = await _prices.GetCardPricesAsync(Card.Uuid);
        if (!found) { PriceDisplay = ""; PriceData = CardPriceData.Empty; IsPriceVisible = false; return; }

        PriceData = prices;

        var display = PriceDisplayHelper.GetDisplayPrice(prices, preferFoilLabel: true, preferEtchedLabel: true);
        if (!string.IsNullOrEmpty(display))
        {
            PriceDisplay = display;
            IsPriceVisible = true;
        }
        else
        {
            PriceDisplay = "";
            IsPriceVisible = false;
        }
    }

    partial void OnCardImageChanging(SKImage? value)
    {
        if (!ReferenceEquals(CardImage, value))
            CardImage?.Dispose();
    }

    /// <summary>Scryfall CDN face query: <c>front</c> or <c>back</c>.</summary>
    private string GetCurrentImageFaceParam()
    {
        var currentFace = CurrentFace;
        if (string.IsNullOrEmpty(currentFace.ScryfallId)) return "front";

        var faceParam = "front";
        if (currentFace.Side is 'b' or 'c')
        {
            if (Faces.Length > 0 && currentFace.ScryfallId == Faces[0].ScryfallId)
                faceParam = "back";
        }

        return faceParam;
    }

    private static string SanitizeFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "card";
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(name.Trim().Length);
        foreach (var c in name.Trim())
            sb.Append(invalid.Contains(c) ? '_' : c);
        var s = sb.ToString().Trim();
        return string.IsNullOrEmpty(s) ? "card" : s;
    }

    private string BuildPngFileNameForCurrentFace()
    {
        var name = SanitizeFileName(CurrentFace.Name);
        if (name.Length > 80)
            name = name[..80];
        var id = CurrentFace.ScryfallId;
        var id8 = id.Length >= 8 ? id[..8] : id;
        var back = GetCurrentImageFaceParam() == "back" ? "_back" : "";
        return $"{name}_{id8}{back}.png";
    }

    private static string BuildScryfallPageUrl(Card face)
    {
        if (!string.IsNullOrWhiteSpace(face.SetCode) && !string.IsNullOrWhiteSpace(face.Number))
        {
            var set = face.SetCode.Trim().ToLowerInvariant();
            var num = face.Number.Trim();
            return $"https://scryfall.com/card/{Uri.EscapeDataString(set)}/{Uri.EscapeDataString(num)}";
        }

        if (!string.IsNullOrWhiteSpace(face.ScryfallId))
            return $"https://scryfall.com/card/{Uri.EscapeDataString(face.ScryfallId)}";

        return "https://scryfall.com";
    }

    private string BuildShareText()
    {
        var face = CurrentFace;
        var sb = new StringBuilder();
        sb.AppendLine(face.Name);
        if (!string.IsNullOrWhiteSpace(face.ManaCost))
            sb.AppendLine(face.ManaCost);
        sb.AppendLine(face.CardType);
        if (!string.IsNullOrWhiteSpace(face.SetCode) || !string.IsNullOrWhiteSpace(face.Number))
            sb.AppendLine(face.GetSetAndNumber());
        if (!string.IsNullOrWhiteSpace(face.SetName))
            sb.AppendLine(face.SetName);
        sb.AppendLine();
        sb.Append(BuildScryfallPageUrl(face));
        return sb.ToString().TrimEnd();
    }

    [RelayCommand]
    private async Task SaveCardImage()
    {
        var currentFace = CurrentFace;
        if (string.IsNullOrEmpty(currentFace.ScryfallId))
        {
            _toast.Show(UserMessages.SaveCardImageNoId);
            return;
        }

        if (IsBusy) return;
        IsBusy = true;
        StatusIsError = false;
        StatusMessage = UserMessages.StatusClear;
        try
        {
            var faceParam = GetCurrentImageFaceParam();
            var bytes = await _images.DownloadImageBytesDirectAsync(
                currentFace.ScryfallId,
                MtgConstants.ImageSizePng,
                faceParam);

            if (bytes == null || bytes.Length == 0)
            {
                StatusIsError = true;
                StatusMessage = UserMessages.SaveCardImageFailed;
                _toast.Show(UserMessages.SaveCardImageFailed);
                return;
            }

            var fileName = BuildPngFileNameForCurrentFace();
            var (ok, err) = await _cardImageSave.SavePngToGalleryAsync(bytes, fileName);
            if (ok)
            {
                _toast.Show(UserMessages.SaveCardImageSuccess);
            }
            else
            {
                StatusIsError = true;
                StatusMessage = string.IsNullOrEmpty(err) ? UserMessages.SaveCardImageFailed : err;
                _toast.Show(StatusMessage);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ShareCardDetails()
    {
        if (string.IsNullOrEmpty(Card.Uuid)) return;

        try
        {
            await Share.Default.RequestAsync(new ShareTextRequest
            {
                Title = CurrentFace.Name,
                Subject = CurrentFace.Name,
                Text = BuildShareText()
            });
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Logger.LogStuff($"Share card failed: {ex.Message}", LogLevel.Warning);
            _toast.Show(UserMessages.ShareCardFailed);
        }
    }

    [RelayCommand]
    private async Task NavigatePreviousCard()
    {
        var uuid = _galleryContext.GetPreviousUuid();
        if (uuid == null) return;
        _galleryContext.MovePrevious();
        await LoadCardAsync(uuid);
    }

    [RelayCommand]
    private async Task NavigateNextCard()
    {
        var uuid = _galleryContext.GetNextUuid();
        if (uuid == null) return;
        _galleryContext.MoveNext();
        await LoadCardAsync(uuid);
    }

    [RelayCommand]
    private async Task FlipFace()
    {
        await AdvanceFaceAndLoadImageAsync();
    }

    [RelayCommand]
    private async Task AddToCollection(int quantity)
    {
        await _collection.AddCardToCollectionAsync(Card.Uuid, quantity);
        IsInCollection = true;
        AddedToCollection?.Invoke(Card.Uuid);
        _ = LoadOtherPrintingsAsync(Volatile.Read(ref _loadGeneration), Card.Uuid);
    }

    public async Task AddToCollectionWithFinishAsync(int quantity, bool isFoil, bool isEtched)
    {
        await _collection.UpdateCardQuantityAsync(Card.Uuid, quantity, isFoil, isEtched);
        IsInCollection = quantity > 0;
        AddedToCollection?.Invoke(Card.Uuid);
        _ = LoadOtherPrintingsAsync(Volatile.Read(ref _loadGeneration), Card.Uuid);
    }

    [RelayCommand]
    private async Task RemoveFromCollection()
    {
        await _collection.RemoveCardFromCollectionAsync(Card.Uuid);
        IsInCollection = false;
        _ = LoadOtherPrintingsAsync(Volatile.Read(ref _loadGeneration), Card.Uuid);
    }

    public List<PurchaseLink> GetPurchaseLinks()
    {
        var links = new List<PurchaseLink>();
        if (Card == null) return links;

        if (!string.IsNullOrEmpty(Card.Tcgplayer)) links.Add(new PurchaseLink("TCGPlayer", Card.Tcgplayer));
        if (!string.IsNullOrEmpty(Card.TcgplayerEtched)) links.Add(new PurchaseLink("TCGPlayer \u2014 Etched", Card.TcgplayerEtched));
        if (!string.IsNullOrEmpty(Card.Cardmarket)) links.Add(new PurchaseLink("Cardmarket", Card.Cardmarket));
        if (!string.IsNullOrEmpty(Card.CardKingdom)) links.Add(new PurchaseLink("Card Kingdom", Card.CardKingdom));
        if (!string.IsNullOrEmpty(Card.CardKingdomFoil)) links.Add(new PurchaseLink("Card Kingdom \u2014 Foil", Card.CardKingdomFoil));
        if (!string.IsNullOrEmpty(Card.CardKingdomEtched)) links.Add(new PurchaseLink("Card Kingdom \u2014 Etched", Card.CardKingdomEtched));
        return links;
    }

    public List<LegalityItem> GetLegalityList()
    {
        var list = new List<LegalityItem>();
        if (Card == null) return list;

        foreach (DeckFormat fmt in Enum.GetValues<DeckFormat>())
        {
            var status = Card.Legalities[fmt];
            list.Add(new LegalityItem(fmt.ToDisplayName(), status));
        }
        return list;
    }

    public string GetCombinedText()
    {
        if (Faces.Length <= 1)
            return Card.Text;

        var parts = new List<string>();
        foreach (var face in Faces)
        {
            string header = face.Name;
            if (!string.IsNullOrEmpty(face.ManaCost))
                header += $" {face.ManaCost}";
            if (!string.IsNullOrEmpty(face.CardType))
                header += $"\n{face.CardType}";
            string body = face.Text ?? "";
            parts.Add($"{header}\n{body}");
        }

        string separator = Card.Layout switch
        {
            CardLayout.Transform => "\n\u2015\u2015\u2015 \u21C4 Transform \u21C4 \u2015\u2015\u2015\n",
            CardLayout.ModalDfc => "\n\u2015\u2015\u2015 // \u2015\u2015\u2015\n",
            CardLayout.Adventure => "\n\u2015\u2015\u2015 \u2694 Adventure \u2694 \u2015\u2015\u2015\n",
            CardLayout.Split => "\n\u2015\u2015\u2015 // \u2015\u2015\u2015\n",
            _ => "\n\u2015\u2015\u2015\u2015\u2015\u2015\u2015\u2015\n"
        };

        return string.Join(separator, parts);
    }

    /// <summary>When set (e.g. card detail opened as a modal from the deck editor), <see cref="BackCommand"/> uses this instead of Shell navigation.</summary>
    public Func<Task>? BackNavigationAsync { get; set; }

    [RelayCommand]
    private async Task Back()
    {
        if (BackNavigationAsync != null)
            await BackNavigationAsync.Invoke();
        else
            await Shell.Current.GoToAsync("..");
    }
}
