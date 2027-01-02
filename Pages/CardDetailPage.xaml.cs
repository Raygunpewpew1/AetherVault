using AetherVault.Core;
using AetherVault.Services;
using AetherVault.Services.DeckBuilder;
using AetherVault.ViewModels;
using Microsoft.Maui.Controls.Shapes;
using SkiaSharp;
using SkiaSharp.Views.Maui;

namespace AetherVault.Pages;

[QueryProperty(nameof(CardUuid), "uuid")]
public partial class CardDetailPage : ContentPage
{
    private readonly CardDetailViewModel _viewModel;
    private readonly DeckBuilderService _deckService;
    private readonly IServiceProvider _serviceProvider;
    private string _cardUuid = "";
    private string _requestedLoadUuid = "";
    private bool _hasAppeared;
    private bool _isSwipeAnimating;
    private bool _flipAnimating;
    private double _detailScrollY;
    private bool _syncingDetailSections;
    private bool _detailSectionSyncQueued;
    private object? _boundRulingsSource;
    private object? _boundKeywordSource;
    private static readonly CardRuling[] EmptyRulings = [];
    private static readonly KeywordHelpRow[] EmptyKeywordHelp = [];
    private readonly List<LegalityCell> _legalityCells = [];

    public string CardUuid
    {
        get => _cardUuid;
        set
        {
            if (string.Equals(_cardUuid, value, StringComparison.Ordinal))
                return;

            _cardUuid = value;
            // Wait until the page is on screen. Loading in the setter ran the
            // legality/layout work before Shell could show the detail page.
            if (_hasAppeared)
                _ = LoadCard();
        }
    }

    public CardDetailPage(CardDetailViewModel viewModel, DeckBuilderService deckService, IServiceProvider serviceProvider)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _deckService = deckService;
        _serviceProvider = serviceProvider;
        BindingContext = _viewModel;

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        KeywordHelpExpander.PropertyChanged += OnKeywordHelpExpanderPropertyChanged;
        RulingsExpander.PropertyChanged += OnRulingsExpanderPropertyChanged;

        // Wire cross-platform swipe navigation via SwipeGestureContainer wrapper.
        // Left swipe = next card; Right swipe = previous card.
        SwipeContainer.SwipedLeft += () => _ = HandleSwipeAsync(isNext: true);
        SwipeContainer.SwipedRight += () => _ = HandleSwipeAsync(isNext: false);

        SetSvgCache.SymbolsUpdated += OnSetSymbolsUpdated;
        Unloaded += (s, e) =>
        {
            SetSvgCache.SymbolsUpdated -= OnSetSymbolsUpdated;
            KeywordHelpExpander.PropertyChanged -= OnKeywordHelpExpanderPropertyChanged;
            RulingsExpander.PropertyChanged -= OnRulingsExpanderPropertyChanged;
            _viewModel.Cleanup();
        };
        //   _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
    }

    private void OnSetSymbolsUpdated() =>
        MainThread.BeginInvokeOnMainThread(() => SetSymbolView.InvalidateSurface());

    private void OnDetailScrolled(object? sender, ScrolledEventArgs e)
    {
        _detailScrollY = e.ScrollY;
        // The printing strip sits below the art. Build those thumbnails once the user scrolls toward it.
        if (e.ScrollY > 48)
            _viewModel.RevealOtherPrintingsStrip();
    }

    /// <summary>Back button returns to the deck editor via modal pop instead of Shell routes.</summary>
    public void PrepareAsDeckChildModal(Func<Task> dismissModalAsync)
    {
        _viewModel.BackNavigationAsync = dismissModalAsync;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _hasAppeared = true;
        if (!string.IsNullOrEmpty(_cardUuid)
            && !string.Equals(_requestedLoadUuid, _cardUuid, StringComparison.Ordinal))
        {
            _requestedLoadUuid = _cardUuid;
            _ = LoadCard();
        }
    }

    protected override void OnDisappearing()
    {
        _hasAppeared = false;
        _viewModel.BackNavigationAsync = null;
        CancelLongPressTimer();
        ZoomOverlay.IsVisible = false;
        ZoomOverlay.Opacity = 0;
        _zoomImage?.Dispose();
        _zoomImage = null;
        base.OnDisappearing();
    }

    private async Task LoadCard()
    {
        if (string.IsNullOrEmpty(_cardUuid)) return;

        await _viewModel.LoadCardAsync(_cardUuid);

        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            CardFlipHost.RotationY = 0;
            CardFlipHost.Scale = 1;
            RefreshOpenDetailSections();
        });

        if (_viewModel.ShowGalleryNavigation)
            ShowSwipeHintIfNeededAsync();

        if (_viewModel.HasMultipleFaces)
            await PlayFlipAvailableHighlightAsync();
    }

    private const string SwipeHintCountKey = "SwipeHintCount";
    private const int SwipeHintMaxShows = 3;

    private void ShowSwipeHintIfNeededAsync()
    {
        SafeAsync.Run(async () =>
        {
            var shown = Preferences.Default.Get(SwipeHintCountKey, 0);
            if (shown >= SwipeHintMaxShows) return;
            Preferences.Default.Set(SwipeHintCountKey, shown + 1);

            SwipeHintLabel.Opacity = 1;
            await Task.Delay(400);
            if (!_isSwipeAnimating && _viewModel.HasNextCard)
            {
                await CardArtChrome.TranslateToAsync(-28, 0, 220, Easing.CubicOut);
                await CardArtChrome.TranslateToAsync(0, 0, 260, Easing.SpringOut);
            }
            await Task.Delay(2500);
            await SwipeHintLabel.FadeToAsync(0, 600);
        }, "CardDetail.SwipeHint");
    }

    private void OnPreviousCardTapped(object? sender, TappedEventArgs e) =>
        _ = HandleSwipeAsync(isNext: false);

    private void OnNextCardTapped(object? sender, TappedEventArgs e) =>
        _ = HandleSwipeAsync(isNext: true);

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CardDetailViewModel.CardImage))
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                CardImageView.InvalidateSurface();
            });
        }
        else if (e.PropertyName == nameof(CardDetailViewModel.CurrentFace))
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (_viewModel.IsSetSymbolVisible)
                    SetSymbolView.InvalidateSurface();
                CardImageView.InvalidateSurface();
            });
        }
        else if (e.PropertyName == nameof(CardDetailViewModel.KeywordHelpRows)
                 || e.PropertyName == nameof(CardDetailViewModel.HasKeywordHelp))
        {
            QueueDetailSectionSync();
        }
        else if (e.PropertyName == nameof(CardDetailViewModel.Card))
        {
            // Gallery swipes load the next card on the view model, not through LoadCard().
            QueueDetailSectionSync();
        }
        else if (e.PropertyName == nameof(CardDetailViewModel.HasRulings))
        {
            QueueDetailSectionSync();
        }
        else if (e.PropertyName == nameof(CardDetailViewModel.Legalities))
        {
            SyncLegalities();
        }
        else if (e.PropertyName == nameof(CardDetailViewModel.PurchaseLinks))
        {
            SyncPurchaseLinks();
        }
    }

    private void OnKeywordHelpExpanderPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UraniumUI.Controls.ExpanderView.IsExpanded))
            QueueDetailSectionSync();
    }

    private void OnRulingsExpanderPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UraniumUI.Controls.ExpanderView.IsExpanded))
            QueueDetailSectionSync();
    }

    /// <summary>Queue section binding until the current layout pass has finished.</summary>
    private void QueueDetailSectionSync()
    {
        if (_detailSectionSyncQueued)
            return;

        _detailSectionSyncQueued = true;
        Dispatcher.Dispatch(() =>
        {
            _detailSectionSyncQueued = false;
            RefreshOpenDetailSections();
        });
    }

    /// <summary>Rebuild any section the user already opened, including after a swipe to the next card.</summary>
    private void RefreshOpenDetailSections()
    {
        if (_syncingDetailSections)
        {
            QueueDetailSectionSync();
            return;
        }

        _syncingDetailSections = true;
        try
        {
            SyncLegalities();
            SyncPurchaseLinks();
            SyncRulingsItems();
            SyncKeywordHelpItems();
            if (_detailScrollY > 48)
                _viewModel.RevealOtherPrintingsStrip();
        }
        finally
        {
            _syncingDetailSections = false;
        }
    }

    /// <summary>
    /// Keyword reminder rows use CardTextView so mana/tap symbols render as icons.
    /// BindableLayout creates every row up front, so keep the list empty until the
    /// expander is opened. Collapsed Labels were cheap; collapsed CardTextViews are not.
    /// </summary>
    private void SyncKeywordHelpItems()
    {
        object source = KeywordHelpExpander.IsExpanded && _viewModel.HasKeywordHelp
            ? _viewModel.KeywordHelpRows
            : EmptyKeywordHelp;
        SetBoundItems(KeywordHelpItems, source, ref _boundKeywordSource);
    }

    /// <summary>
    /// Rulings use the same CardTextView rows as keyword help. Keep them unbuilt until opened.
    /// </summary>
    private void SyncRulingsItems()
    {
        object source = RulingsExpander.IsExpanded && _viewModel.HasRulings
            ? _viewModel.Card.Rulings
            : EmptyRulings;
        SetBoundItems(RulingsItems, source, ref _boundRulingsSource);
    }

    /// <summary>
    /// Reuse the 21 format cells. Recreating them through BindableLayout blocked the
    /// detail page from appearing for about 400 ms on every open and swipe.
    /// </summary>
    private void SyncLegalities()
    {
        var items = _viewModel.Legalities;
        EnsureLegalityCells(items.Count);

        var nameColor = ResolveThemeColor("TextPrimary", Palette.TextPrimary);
        for (int i = 0; i < _legalityCells.Count; i++)
        {
            var cell = _legalityCells[i];
            if (i >= items.Count)
            {
                cell.Root.IsVisible = false;
                continue;
            }

            var item = items[i];
            var statusColor = LegalityStatusColor(item.Status);
            cell.Root.IsVisible = true;
            cell.Format.Text = item.Format;
            cell.Format.TextColor = nameColor;
            cell.Status.Text = item.StatusText;
            cell.Status.TextColor = statusColor;
            cell.Dot.Color = statusColor;
        }
    }

    private void EnsureLegalityCells(int count)
    {
        while (_legalityCells.Count < count)
        {
            int index = _legalityCells.Count;
            var cell = CreateLegalityCell();
            Grid.SetColumn(cell.Root, index % 2);
            Grid.SetRow(cell.Root, index / 2);
            if (LegalityGrid.RowDefinitions.Count <= index / 2)
                LegalityGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            LegalityGrid.Add(cell.Root);
            _legalityCells.Add(cell);
        }
    }

    private static LegalityCell CreateLegalityCell()
    {
        var dot = new BoxView
        {
            WidthRequest = 8,
            HeightRequest = 8,
            CornerRadius = 4,
            VerticalOptions = LayoutOptions.Center
        };
        var format = new Label
        {
            FontSize = 14,
            LineBreakMode = LineBreakMode.WordWrap,
            VerticalOptions = LayoutOptions.Center
        };
        var status = new Label { FontSize = 11 };

        var root = new Grid
        {
            RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto)],
            ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star)],
            ColumnSpacing = 8,
            Padding = new Thickness(0, 6, 8, 6)
        };
        root.Add(dot, 0, 0);
        root.Add(format, 1, 0);
        root.Add(status, 1, 1);
        return new LegalityCell(root, dot, format, status);
    }

    private static Color LegalityStatusColor(LegalityStatus status) => status switch
    {
        LegalityStatus.Legal => Palette.LegalGreen,
        LegalityStatus.Banned => Palette.BannedRed,
        LegalityStatus.Restricted => Palette.RestrictedYellow,
        _ => Palette.TextSecondary
    };

    private static Color ResolveThemeColor(string key, Color fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color)
            return color;
        return fallback;
    }

    private readonly record struct LegalityCell(Grid Root, BoxView Dot, Label Format, Label Status);

    private readonly List<Border> _purchaseChips = [];

    /// <summary>Reuse buy-link chips. BindableLayout spent about 60 ms inflating four chips on each open.</summary>
    private void SyncPurchaseLinks()
    {
        var links = _viewModel.PurchaseLinks;
        while (_purchaseChips.Count < links.Count)
        {
            var chip = CreatePurchaseChip();
            PurchaseLinksHost.Add(chip);
            _purchaseChips.Add(chip);
        }

        var labelColor = ResolveThemeColor("Primary", Palette.Accent);
        for (int i = 0; i < _purchaseChips.Count; i++)
        {
            var chip = _purchaseChips[i];
            if (i >= links.Count)
            {
                chip.IsVisible = false;
                continue;
            }

            chip.IsVisible = true;
            if (chip.Content is Label label)
                label.Text = links[i].Label;
            chip.GestureRecognizers.Clear();
            var url = links[i].Url;
            chip.GestureRecognizers.Add(new TapGestureRecognizer
            {
                Command = _viewModel.OpenLinkCommand,
                CommandParameter = url
            });
        }
    }

    private Border CreatePurchaseChip()
    {
        var label = new Label
        {
            FontSize = 14,
            TextColor = ResolveThemeColor("Primary", Palette.Accent)
        };
        return new Border
        {
            Stroke = ResolveThemeColor("FilterHairline", Palette.TextSecondary),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 18 },
            BackgroundColor = ResolveThemeColor("CardBackground", Palette.TextSecondary),
            Padding = new Thickness(16, 10),
            Content = label
        };
    }

    private static void SetBoundItems(BindableObject layout, object source, ref object? boundSource)
    {
        if (ReferenceEquals(boundSource, source))
            return;

        boundSource = source;
        BindableLayout.SetItemsSource(layout, (System.Collections.IEnumerable)source);
    }

    private void OnCardImagePaint(object? sender, SKPaintSurfaceEventArgs e)
    {
        var canvas = e.Surface.Canvas;
        canvas.Clear(new SKColor(30, 30, 30));

        var image = _viewModel.CardImage;
        if (image == null) return;

        var info = e.Info;
        float scale = Math.Min((float)info.Width / image.Width, (float)info.Height / image.Height);
        float x = (info.Width - image.Width * scale) / 2f;
        float y = (info.Height - image.Height * scale) / 2f;

        var destRect = new SKRect(x, y, x + image.Width * scale, y + image.Height * scale);
        using var paint = new SKPaint { IsAntialias = true };
        var sampling = new SKSamplingOptions(SKCubicResampler.Mitchell);
        canvas.DrawImage(image, destRect, sampling, paint);
    }

    private void OnSetSymbolPaint(object? sender, SKPaintSurfaceEventArgs e)
    {
        var canvas = e.Surface.Canvas;
        canvas.Clear(); // Transparent

        var setCode = _viewModel.CurrentFace?.SetCode;

        if (string.IsNullOrEmpty(setCode)) return;

        var rarityColor = _viewModel.RarityColor.ToSKColor();

        SetSvgCache.DrawSymbol(canvas, setCode, e.Info.Rect, rarityColor);
    }

    private void OnChooseLegalityFormatsClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnChooseLegalityFormatsClickedAsync, "CardDetail.ChooseFormats");

    private async Task OnChooseLegalityFormatsClickedAsync()
    {
        var page = _serviceProvider.GetRequiredService<LegalityFormatsPage>();
        await Navigation.PushModalAsync(page);
        var selected = await page.WaitForResultAsync();
        if (selected is null)
            return;

        LegalityDisplayPreferences.SetSelectedFormats(selected);
    }

    private void OnAddClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnAddClickedAsync, "CardDetail.OnAddClicked");

    private async Task OnAddClickedAsync()
    {
        int currentQty = await _viewModel.GetCollectionQuantityAsync();

        var page = _serviceProvider.GetRequiredService<CollectionAddPage>();
        page.CardName = _viewModel.Card.Name;
        page.SetInfo = $"{_viewModel.Card.SetCode} #{_viewModel.Card.Number}";
        page.CurrentQty = currentQty;
        await Navigation.PushModalAsync(page);
        var result = await page.WaitForResultAsync();

        if (result is CollectionAddResult r)
        {
            await _viewModel.AddToCollectionWithFinishAsync(r.NewQuantity, r.IsFoil, r.IsEtched);
            _viewModel.StatusIsError = false;
            _viewModel.StatusMessage = UserMessages.CardAddedToCollection(r.NewQuantity, _viewModel.Card.Name);
        }
    }

    private void OnAddToDeckClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnAddToDeckClickedAsync, "CardDetail.OnAddToDeckClicked");

    private async Task OnAddToDeckClickedAsync()
    {
        var page = _serviceProvider.GetRequiredService<AddToDeckPage>();
        page.CardUuid = _viewModel.Card.Uuid;
        page.CardName = _viewModel.Card.Name;
        await Navigation.PushModalAsync(page);
        var result = await page.WaitForResultAsync();

        if (result != null)
        {
            var validation = await _deckService.AddCardAsync(result.DeckId, _viewModel.Card.Uuid, result.Quantity, result.Section);
            if (validation.IsError)
            {
                _viewModel.StatusIsError = true;
                _viewModel.StatusMessage = validation.Message ?? UserMessages.CouldNotAddCardToDeck();
            }
            else
            {
                _viewModel.StatusIsError = false;
                _viewModel.StatusMessage = UserMessages.CardAddedToDeck(result.Quantity, _viewModel.Card.Name, result.DeckName);
            }
        }
    }

    private void OnRemoveClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnRemoveClickedAsync, "CardDetail.OnRemoveClicked");

    private async Task OnRemoveClickedAsync()
    {
        bool confirm = await DisplayAlertAsync(UserMessages.RemoveTitle, UserMessages.RemoveFromCollectionMessage(_viewModel.Card.Name), "Yes", "No");
        if (confirm)
            _viewModel.RemoveFromCollectionCommand.Execute(null);
    }

    private void OnFlipClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(RunFlipFaceAnimationAsync, "CardDetail.OnFlipClicked");

    private void OnSwipedLeft(object? sender, SwipedEventArgs e)
        => _ = HandleSwipeAsync(isNext: true);

    private void OnSwipedRight(object? sender, SwipedEventArgs e)
        => _ = HandleSwipeAsync(isNext: false);

    private async Task HandleSwipeAsync(bool isNext)
    {
        if (_isSwipeAnimating)
            return;

        _isSwipeAnimating = true;

        try
        {
            // If gallery navigation is not active, just execute the command without animation.
            if (!_viewModel.ShowGalleryNavigation || CardContentRoot is null)
            {
                if (isNext)
                    _viewModel.NavigateNextCardCommand.Execute(null);
                else
                    _viewModel.NavigatePreviousCardCommand.Execute(null);

                return;
            }

            var width = DetailScreen.Width;
            if (width <= 0)
                width = Width;

            if (width <= 0)
            {
                if (isNext)
                    _viewModel.NavigateNextCardCommand.Execute(null);
                else
                    _viewModel.NavigatePreviousCardCommand.Execute(null);

                return;
            }

            var direction = isNext ? -1 : 1;
            var travel = Math.Max(48, width * 0.12);
            const uint duration = 140;

            // Slide current card slightly in swipe direction.
            await CardContentRoot.TranslateToAsync(direction * travel, 0, duration, Easing.CubicOut);

            // Trigger navigation while the content is offset.
            if (isNext)
                _viewModel.NavigateNextCardCommand.Execute(null);
            else
                _viewModel.NavigatePreviousCardCommand.Execute(null);

            // Prepare new content just off-screen on the opposite side.
            CardContentRoot.TranslationX = -direction * travel;

            // Slide new card into place.
            await CardContentRoot.TranslateToAsync(0, 0, duration, Easing.CubicIn);
        }
        finally
        {
            _isSwipeAnimating = false;
        }
    }

    private const int LongPressMs = 450;
    private const float LongPressSlopPx = 24f;
    private CancellationTokenSource? _longPressCts;
    private SKPoint _pressStart;
    private bool _longPressFired;

    private void CardImageView_Touch(object? sender, SKTouchEventArgs e)
    {
        e.Handled = true;
        switch (e.ActionType)
        {
            case SKTouchAction.Pressed:
                _pressStart = e.Location;
                _longPressFired = false;
                StartLongPressTimer();
                break;

            case SKTouchAction.Moved:
                if (SKPoint.Distance(_pressStart, e.Location) > LongPressSlopPx)
                    CancelLongPressTimer();
                break;

            case SKTouchAction.Released:
                CancelLongPressTimer();
                if (!_longPressFired && _viewModel.HasMultipleFaces && !_flipAnimating)
                    SafeAsync.Run(RunFlipFaceAnimationAsync, "CardDetail.CardImageTouch");
                break;

            case SKTouchAction.Cancelled:
                CancelLongPressTimer();
                break;
        }
    }

    private void StartLongPressTimer()
    {
        CancelLongPressTimer();
        var cts = new CancellationTokenSource();
        _longPressCts = cts;
        SafeAsync.Run(async () =>
        {
            try { await Task.Delay(LongPressMs, cts.Token); }
            catch (OperationCanceledException) { return; }

            _longPressFired = true;
            await MainThread.InvokeOnMainThreadAsync(OpenZoomAsync);
        }, "CardDetail.LongPress");
    }

    private void CancelLongPressTimer()
    {
        _longPressCts?.Cancel();
        _longPressCts?.Dispose();
        _longPressCts = null;
    }

    #region Zoom overlay

    private SKImage? _zoomImage;
    private float _zoomScale = 1f;
    private SKPoint _zoomOffset;
    private readonly Dictionary<long, SKPoint> _zoomTouches = [];
    private SKPoint _zoomTapStart;
    private bool _zoomTapMoved;
    private float _pinchStartDistance;
    private float _pinchStartScale;

    private async Task OpenZoomAsync()
    {
        if (ZoomOverlay.IsVisible || _viewModel.CardImage == null) return;

        try { HapticFeedback.Default.Perform(HapticFeedbackType.LongPress); } catch { }

        ResetZoomTransform();
        ZoomOverlay.IsVisible = true;
        ZoomCanvas.InvalidateSurface();
        _ = ZoomOverlay.FadeToAsync(1, 160, Easing.CubicOut);

        ZoomLoadingIndicator.IsVisible = ZoomLoadingIndicator.IsRunning = true;
        try
        {
            var large = await _viewModel.LoadZoomImageAsync();
            if (large == null) return;
            if (!ZoomOverlay.IsVisible)
            {
                large.Dispose();
                return;
            }

            _zoomImage?.Dispose();
            _zoomImage = large;
            ZoomCanvas.InvalidateSurface();
        }
        finally
        {
            ZoomLoadingIndicator.IsVisible = ZoomLoadingIndicator.IsRunning = false;
        }
    }

    private async Task CloseZoomAsync()
    {
        if (!ZoomOverlay.IsVisible) return;
        await ZoomOverlay.FadeToAsync(0, 140, Easing.CubicIn);
        ZoomOverlay.IsVisible = false;
        _zoomImage?.Dispose();
        _zoomImage = null;
        _zoomTouches.Clear();
    }

    protected override bool OnBackButtonPressed()
    {
        if (ZoomOverlay.IsVisible)
        {
            SafeAsync.Run(CloseZoomAsync, "CardDetail.ZoomBack");
            return true;
        }
        return base.OnBackButtonPressed();
    }

    private void ResetZoomTransform()
    {
        _zoomScale = 1f;
        _zoomOffset = SKPoint.Empty;
    }

    private void OnZoomCanvasPaint(object? sender, SKPaintSurfaceEventArgs e)
    {
        var canvas = e.Surface.Canvas;
        canvas.Clear(SKColors.Transparent);

        var image = _zoomImage ?? _viewModel.CardImage;
        var info = e.Info;
        if (image == null || info.Width <= 0 || info.Height <= 0) return;

        float fit = Math.Min((float)info.Width / image.Width, (float)info.Height / image.Height);
        float w = image.Width * fit * _zoomScale;
        float h = image.Height * fit * _zoomScale;
        float x = (info.Width - w) / 2f + _zoomOffset.X;
        float y = (info.Height - h) / 2f + _zoomOffset.Y;
        var dest = new SKRect(x, y, x + w, y + h);

        float radius = 0.045f * w;
        canvas.Save();
        canvas.ClipRoundRect(new SKRoundRect(dest, radius), antialias: true);
        using var paint = new SKPaint { IsAntialias = true };
        canvas.DrawImage(image, dest, new SKSamplingOptions(SKCubicResampler.Mitchell), paint);
        canvas.Restore();
    }

    private void OnZoomCanvasTouch(object? sender, SKTouchEventArgs e)
    {
        e.Handled = true;
        switch (e.ActionType)
        {
            case SKTouchAction.Pressed:
                _zoomTouches[e.Id] = e.Location;
                if (_zoomTouches.Count == 1)
                {
                    _zoomTapStart = e.Location;
                    _zoomTapMoved = false;
                }
                else if (_zoomTouches.Count == 2)
                {
                    _zoomTapMoved = true;
                    var pts = _zoomTouches.Values.ToArray();
                    _pinchStartDistance = Math.Max(1f, SKPoint.Distance(pts[0], pts[1]));
                    _pinchStartScale = _zoomScale;
                }
                break;

            case SKTouchAction.Moved:
                if (!_zoomTouches.TryGetValue(e.Id, out var previous)) break;
                _zoomTouches[e.Id] = e.Location;

                if (_zoomTouches.Count >= 2)
                {
                    var pts = _zoomTouches.Values.ToArray();
                    var distance = SKPoint.Distance(pts[0], pts[1]);
                    _zoomScale = Math.Clamp(_pinchStartScale * distance / _pinchStartDistance, 1f, 4f);
                    if (_zoomScale <= 1.01f) _zoomOffset = SKPoint.Empty;
                }
                else
                {
                    if (SKPoint.Distance(_zoomTapStart, e.Location) > LongPressSlopPx)
                        _zoomTapMoved = true;
                    if (_zoomScale > 1f)
                        _zoomOffset += e.Location - previous;
                }
                ZoomCanvas.InvalidateSurface();
                break;

            case SKTouchAction.Released:
            case SKTouchAction.Cancelled:
                _zoomTouches.Remove(e.Id);
                if (_zoomTouches.Count == 0 && !_zoomTapMoved && e.ActionType == SKTouchAction.Released)
                    SafeAsync.Run(CloseZoomAsync, "CardDetail.ZoomClose");
                break;
        }
    }

    #endregion

    private static SolidColorBrush ResolveAccentBrush()
    {
        if (Application.Current?.Resources.TryGetValue("Accent", out var o) == true && o is Color c)
            return new SolidColorBrush(c);
        return new SolidColorBrush(Palette.Accent);
    }

    private async Task PlayFlipAvailableHighlightAsync()
    {
        if (!_viewModel.HasMultipleFaces) return;

        await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            if (!IsLoaded) return;

            var accent = ResolveAccentBrush();
            var savedStroke = CardArtChrome.Stroke;
            var savedThick = CardArtChrome.StrokeThickness;

            CardArtChrome.Stroke = accent;
            CardArtChrome.StrokeThickness = 3;

            await CardFlipHost.ScaleToAsync(1.04, 110);
            await CardFlipHost.ScaleToAsync(1, 220, Easing.SpringOut);

            CardArtChrome.Stroke = savedStroke;
            CardArtChrome.StrokeThickness = savedThick;
        });
    }

    private static Task AnimateRotationYAsync(VisualElement view, double from, double to, uint durationMs, Easing easing)
    {
        view.AbortAnimation("CardDetailFlipY");
        view.RotationY = from;
        var tcs = new TaskCompletionSource();
        new Animation(v => view.RotationY = v, from, to).Commit(view, "CardDetailFlipY", 16, durationMs, easing, (_, _) => tcs.TrySetResult());
        return tcs.Task;
    }

    private async Task RunFlipFaceAnimationAsync()
    {
        if (!_viewModel.HasMultipleFaces || _flipAnimating) return;

        _flipAnimating = true;
        try
        {
            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                const uint halfMs = 220;
                await AnimateRotationYAsync(CardFlipHost, CardFlipHost.RotationY, 90, halfMs, Easing.CubicIn);
                await _viewModel.AdvanceFaceAndLoadImageAsync();
                CardImageView.InvalidateSurface();
                await AnimateRotationYAsync(CardFlipHost, 90, 0, halfMs, Easing.CubicOut);
            });
        }
        finally
        {
            _flipAnimating = false;
        }
    }
}
