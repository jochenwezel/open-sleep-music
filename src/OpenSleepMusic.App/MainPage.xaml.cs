using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;
using OpenSleepMusic.Core.Catalog;
using OpenSleepMusic.Core.Downloads;
using OpenSleepMusic.Core.Library;
using OpenSleepMusic.Core.Playback;
using OpenSleepMusic.Core.Privacy;
using OpenSleepMusic.App.Localization;
using OpenSleepMusic.App.Playback;

namespace OpenSleepMusic.App;

public partial class MainPage : ContentPage
{
    private const int MaximumAutomaticFailureSkips = 3;
    private static readonly int[] SleepTimerMinutes = [0, 15, 30, 45, 60, 90];
    private static string[] SleepTimerLabels => SleepTimerMinutes.Select(minutes => minutes == 0 ? AppText.Get("Off") : AppText.Format("MinutesLong", minutes)).ToArray();
    private static string[] RepeatModeLabels => [AppText.Get("Collection"), AppText.Get("Track")];
    private readonly HttpClient _httpClient;
    private readonly ArtworkCache _artworkCache;
    private readonly ArtworkManifestClient _artworkManifest;
    private readonly CollectionArtworkDownloader _artworkDownloader;
    private readonly CatalogUpdateClient _catalogUpdateClient;
    private readonly LocalLibraryScanner _libraryScanner = new();
    private readonly LocalLibraryManager _libraryManager = new();
    private readonly AppStateStore _stateStore = new();
    private readonly SleepTimer _sleepTimer = new();
    private readonly MediaElement Player = new()
    {
        IsVisible = false,
        ShouldAutoPlay = false
    };
#if !ANDROID
    private readonly DesktopBackgroundPlayer _backgroundPlayer = new();
#endif
    private IReadOnlyList<SleepWorld> _catalogWorlds = BuiltInCatalog.SleepWorlds;
    private IReadOnlyList<SleepWorldCard> _worldCards;
    private readonly AudioLibraryStorage _audioStorage = new();
    private string _downloadRoot => _audioStorage.Root;
    private readonly PersistedAppState _initialState;
    private IReadOnlyList<LocalLibraryTrack> _library = [];
    private IReadOnlyList<LocalLibraryTrack> _displayedLibrary = [];
    private readonly PlaybackQueueState _playbackQueue = new();
    private IReadOnlyList<LocalLibraryTrack> _visibleLibrary => _playbackQueue.SelectedTracks;
    private IReadOnlyList<LocalLibraryTrack> _activeLibrary => _playbackQueue.ActiveTracks;
    private SleepWorldCard? _selectedWorldCard;
    private LocalLibraryTrack? _currentTrack;
    private LocalLibraryTrack? _nextTrack;
    private PlaybackRepeatMode _repeatMode;
    private int _sleepTimerMinutes;
    private DateTimeOffset? _sleepTimerEndUtc;
    private DateTimeOffset _lastPlaybackSaveUtc = DateTimeOffset.MinValue;
    private string? _loadedTrackId;
    private double _resumePositionSeconds;
    private double _pendingSeekSeconds;
    private bool _playWhenMediaOpens;
    private bool _shuffleEnabled;
    private bool _isSeeking;
    private bool _shouldContinuePlayback;
    private bool _isTrackTransitioning;
    private bool _restoringControls;
    private bool _didRestorePlayback;
    private int _consecutivePlaybackFailures;
    private string? _responsiveLayoutMode;
    private DateTimeOffset? _statusHideAtUtc;
    private readonly Dictionary<string, CancellationTokenSource> _downloadCancellations = [];
    private bool _downloadInProgress => _downloadCancellations.Count > 0;
    private bool _isOpeningWorld;
#if !ANDROID
    private CancellationTokenSource? _sleepFadeCancellation;
    private readonly ManualPlaybackFade _manualFade = new();
    private Microsoft.Maui.Dispatching.IDispatcherTimer? _manualFadeTimer;
    private bool _manualFadeInPending;
    private double _sleepFadeFactor = 1;
#endif

    public MainPage()
    {
        InitializeComponent();
        StatusLabel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(Label.Text)) return;
            StatusLabel.IsVisible = true;
            _statusHideAtUtc = _downloadInProgress ? null : DateTimeOffset.UtcNow.AddSeconds(7);
        };
        SetPlaybackControlsEnabled(false);
#if !ANDROID
        Player.MediaOpened += OnMediaOpened;
        Player.MediaEnded += OnMediaEnded;
        Player.MediaFailed += OnMediaFailed;
        Player.StateChanged += OnPlayerStateChanged;
        RootGrid.Add(Player);
#if !ANDROID
        RootGrid.Add(_backgroundPlayer.Element);
#endif
#endif
        _httpClient = GitHubContentDelivery.CreateHttpClient(ChildSafety.Control);
        _httpClient.Timeout = TimeSpan.FromMinutes(15);
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(
            "OpenSleepMusic/0.1 (+https://github.com/jochenwezel/open-sleep-music)");
        var downloadLog = new FileDownloadLogSink(Path.Combine(FileSystem.AppDataDirectory, "logs", "downloads.jsonl"));
        _artworkCache = new ArtworkCache(_httpClient, downloadLog);
        _artworkManifest = new ArtworkManifestClient(
            _httpClient,
            new Uri("https://github.com/jochenwezel/open-sleep-music/releases/download/artwork-catalog/artwork-catalog.json"),
            downloadLog);
        _artworkDownloader = new CollectionArtworkDownloader(_artworkManifest, _artworkCache);
        _catalogUpdateClient = new CatalogUpdateClient(
            _httpClient,
            new Uri(BuildChannel.IsPreview
                ? "https://github.com/jochenwezel/open-sleep-music/releases/download/artwork-catalog/media-catalog.preview.json"
                : "https://github.com/jochenwezel/open-sleep-music/releases/download/artwork-catalog/media-catalog.json"),
            downloadLog);
        _worldCards = _catalogWorlds.Select(world => new SleepWorldCard(world)).ToArray();
        WorldsView.ItemsSource = _worldCards;
        ChildSafety.Control.Changed += OnChildSafetyChanged;

        _initialState = _stateStore.Load();
        _shuffleEnabled = _initialState.ShuffleEnabled;
        _repeatMode = _initialState.RepeatMode;
        _sleepTimerMinutes = _initialState.SleepTimerMinutes;
        _restoringControls = true;
        SleepTimerPicker.ItemsSource = SleepTimerLabels;
        SleepTimerPicker.SelectedIndex = Math.Max(0, Array.IndexOf(SleepTimerMinutes, _sleepTimerMinutes));
        RepeatModePicker.ItemsSource = RepeatModeLabels;
        RepeatModePicker.SelectedIndex = _repeatMode == PlaybackRepeatMode.Track ? 1 : 0;
        VolumeSlider.Value = _initialState.Volume;
        AppVolumeBridge.Set(_initialState.Volume);
        AppVolumeBridge.Changed += OnAppVolumeBridgeChanged;
        Player.Volume = _initialState.Volume;
        VolumeLabel.Text = $"{_initialState.Volume:P0}";
        _restoringControls = false;
        RestoreSleepTimer(_initialState);

#if ANDROID
        AndroidPlaybackBridge.StateChanged += OnAndroidPlaybackStateChanged;
        AndroidPlaybackBridge.OpenCurrentRequested += OnAndroidOpenCurrentRequested;
#endif

#if ANDROID
        Dispatcher.StartTimer(TimeSpan.FromSeconds(1), UpdatePlaybackStatus);
#else
        Dispatcher.StartTimer(TimeSpan.FromMilliseconds(100), UpdatePlaybackStatus);
#endif
        SizeChanged += (_, _) => ApplyResponsiveLayout(Width, Height);
        Loaded += async (_, _) =>
        {
            ChildSafety.Control.Changed -= OnChildSafetyChanged;
            ChildSafety.Control.Changed += OnChildSafetyChanged;
            UpdateChildSafety();
            await RefreshCatalogAsync();
            await RefreshLibraryAsync();
#if ANDROID
            await OpenRequestedAndroidPlaybackAsync();
#endif
            var startWorldId = ChildSafety.Startup.TakeAutoStartCollection(ChildSafety.Control,
                _worldCards.Select(card => new ChildCollectionAvailability(card.World.Id, card.HasDownloads,
                    GetPlayableTracks(card.World.Id).Count > 0)));
            if (startWorldId is not null && Navigation.ModalStack.Count == 0
                && ChildSafety.Control.IsLocked && ChildSafety.Control.IsCollectionAllowed(startWorldId))
            {
                var card = _worldCards.First(card => card.World.Id == startWorldId);
                SelectWorld(card);
                if (_currentTrack?.SleepWorld.Id == startWorldId)
                {
                    if (!_shouldContinuePlayback) OnPlayPauseClicked(this, EventArgs.Empty);
                }
                else PlayInitialTrack();
                await Navigation.PushModalAsync(new ImmersivePlayerPage(this, startWorldId, showControls: false));
            }
        };
        Unloaded += (_, _) =>
        {
            ChildSafety.Control.Changed -= OnChildSafetyChanged;
            AppVolumeBridge.Changed -= OnAppVolumeBridgeChanged;
#if ANDROID
            AndroidPlaybackBridge.StateChanged -= OnAndroidPlaybackStateChanged;
            AndroidPlaybackBridge.OpenCurrentRequested -= OnAndroidOpenCurrentRequested;
#endif
        };
        var volumeOverlay = new VolumeOverlayView();
        Grid.SetRowSpan(volumeOverlay, 4);
        RootGrid.Add(volumeOverlay);
        UpdateChildSafety();
    }

    private void OnChildSafetyChanged(object? sender, EventArgs e) => Dispatcher.Dispatch(UpdateChildSafety);

    private void UpdateChildSafety()
    {
        ChildSafetyLabel.IsVisible = ChildSafety.Control.IsEnabled;
        ChildSafetyLabel.Text = AppText.Get(ChildSafety.Control.IsLocked ? "ChildModeActive" : "ParentAreaUnlocked");
        foreach (var card in _worldCards) card.RefreshChildSafety();
        if (ChildSafety.Control.IsLocked)
        {
            foreach (var cancellation in _downloadCancellations.Values.ToArray()) cancellation.Cancel();
            if (_currentTrack is not null && !ChildSafety.Control.IsCollectionAllowed(_currentTrack.SleepWorld.Id))
                StopAndClearPlayback();
        }
        UpdateWorldVisibility();
    }

    private void UpdateWorldVisibility()
    {
        var visible = _worldCards.Where(card => ChildSafety.Control.IsCollectionVisible(card.World.Id, card.HasDownloads)).ToArray();
        WorldsView.ItemsSource = visible;
        ChildCollectionsEmptyLabel.IsVisible = ChildSafety.Control.IsLocked && visible.Length == 0;
        if (_selectedWorldCard is not null && !visible.Contains(_selectedWorldCard))
        {
            _selectedWorldCard.SetSelected(false);
            _selectedWorldCard = null;
            if (visible.FirstOrDefault() is { } first) SelectWorld(first, persist: false);
            else ApplyLibraryFilter();
        }
    }

    private void ApplyResponsiveLayout(double width, double height)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var phoneWidth = width < 720;
        var narrow = phoneWidth && width <= height;
        var compactLandscape = width > height && height < 560;
        var layoutMode = $"{phoneWidth}:{narrow}:{compactLandscape}";
        if (_responsiveLayoutMode == layoutMode)
        {
            return;
        }
        _responsiveLayoutMode = layoutMode;

        RootGrid.Padding = narrow || compactLandscape ? new Thickness(12) : new Thickness(28);
        RootGrid.RowSpacing = narrow || compactLandscape ? 8 : 14;
        HeaderTitle.FontSize = compactLandscape ? 16 : narrow ? 22 : 30;
        HeaderSubtitle.IsVisible = !phoneWidth && !compactLandscape;
        HeaderGrid.HeightRequest = compactLandscape ? 36 : -1;
        MenuButton.WidthRequest = compactLandscape ? 38 : 48;
        MenuButton.HeightRequest = compactLandscape ? 34 : 44;
        MenuButton.FontSize = compactLandscape ? 18 : 22;
        WorldsTitleLabel.IsVisible = !compactLandscape;
        LibraryTitleLabel.IsVisible = !compactLandscape;
        PlayerBorder.Padding = compactLandscape ? new Thickness(8) : new Thickness(12);
        LibraryPanel.IsVisible = false;
        Grid.SetColumnSpan(WorldsPanel, narrow ? 1 : 2);

        if (narrow)
        {
            SetColumns(ContentGrid, GridLength.Star);
            SetRows(ContentGrid, GridLength.Star, GridLength.Star);
            ContentGrid.ColumnSpacing = 0;
            ContentGrid.RowSpacing = 12;
            Grid.SetRow(WorldsPanel, 0);
            Grid.SetColumn(WorldsPanel, 0);
            Grid.SetRow(LibraryPanel, 1);
            Grid.SetColumn(LibraryPanel, 0);
            WorldsItemsLayout.Span = 1;

            SetColumns(PlayerOptionsGrid, GridLength.Star);
            SetRows(PlayerOptionsGrid, GridLength.Auto, GridLength.Auto);
            PlayerOptionsGrid.ColumnSpacing = 0;
            PlayerOptionsGrid.RowSpacing = 4;
            Grid.SetRow(RepeatOptionsPanel, 1);
            Grid.SetColumn(RepeatOptionsPanel, 0);
        }
        else
        {
            SetColumns(ContentGrid, new GridLength(3, GridUnitType.Star), new GridLength(2, GridUnitType.Star));
            SetRows(ContentGrid, GridLength.Star);
            ContentGrid.ColumnSpacing = 18;
            ContentGrid.RowSpacing = 0;
            Grid.SetRow(WorldsPanel, 0);
            Grid.SetColumn(WorldsPanel, 0);
            Grid.SetRow(LibraryPanel, 0);
            Grid.SetColumn(LibraryPanel, 1);
            WorldsItemsLayout.Span = 2;

            SetColumns(PlayerOptionsGrid, GridLength.Star, GridLength.Star);
            SetRows(PlayerOptionsGrid, GridLength.Auto);
            PlayerOptionsGrid.ColumnSpacing = 18;
            PlayerOptionsGrid.RowSpacing = 0;
            Grid.SetRow(RepeatOptionsPanel, 0);
            Grid.SetColumn(RepeatOptionsPanel, 1);
        }

        PlayerOptionsGrid.IsVisible = false;
        VolumePanel.IsVisible = false;
        NextTrackLabel.IsVisible = false;
        SetRows(ContentGrid, GridLength.Star);
        Grid.SetRow(WorldsPanel, 0);
    }

    private static void SetColumns(Grid grid, params GridLength[] widths)
    {
        grid.ColumnDefinitions.Clear();
        foreach (var width in widths)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }
    }

    private static void SetRows(Grid grid, params GridLength[] heights)
    {
        grid.RowDefinitions.Clear();
        foreach (var height in heights)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = height });
        }
    }

    internal void HandleAppDeactivated()
    {
        // Modal navigation can unload the main visual tree; enforce playback
        // restrictions here as well as through the active page's event subscription.
        UpdateChildSafety();
        PersistPlaybackSnapshot(force: true);
    }

    internal async void HandleAppResumed()
    {
        UpdateChildSafety();
        if (ChildSafety.Control.IsLocked && Navigation.ModalStack.Any(page => page switch
            {
                ImmersivePlayerPage player => !ChildSafety.Control.IsCollectionAllowed(player.WorldId),
                CollectionTracksPage tracks => tracks.ContainsCatalogOnlyTracks || !ChildSafety.Control.IsCollectionAllowed(tracks.WorldId),
                TrackDetailsPage details => !details.IsDownloaded || !ChildSafety.Control.IsCollectionAllowed(details.WorldId),
                _ => false
            }))
        {
            while (Navigation.ModalStack.Count > 0) await Navigation.PopModalAsync(false);
        }
#if ANDROID
        ApplyAndroidSnapshot(AndroidPlaybackBridge.Snapshot);
#else
        if (_shouldContinuePlayback
            && _loadedTrackId is not null
            && Player.CurrentState != MediaElementState.Playing)
        {
            Player.Play();
        }
#endif
    }

    private async void OnResearchReferencesClicked(object? sender, EventArgs e)
    {
#if OPEN_SLEEP_MUSIC_PREVIEW
        if (!await ChildSafety.RequireParentAsync(this)) return;
        if (sender is Button { CommandParameter: SleepWorldCard { HasResearchReferences: true } card })
            await Navigation.PushModalAsync(new PreselectionPage(_stateStore, card.World));
#else
        await Task.CompletedTask;
#endif
    }

    private async void OnWorldActionClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: SleepWorldCard card } button)
        {
            return;
        }

        if (!card.IsLibraryChecked)
        {
            await RefreshLibraryAsync();
            return;
        }

        if (card.IsDownloading)
        {
            if (_downloadCancellations.TryGetValue(card.World.Id, out var cancellation)) cancellation.Cancel();
            return;
        }

        if (card.IsPlaying)
        {
            OnPlayPauseClicked(sender, e);
            return;
        }

        SelectWorld(card);
        if (card.IsComplete || ChildSafety.Control.IsLocked && card.HasDownloads)
        {
            if (_visibleLibrary.Count > 0)
            {
                PlayInitialTrack();
                await Navigation.PushModalAsync(new ImmersivePlayerPage(this, card.World.Id));
            }
            return;
        }

        await DownloadWorldAsync(card, isRepair: false);
    }

    private async void OnWorldManageClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: SleepWorldCard card } button)
        {
            return;
        }

        if (card.IsDownloading)
        {
            return;
        }

        SelectWorld(card);
        if (!card.HasDownloads || ChildSafety.Control.IsLocked)
        {
            await OpenCollectionTracksAsync(card);
            return;
        }
        try
        {
            var action = await DisplayActionSheetAsync(
                card.DisplayName,
                AppText.Get("Close"),
                AppText.Pick("Sammlung löschen", "Delete collection"),
                AppText.Pick("Titel anzeigen", "Show tracks"),
                AppText.Pick("Sammlung prüfen und reparieren", "Check and repair collection"));

            if (action == AppText.Pick("Titel anzeigen", "Show tracks"))
            {
                await OpenCollectionTracksAsync(card);
            }
            else if (action == AppText.Pick("Sammlung prüfen und reparieren", "Check and repair collection"))
            {
                await DownloadWorldAsync(card, isRepair: true);
            }
            else if (action == AppText.Pick("Sammlung löschen", "Delete collection"))
            {
                await DeleteWorldAsync(card);
            }
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception);
            StatusLabel.Text = AppText.Pick("Die Sammlungsverwaltung konnte nicht geöffnet werden.", "Collection management could not be opened.");
        }
    }

    private async Task OpenCollectionTracksAsync(SleepWorldCard card)
    {
        if (!ChildSafety.Control.IsCollectionVisible(card.World.Id, card.HasDownloads)) return;
        var tracks = _library.Where(track => track.SleepWorld.Id == card.World.Id).ToArray();
        var page = new CollectionTracksPage(card.World, tracks, _stateStore, track =>
        {
            PlayTrack(track, userInitiated: true);
            return Task.CompletedTask;
        }, _catalogWorlds);
        page.PreferenceChanged += (_, track) => ApplyTrackPreferences(track);
        page.PlaybackFilterChanged += (_, _) => ApplyPlaybackFilter(card.World.Id);
        await Navigation.PushModalAsync(page);
    }

    internal Task OpenImmersiveCollectionTracksAsync(string worldId)
    {
        var card = _worldCards.FirstOrDefault(card => card.World.Id == worldId);
        return card is null ? Task.CompletedTask : OpenCollectionTracksAsync(card);
    }

    private async Task DownloadWorldAsync(SleepWorldCard card, bool isRepair)
    {
        if (!await ChildSafety.RequireParentAsync(this)) return;
        if (_downloadCancellations.ContainsKey(card.World.Id)) return;
        using var cancellation = new CancellationTokenSource();
        _downloadCancellations.Add(card.World.Id, cancellation);
        card.SetDownloadInProgress(true);
        _statusHideAtUtc = null;
        StatusLabel.IsVisible = true;
        DownloadProgress.IsVisible = true;
        DownloadProgress.Progress = 0;
        StatusLabel.Text = isRepair
            ? AppText.Pick($"{card.DisplayName} wird geprüft und repariert …", $"Checking and repairing {card.DisplayName} …")
            : AppText.Pick($"{card.DisplayName} wird vorbereitet …", $"Preparing {card.DisplayName} …");

        var logPath = Path.Combine(FileSystem.AppDataDirectory, "logs", "downloads.jsonl");
        var downloader = new SleepWorldDownloader(_httpClient, new FileDownloadLogSink(logPath));
        var progress = new Progress<DownloadProgress>(value =>
        {
            if (cancellation.IsCancellationRequested || !card.IsDownloading) return;
            DownloadProgress.Progress = value.Total == 0 ? 0 : .8 * value.Completed / value.Total;
            if (value.Completed > 0)
            {
                _ = RefreshLibraryAsync(preserveStatus: true);
            }
            if (!string.IsNullOrWhiteSpace(value.CurrentTitle))
            {
                StatusLabel.Text = isRepair
                    ? AppText.Pick($"Prüfe {value.CurrentTitle} …", $"Checking {value.CurrentTitle} …")
                    : AppText.Pick($"Lade {value.CurrentTitle} …", $"Downloading {value.CurrentTitle} …");
            }
        });

        try
        {
            await _audioStorage.InitializeAsync();
            var result = await downloader.DownloadAsync(BackgroundAudioCatalog.IncludeDownloads(card.World, _catalogWorlds), _downloadRoot, progress, cancellation.Token);
            await RefreshLibraryAsync(preserveStatus: true);
            var localTracks = _library
                .Where(track => track.SleepWorld.Id == card.World.Id)
                .Select(track => track.Track)
                .ToArray();
            var artworkProgress = new Progress<ArtworkDownloadProgress>(value =>
            {
                if (cancellation.IsCancellationRequested || !card.IsDownloading) return;
                DownloadProgress.Progress = value.Total == 0 ? 1 : .8 + (.2 * value.Completed / value.Total);
                if (!string.IsNullOrWhiteSpace(value.CurrentTitle))
                {
                    StatusLabel.Text = AppText.Pick(
                        $"Lade Bild für {value.CurrentTitle} …",
                        $"Downloading artwork for {value.CurrentTitle} …");
                }
            });
            var artwork = await _artworkDownloader.DownloadAsync(
                localTracks,
                Path.Combine(FileSystem.AppDataDirectory, "artwork"),
                artworkProgress,
                cancellation.Token,
                card.World.Id);
            DownloadProgress.Progress = 1;
            StatusLabel.Text = result.AvailableCount == 0
                ? AppText.Pick("Derzeit sind keine Titel verfügbar. Bitte später erneut versuchen.", "No tracks are currently available. Please try again later.")
                : isRepair
                    ? AppText.Pick($"{card.DisplayName}: Prüfung abgeschlossen, {result.AvailableCount} Titel und {artwork.AvailableCount} Titelbilder verfügbar.", $"{card.DisplayName}: check complete, {result.AvailableCount} tracks and {artwork.AvailableCount} track images available.")
                    : AppText.Pick($"{card.DisplayName}: {result.AvailableCount} Titel und {artwork.AvailableCount} Titelbilder sind offline verfügbar.", $"{card.DisplayName}: {result.AvailableCount} tracks and {artwork.AvailableCount} track images are available offline.");
        }
        catch (OperationCanceledException)
        {
            await RefreshLibraryAsync(preserveStatus: true);
            StatusLabel.Text = AppText.Pick("Download angehalten.", "Download stopped.");
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception);
            StatusLabel.Text = AppText.Pick("Der Download wurde unerwartet beendet. Andere Sammlungen können weiter verwendet werden.", "The download ended unexpectedly. Other collections remain available.");
        }
        finally
        {
            _downloadCancellations.Remove(card.World.Id);
            card.SetDownloadInProgress(false);
            _statusHideAtUtc = _downloadInProgress ? null : DateTimeOffset.UtcNow.AddSeconds(7);
        }
    }

    private async Task DeleteWorldAsync(SleepWorldCard card)
    {
        if (!await ChildSafety.RequireParentAsync(this)) return;
        var confirmed = await DisplayAlertAsync(
            AppText.Pick("Sammlung löschen", "Delete collection"),
            AppText.Pick($"Alle heruntergeladenen Dateien aus „{card.DisplayName}“ werden gelöscht. Andere Themensammlungen bleiben erhalten.", $"All downloaded files in “{card.DisplayName}” will be deleted. Other collections remain available."),
            AppText.Pick("Löschen", "Delete"),
            AppText.Get("Close"));
        if (!confirmed || !await ChildSafety.RequireParentAsync(this))
        {
            return;
        }

        try
        {
            await _audioStorage.InitializeAsync();
            if (ChildSafety.Control.IsLocked) return;
            if (_currentTrack?.SleepWorld.Id == card.World.Id)
            {
                StopAndClearPlayback();
            }

            await _libraryManager.DeleteWorldAsync(_downloadRoot, card.World);
            _audioStorage.RememberDeletedWorld(card.World.Id);
            await RefreshLibraryAsync(preserveStatus: true);
            StatusLabel.Text = AppText.Pick($"{card.DisplayName} wurde aus der lokalen Bibliothek gelöscht.", $"{card.DisplayName} was deleted from the local library.");
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception);
            StatusLabel.Text = AppText.Pick($"{card.DisplayName} konnte nicht vollständig gelöscht werden.", $"{card.DisplayName} could not be deleted completely.");
        }
    }

    private async void OnWorldCardClicked(object? sender, EventArgs e)
    {
        if (_isOpeningWorld || sender is not Button { CommandParameter: SleepWorldCard card })
        {
            return;
        }

        await OpenWorldAsync(card);
    }

    private async Task OpenWorldAsync(SleepWorldCard card)
    {
        if (!ChildSafety.Control.IsCollectionVisible(card.World.Id, card.HasDownloads)) return;
        _isOpeningWorld = true;
        try
        {
#if OPEN_SLEEP_MUSIC_PREVIEW
            if (card.HasResearchReferences)
            {
                if (!await ChildSafety.RequireParentAsync(this)) return;
                await Navigation.PushModalAsync(new PreselectionPage(_stateStore, card.World));
                return;
            }
#endif
            SelectWorld(card);
            // Validated files are moved into place atomically, so an in-progress
            // collection can safely expose everything downloaded so far.
            await RefreshLibraryAsync(preserveStatus: true);
            await Navigation.PushModalAsync(new ImmersivePlayerPage(this, card.World.Id));
        }
        finally
        {
            _isOpeningWorld = false;
        }
    }

    private void SelectWorld(SleepWorldCard card, bool persist = true)
    {
        // Browsing another collection must not change the active player's order.
        if (_playbackQueue.ActiveWorldId is null) _shuffleEnabled = _stateStore.LoadShuffle(card.World);
        _selectedWorldCard = card;
        foreach (var worldCard in _worldCards)
        {
            worldCard.SetSelected(worldCard == card);
        }
        if (persist)
        {
            _stateStore.SaveSelectedWorld(card.World.Id);
        }
        ApplyLibraryFilter();
    }

    private async Task RefreshLibraryAsync(bool preserveStatus = false)
    {
        foreach (var card in _worldCards) card.BeginLibraryCheck();
        try
        {
            await _audioStorage.InitializeAsync();
            _library = await _libraryScanner.ScanAsync(_downloadRoot, _catalogWorlds);
#if ANDROID
            if (AndroidPlaybackBridge.Snapshot.TrackId is { } androidTrackId
                && !_library.Any(track => track.Track.Id == androidTrackId))
            {
                AndroidPlaybackBridge.Stop();
            }
#endif
            if (_currentTrack is not null)
            {
                var refreshedCurrentTrack = FindPlaybackTrack(_currentTrack.Track.Id);
                if (refreshedCurrentTrack is null)
                {
                    StopAndClearPlayback();
                }
                else
                {
                    _currentTrack = refreshedCurrentTrack;
                }
            }
            foreach (var card in _worldCards)
            {
                var tracks = _library.Where(track => track.SleepWorld.Id == card.World.Id).ToArray();
                card.SetLibraryStatus(tracks.Length, tracks.Sum(track => new FileInfo(track.FilePath).Length),
                    card.World.Tracks.All(track => track.BackgroundAudio is null || ResolveBackgroundSource(track, card.World.Id) is not null));
            }

            var cardToSelect = _selectedWorldCard
                ?? _worldCards.FirstOrDefault(card => card.World.Id == _initialState.SelectedWorldId)
                ?? _worldCards.FirstOrDefault(card => card.HasDownloads)
                ?? _worldCards[0];
            SelectWorld(cardToSelect, persist: _didRestorePlayback);
            UpdateWorldVisibility();
            RestorePlaybackOnce();
#if ANDROID
            ApplyAndroidSnapshot(AndroidPlaybackBridge.Snapshot);
#endif

            if (!preserveStatus)
            {
                StatusLabel.Text = _library.Count == 0
                    ? AppText.Pick("Noch keine gültigen Audiodateien vorhanden.", "No valid audio files available yet.")
                    : AppText.Pick($"{_library.Count} Titel offline verfügbar.", $"{_library.Count} tracks available offline.");
            }
        }
        catch (Exception exception)
        {
            foreach (var card in _worldCards) card.SetLibraryCheckFailed();
            Debug.WriteLine(exception);
            StatusLabel.Text = AppText.Pick("Die lokale Musikbibliothek konnte nicht aktualisiert werden.", "The local music library could not be refreshed.");
        }
    }

    private async Task RefreshCatalogAsync()
    {
        var selectedWorldId = _selectedWorldCard?.World.Id ?? _initialState.SelectedWorldId;
        var snapshot = await _catalogUpdateClient.ResolveAsync(
            new CatalogSnapshot(BuiltInCatalog.GeneratedAtUtc, BuiltInCatalog.SleepWorlds),
            Path.Combine(FileSystem.AppDataDirectory, "catalog", BuildChannel.IsPreview ? "preview" : "stable"));
        _catalogWorlds = snapshot.SleepWorlds;
        _stateStore.MigratePreselectionRatings(_catalogWorlds);
        _worldCards = _catalogWorlds.Select(world => new SleepWorldCard(world)).ToArray();
        _selectedWorldCard = _worldCards.FirstOrDefault(card => card.World.Id == selectedWorldId);
        UpdateWorldVisibility();
    }

    private LocalLibraryTrack? FindPlaybackTrack(string trackId, string? preferredWorldId = null)
    {
        var worldId = preferredWorldId ?? _playbackQueue.ActiveWorldId ?? _currentTrack?.SleepWorld.Id
            ?? _selectedWorldCard?.World.Id ?? _initialState.SelectedWorldId;
        return _library.FirstOrDefault(track => track.Track.Id == trackId && track.SleepWorld.Id == worldId
                && ChildSafety.Control.IsCollectionAllowed(track.SleepWorld.Id))
            ?? _library.FirstOrDefault(track => track.Track.Id == trackId && ChildSafety.Control.IsCollectionAllowed(track.SleepWorld.Id));
    }

    private void RestorePlaybackOnce()
    {
        if (_didRestorePlayback)
        {
            return;
        }
        _didRestorePlayback = true;

        var saved = _stateStore.LoadPlayback();
        var track = saved is null
            ? null
            : FindPlaybackTrack(saved.TrackId, saved.WorldId);
        if (track is null || saved is null)
        {
            return;
        }

        var playable = GetPlayableTracks(track.SleepWorld.Id);
        if (!playable.Contains(track)) return;
        _currentTrack = track;
        _playbackQueue.Activate(track.SleepWorld.Id, playable);
        _shuffleEnabled = _stateStore.LoadShuffle(track.SleepWorld);
        _resumePositionSeconds = Math.Min(saved.PositionSeconds, Math.Max(0, track.Track.PlaybackDurationSeconds - 1));
        PositionSlider.Maximum = Math.Max(1, track.Track.PlaybackDurationSeconds);
        PositionSlider.Value = _resumePositionSeconds;
        TimeLabel.Text = $"{FormatTime(TimeSpan.FromSeconds(_resumePositionSeconds))} / {FormatTime(TimeSpan.FromSeconds(track.Track.PlaybackDurationSeconds))}";
        NowPlayingLabel.Text = track.Track.Title;
        SelectWorld(_worldCards.First(card => card.World.Id == track.SleepWorld.Id));
        UpdateNowPlayingDetails(isRestored: true);
        UpdateNextTrack();
        StatusLabel.Text = AppText.Format("CanResume", track.Track.Title, FormatTime(TimeSpan.FromSeconds(_resumePositionSeconds)));
    }

    private void ApplyLibraryFilter()
    {
        _displayedLibrary = _selectedWorldCard is null
            ? []
            : _library.Where(track => track.SleepWorld.Id == _selectedWorldCard.World.Id
                && ChildSafety.Control.IsCollectionAllowed(track.SleepWorld.Id)).ToArray();
        var worldId = _selectedWorldCard?.World.Id;
        _playbackQueue.Select(worldId, worldId is null ? [] : GetPlayableTracks(worldId));
        LibraryView.ItemsSource = _displayedLibrary.Select(CreateTrackItem).ToArray();
        LibraryEmptyLabel.IsVisible = _displayedLibrary.Count == 0;
        LibraryTitleLabel.Text = _selectedWorldCard is null
            ? AppText.Pick("Meine Musik", "My music")
            : $"{AppText.Pick("Meine Musik", "My music")} · {_selectedWorldCard.DisplayName}";
        SetPlaybackControlsEnabled(_currentTrack is not null || _visibleLibrary.Count > 0);
    }

    private IReadOnlyList<LocalLibraryTrack> GetPlayableTracks(string worldId) => TrackPreferenceFilter.Apply(
        _library.Where(track => track.SleepWorld.Id == worldId && ChildSafety.Control.IsCollectionAllowed(worldId)).ToArray(),
        trackId => _stateStore.IsFavorite(worldId, trackId),
        trackId => _stateStore.IsBlocked(worldId, trackId),
        _stateStore.IsFavoritesOnly(worldId));

    private void SetPlaybackControlsEnabled(bool enabled)
    {
        PreviousButton.IsEnabled = enabled;
        PlayPauseButton.IsEnabled = enabled;
        NextButton.IsEnabled = enabled;
        PositionSlider.IsEnabled = enabled;
    }

    private void OnLibrarySelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is LibraryTrackItem item)
        {
            LibraryView.SelectedItem = null;
            if (item.IsBlocked)
            {
                StatusLabel.Text = AppText.Pick("Dieser Titel ist blockiert. Die Blockierung kann über ⓘ aufgehoben werden.", "This track is blocked. You can unblock it via ⓘ.");
                return;
            }
            PlayTrack(item.LocalTrack, userInitiated: true);
        }
    }

    private void OnFavoriteClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: LibraryTrackItem item })
        {
            return;
        }
        var worldId = item.LocalTrack.SleepWorld.Id;
        var trackId = item.LocalTrack.Track.Id;
        _stateStore.SetFavorite(worldId, trackId, !item.IsFavorite);
        ApplyTrackPreferences(item.LocalTrack);
    }

    private async void OnTrackDetailsClicked(object? sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: LibraryTrackItem item })
        {
            await OpenTrackDetailsAsync(item.LocalTrack);
        }
    }

    private async void OnNowPlayingTapped(object? sender, TappedEventArgs e)
    {
        if (_currentTrack is not null)
        {
            await OpenTrackDetailsAsync(_currentTrack);
        }
    }

    private async Task OpenTrackDetailsAsync(LocalLibraryTrack track)
    {
        var page = new TrackDetailsPage(track, _stateStore, _catalogWorlds);
        page.PreferenceChanged += (_, _) => ApplyTrackPreferences(track);
        await Navigation.PushModalAsync(page);
    }

    private LibraryTrackItem CreateTrackItem(LocalLibraryTrack track) => new(
        track,
        _stateStore.IsFavorite(track.SleepWorld.Id, track.Track.Id),
        _stateStore.IsBlocked(track.SleepWorld.Id, track.Track.Id));

    private void ApplyTrackPreferences(LocalLibraryTrack changedTrack)
    {
        ApplyPlaybackFilter(changedTrack.SleepWorld.Id);
    }

    private void ApplyPlaybackFilter(string changedWorldId)
    {
        var wasPlaying = _shouldContinuePlayback;
        var previousOrder = _activeLibrary.Select(track => track.Track.Id).ToArray();
#if ANDROID
        var position = AndroidPlaybackBridge.Snapshot.Position.TotalSeconds;
#else
        var position = PlaybackTimeline.ToPlaybackTime(Player.Position, _currentTrack?.Track.PlaybackSpeed ?? 1, _currentTrack?.Track.StartOffsetMilliseconds ?? 0).TotalSeconds;
#endif
        ApplyLibraryFilter();

        if (_playbackQueue.ActiveWorldId != changedWorldId) return;
        _playbackQueue.Activate(changedWorldId, GetPlayableTracks(changedWorldId));
        UpdateNextTrack();

        if (_currentTrack is null || _activeLibrary.Contains(_currentTrack))
        {
#if ANDROID
            if (_currentTrack is not null && _loadedTrackId is not null)
            {
                PlayTrack(_currentTrack, startPositionSeconds: position, autoPlay: wasPlaying);
            }
#endif
            return;
        }

        if (_activeLibrary.Count > 0)
        {
            var replacementId = PlaybackQueue.SelectAfterRemoval(
                previousOrder, _activeLibrary.Select(track => track.Track.Id).ToArray(),
                _currentTrack.Track.Id,
                _shuffleEnabled ? Random.Shared.Next(_activeLibrary.Count) : null);
            PlayTrack(_activeLibrary.First(track => track.Track.Id == replacementId), autoPlay: wasPlaying);
        }
        else
        {
            StopAndClearPlayback();
        }
    }

    private BackgroundPlaybackSource? ResolveBackgroundSource(AudioTrack track, string worldId)
    {
        var background = BackgroundAudioCatalog.Resolve(track, _catalogWorlds);
        if (background is null) return null;
        var path = Path.Combine(_downloadRoot, worldId, background.FileName);
        if (!File.Exists(path)) return null;
        return new(path, background.VolumeGain, background.StartOffsetMilliseconds, background.EndOffsetMilliseconds, background.DurationSeconds);
    }

    private void PlayTrack(LocalLibraryTrack track, bool userInitiated = false, double startPositionSeconds = 0, bool autoPlay = true)
    {
        if (!ChildSafety.Control.IsCollectionAllowed(track.SleepWorld.Id)) return;
        _shuffleEnabled = _stateStore.LoadShuffle(track.SleepWorld);
        if (userInitiated)
        {
            _consecutivePlaybackFailures = 0;
        }

        var card = _worldCards.FirstOrDefault(candidate => candidate.World.Id == track.SleepWorld.Id);
        if (userInitiated && card is not null && _selectedWorldCard != card)
        {
            SelectWorld(card);
        }

        if (userInitiated || _playbackQueue.ActiveWorldId != track.SleepWorld.Id)
        {
            var queue = GetPlayableTracks(track.SleepWorld.Id);
            if (!queue.Contains(track))
            {
                queue = [track, .. queue];
            }
            _playbackQueue.Activate(track.SleepWorld.Id, queue);
        }

        _currentTrack = track;
        _resumePositionSeconds = Math.Max(0, startPositionSeconds);
        _shouldContinuePlayback = autoPlay;
        _isTrackTransitioning = true;
        _pendingSeekSeconds = Math.Max(0, startPositionSeconds);
        _playWhenMediaOpens = autoPlay;
        NowPlayingLabel.Text = track.Track.Title;
        UpdateNowPlayingDetails();
        Player.MetadataTitle = track.Track.Title;
        Player.MetadataArtist = track.Track.Creator;
        if (autoPlay && userInitiated) StartConfiguredSleepTimerIfNeeded();

#if ANDROID
        _loadedTrackId = track.Track.Id;
        AndroidPlaybackBridge.LoadAndPlay(
            _activeLibrary,
            track,
            startPositionSeconds,
            _shuffleEnabled,
            _repeatMode == PlaybackRepeatMode.Track,
            VolumeSlider.Value,
            _sleepTimerEndUtc,
            autoPlay,
            userInitiated,
            item => ResolveBackgroundSource(item.Track, item.SleepWorld.Id));
#else
        CancelDesktopManualFade(userInitiated && autoPlay ? 0 : 1);
        if (userInitiated) CancelDesktopSleepFade();
        _manualFadeInPending = userInitiated && autoPlay;
        _backgroundPlayer.Configure(ResolveBackgroundSource(track.Track, track.SleepWorld.Id), startPositionSeconds);
        ApplyDesktopVolume();
        Player.Speed = track.Track.PlaybackSpeed;
        if (_loadedTrackId == track.Track.Id)
        {
            _ = SeekAndPlayAsync(_pendingSeekSeconds, autoPlay);
        }
        else
        {
            _loadedTrackId = track.Track.Id;
            Player.Pause();
            Player.Source = MediaSource.FromFile(track.FilePath);
            // MediaOpened applies the start offset before playback begins.
        }
#endif

        PlayPauseButton.Text = autoPlay ? "⏸" : "▶";
        SetPlaybackControlsEnabled(true);
        UpdateNextTrack();
        _stateStore.SavePlayback(track.Track.Id, Math.Max(0, startPositionSeconds), track.SleepWorld.Id);
        _lastPlaybackSaveUtc = DateTimeOffset.UtcNow;
    }

    private TimeSpan CurrentMediaDuration() => PlaybackTimeline.ResolveMediaDuration(
        Player.Duration, _currentTrack?.Track.DurationSeconds ?? 0);

#if !ANDROID
    private async Task SeekAndPlayAsync(double positionSeconds, bool autoPlay = true)
    {
        _backgroundPlayer.SeekForMainPosition(positionSeconds);
        try
        {
            if (!await MediaSeeking.SeekAsync(Player, PlaybackTimeline.ToMediaTime(TimeSpan.FromSeconds(positionSeconds), _currentTrack?.Track.PlaybackSpeed ?? 1, _currentTrack?.Track.StartOffsetMilliseconds ?? 0, CurrentMediaDuration() > TimeSpan.Zero ? CurrentMediaDuration() : null, _currentTrack?.Track.EndOffsetMilliseconds ?? 0))) return;
            if (autoPlay && _shouldContinuePlayback) PlayDesktop();
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception);
            if (autoPlay && _shouldContinuePlayback) PlayDesktop();
        }
    }

    private async void OnMediaOpened(object? sender, EventArgs e)
    {
        var seekTo = _pendingSeekSeconds;
        _pendingSeekSeconds = 0;
        try
        {
            if (seekTo > 0 || _currentTrack?.Track.StartOffsetMilliseconds > 0)
            {
                if (!await MediaSeeking.SeekAsync(Player, PlaybackTimeline.ToMediaTime(TimeSpan.FromSeconds(seekTo), _currentTrack?.Track.PlaybackSpeed ?? 1, _currentTrack?.Track.StartOffsetMilliseconds ?? 0, CurrentMediaDuration() > TimeSpan.Zero ? CurrentMediaDuration() : null, _currentTrack?.Track.EndOffsetMilliseconds ?? 0))) return;
            }
            if (_playWhenMediaOpens && _shouldContinuePlayback)
            {
                PlayDesktop();
            }
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception);
        }
        finally
        {
            _playWhenMediaOpens = false;
        }
    }

#endif

    private void OnPlayPauseClicked(object? sender, EventArgs e)
    {
#if ANDROID
        // Modal playback can outlive the page's event subscription and track changes.
        ApplyAndroidSnapshot(AndroidPlaybackBridge.Snapshot);
#endif
        if (_currentTrack is null)
        {
            if (_visibleLibrary.Count > 0)
            {
                PlayInitialTrack();
            }
            return;
        }

        if (_loadedTrackId is null)
        {
            PlayTrack(_currentTrack, userInitiated: true, startPositionSeconds: _resumePositionSeconds);
        }
#if ANDROID
        else if (AndroidPlaybackBridge.Snapshot.IsPlaybackRequested)
        {
            _shouldContinuePlayback = false;
            AndroidPlaybackBridge.Pause();
            PlayPauseButton.Text = "▶";
            PersistPlaybackSnapshot(force: true);
        }
        else
        {
            if (AndroidPlaybackBridge.Snapshot.IsPausing)
            {
                _shouldContinuePlayback = true;
                StartConfiguredSleepTimerIfNeeded();
                UpdateAndroidSettings();
                AndroidPlaybackBridge.Play();
                return;
            }
            // A retained page is not proof that the native service/player survived.
            // Rebuild the queue and player while preserving this collection's position.
            var snapshot = AndroidPlaybackBridge.Snapshot;
            var position = snapshot.ResumePositionFor(_currentTrack.Track.Id, _currentTrack.SleepWorld.Id, _resumePositionSeconds);
            PlayTrack(_currentTrack, userInitiated: true, startPositionSeconds: position);
        }
#else
        else if (_shouldContinuePlayback)
        {
            _shouldContinuePlayback = false;
            _playWhenMediaOpens = false;
            _manualFadeInPending = false;
            if (Player.CurrentState == MediaElementState.Playing)
            {
                var level = _manualFade.Factor * _sleepFadeFactor;
                CancelDesktopManualFade(level);
                CancelDesktopSleepFade();
                _manualFade.FadeOut();
                StartDesktopManualFadeTimer();
            }
            else
            {
                Player.Pause();
                CancelDesktopManualFade();
            }
            PlayPauseButton.Text = "▶";
            PersistPlaybackSnapshot(force: true);
        }
        else
        {
            _shouldContinuePlayback = true;
            var level = Player.CurrentState == MediaElementState.Playing ? _manualFade.Factor * _sleepFadeFactor : 0;
            CancelDesktopManualFade(level);
            CancelDesktopSleepFade();
            StartConfiguredSleepTimerIfNeeded();
            _manualFadeInPending = true;
            PlayDesktop();
            PlayPauseButton.Text = "⏸";
        }
#endif
    }

    private void OnPreviousClicked(object? sender, EventArgs e)
    {
#if ANDROID
        if (_currentTrack is null && _visibleLibrary.Count > 0) PlayInitialTrack();
        else AndroidPlaybackBridge.Previous();
#else
        MoveTrack(-1, forceSequential: true);
#endif
    }

    private void OnNextClicked(object? sender, EventArgs e)
    {
#if ANDROID
        if (_currentTrack is null && _visibleLibrary.Count > 0) PlayInitialTrack();
        else AndroidPlaybackBridge.Next();
#else
        MoveTrack(1, forceSequential: !_shuffleEnabled);
#endif
    }

    private void MoveTrack(int offset, bool forceSequential = false)
    {
        if (_currentTrack is null) { PlayInitialTrack(); return; }
        if (_activeLibrary.Count == 0)
        {
            return;
        }

        LocalLibraryTrack nextTrack;
        if (_shuffleEnabled && !forceSequential && offset > 0 && _nextTrack is not null && _nextTrack != _currentTrack)
        {
            nextTrack = _nextTrack;
        }
        else
        {
            var currentIndex = _activeLibrary.IndexOf(_currentTrack);
            if (currentIndex < 0)
            {
                currentIndex = offset < 0 ? 0 : -1;
            }
            var nextIndex = PlaybackQueue.MoveSequential(_activeLibrary.Count, currentIndex, offset);
            nextTrack = _activeLibrary[nextIndex];
        }

        PlayTrack(nextTrack);
    }

    private void PlayInitialTrack(bool fromActiveQueue = false, bool autoPlay = true)
    {
        var tracks = fromActiveQueue ? _activeLibrary : _visibleLibrary;
        if (tracks.Count == 0)
        {
            return;
        }
        // Resolve before choosing the first track, even while a different world plays.
        _shuffleEnabled = _stateStore.LoadShuffle(tracks[0].SleepWorld);
        var index = _shuffleEnabled && tracks.Count > 1
            ? Random.Shared.Next(tracks.Count)
            : 0;
        PlayTrack(tracks[index], userInitiated: !fromActiveQueue, autoPlay: autoPlay);
    }

    private void OnMediaEnded(object? sender, EventArgs e)
    {
        if (!_shouldContinuePlayback || _isTrackTransitioning)
        {
            return;
        }
#if !ANDROID
        _backgroundPlayer.Stop();
#endif

        if (_repeatMode == PlaybackRepeatMode.Track && _currentTrack is not null)
        {
            PlayTrack(_currentTrack);
        }
        else
        {
            MoveTrack(1);
        }
    }

    private void OnMediaFailed(object? sender, MediaFailedEventArgs e)
    {
        _isTrackTransitioning = false;
        _consecutivePlaybackFailures++;
        if (_activeLibrary.Count == 0
            || _consecutivePlaybackFailures >= Math.Min(MaximumAutomaticFailureSkips, _activeLibrary.Count))
        {
            _shouldContinuePlayback = false;
#if !ANDROID
            CancelDesktopManualFade();
            CancelDesktopSleepFade();
#endif
            Player.Stop();
            PlayPauseButton.Text = "▶";
            StatusLabel.Text = AppText.Pick("Mehrere Titel konnten nicht wiedergegeben werden. Bitte einen anderen Titel auswählen.", "Several tracks could not be played. Please select another track.");
            return;
        }

        StatusLabel.Text = AppText.Pick("Dieser Titel konnte nicht wiedergegeben werden; der nächste Titel wird geöffnet.", "This track could not be played; opening the next track.");
        MoveTrack(1);
    }

    private void OnPlayerStateChanged(object? sender, MediaStateChangedEventArgs e)
    {
#if !ANDROID
        if (!(e.NewState == MediaElementState.Stopped && _shouldContinuePlayback))
            _backgroundPlayer.SetPlaying(e.NewState == MediaElementState.Playing);
        if (!_shouldContinuePlayback && !_manualFade.IsPausing) _backgroundPlayer.SetPlaying(false);
        if (e.NewState == MediaElementState.Playing) StartPendingDesktopFadeIn();
#endif
        if (e.NewState == MediaElementState.Playing)
        {
            _isTrackTransitioning = false;
            _consecutivePlaybackFailures = 0;
            PlayPauseButton.Text = _shouldContinuePlayback ? "⏸" : "▶";
        }
        else if (e.NewState is MediaElementState.Paused or MediaElementState.Stopped)
        {
            PlayPauseButton.Text = "▶";
            if (!_isTrackTransitioning)
            {
                PersistPlaybackSnapshot(force: true);
            }
        }
        UpdateWorldPlaybackState(e.NewState == MediaElementState.Playing && _shouldContinuePlayback);
    }

    private void UpdateWorldPlaybackState(bool isPlaying)
    {
        var playingWorldId = isPlaying ? _currentTrack?.SleepWorld.Id : null;
        foreach (var card in _worldCards)
        {
            card.SetPlaying(card.World.Id == playingWorldId);
        }
    }

    private void OnPositionDragStarted(object? sender, EventArgs e) => _isSeeking = true;

    private async void OnPositionDragCompleted(object? sender, EventArgs e)
    {
        try
        {
#if ANDROID
            if (_loadedTrackId is not null)
            {
                AndroidPlaybackBridge.Seek(PositionSlider.Value);
                PersistPlaybackSnapshot(force: true);
            }
            else
            {
                _resumePositionSeconds = PositionSlider.Value;
            }
#else
            if (_loadedTrackId is not null && CurrentMediaDuration() > TimeSpan.Zero)
            {
                _backgroundPlayer.SeekForMainPosition(PositionSlider.Value);
                await MediaSeeking.SeekAsync(Player, PlaybackTimeline.ToMediaTime(TimeSpan.FromSeconds(PositionSlider.Value), _currentTrack?.Track.PlaybackSpeed ?? 1, _currentTrack?.Track.StartOffsetMilliseconds ?? 0, CurrentMediaDuration() > TimeSpan.Zero ? CurrentMediaDuration() : null, _currentTrack?.Track.EndOffsetMilliseconds ?? 0));
                PersistPlaybackSnapshot(force: true);
            }
            else
            {
                _resumePositionSeconds = PositionSlider.Value;
                PersistPlaybackSnapshot(force: true);
            }
#endif
        }
        finally
        {
            _isSeeking = false;
        }
    }

    private void OnSleepTimerChanged(object? sender, EventArgs e)
    {
        if (_restoringControls)
        {
            return;
        }

        var index = SleepTimerPicker.SelectedIndex;
        var minutes = index >= 0 && index < SleepTimerMinutes.Length ? SleepTimerMinutes[index] : 0;
        _sleepTimerMinutes = minutes;
        if (minutes == 0)
        {
            _sleepTimer.Cancel();
            _sleepTimerEndUtc = null;
            SleepTimerLabel.Text = AppText.Get("Off");
        }
        else
        {
            if (_loadedTrackId is not null && _shouldContinuePlayback)
            {
                _sleepTimer.Start(TimeSpan.FromMinutes(minutes));
                _sleepTimerEndUtc = DateTimeOffset.UtcNow.AddMinutes(minutes);
                SleepTimerLabel.Text = AppText.Format("MinutesRemaining", minutes);
            }
            else
            {
                _sleepTimer.Cancel();
                _sleepTimerEndUtc = null;
                SleepTimerLabel.Text = AppText.Format("Minutes", minutes);
            }
        }
        _stateStore.SaveSleepTimer(minutes, _sleepTimerEndUtc);
#if ANDROID
        UpdateAndroidSettings();
#endif
    }

    private void RestoreSleepTimer(PersistedAppState state)
    {
        _sleepTimerMinutes = state.SleepTimerMinutes;
        var index = Array.IndexOf(SleepTimerMinutes, _sleepTimerMinutes);
        if (index < 0)
        {
            _sleepTimerMinutes = 60;
            index = Array.IndexOf(SleepTimerMinutes, _sleepTimerMinutes);
        }
        _restoringControls = true;
        SleepTimerPicker.SelectedIndex = index;
        _restoringControls = false;

        if (_sleepTimerMinutes <= 0)
        {
            _sleepTimer.Cancel();
            _sleepTimerEndUtc = null;
            SleepTimerLabel.Text = AppText.Get("Off");
            return;
        }
        if (state.SleepTimerEndUtc is not { } timerEnd || timerEnd <= DateTimeOffset.UtcNow)
        {
            _sleepTimer.Cancel();
            _sleepTimerEndUtc = null;
            SleepTimerLabel.Text = AppText.Format("Minutes", _sleepTimerMinutes);
            _stateStore.SaveSleepTimer(_sleepTimerMinutes, null);
            return;
        }
        _sleepTimerEndUtc = timerEnd;
        _sleepTimer.Start(timerEnd - DateTimeOffset.UtcNow);
        SleepTimerLabel.Text = AppText.TimerRemaining(_sleepTimer.Remaining);
    }

    private void OnRepeatModeChanged(object? sender, EventArgs e)
    {
        if (_restoringControls)
        {
            return;
        }
        _repeatMode = RepeatModePicker.SelectedIndex == 1
            ? PlaybackRepeatMode.Track
            : PlaybackRepeatMode.SleepWorld;
        _stateStore.SaveRepeatMode(_repeatMode);
#if ANDROID
        UpdateAndroidSettings();
#endif
        UpdateNowPlayingDetails();
        UpdateNextTrack();
    }

    private void OnVolumeChanged(object? sender, ValueChangedEventArgs e)
    {
#if !ANDROID
        ApplyDesktopVolume();
#endif
        VolumeLabel.Text = $"{e.NewValue:P0}";
        if (!_restoringControls)
        {
            if (Math.Abs(AppVolumeBridge.Volume - e.NewValue) > .001) AppVolumeBridge.Set(e.NewValue);
            _stateStore.SaveVolume(e.NewValue);
#if ANDROID
            UpdateAndroidSettings();
#endif
        }
    }

    private void OnAppVolumeBridgeChanged(object? sender, double volume) => Dispatcher.Dispatch(() =>
    {
        if (Math.Abs(VolumeSlider.Value - volume) <= .001) return;
        VolumeSlider.Value = volume;
    });

    private async void OnMenuClicked(object? sender, EventArgs e)
    {
        try
        {
            var shuffleWorld = _currentTrack?.SleepWorld ?? _selectedWorldCard?.World;
            if (shuffleWorld is not null) _shuffleEnabled = _stateStore.LoadShuffle(shuffleWorld);
            var shuffleAction = _shuffleEnabled
                ? (AppText.IsGerman ? "✓ Zufallswiedergabe ausschalten" : "✓ Disable shuffle")
                : (AppText.IsGerman ? "Zufallswiedergabe einschalten" : "Enable shuffle");
            var refreshAction = AppText.IsGerman ? "Bibliothek aktualisieren" : "Refresh library";
            var settingsAction = AppText.IsGerman ? "Wiedergabe-Einstellungen" : "Playback settings";
            var feedbackAction = AppText.IsGerman ? "Katalog-Feedback teilen" : "Share catalog feedback";
            var folderAction = AppText.IsGerman ? "Download-Ordner öffnen" : "Open download folder";
            var aboutAction = AppText.IsGerman ? "Über Open Sleep Music" : "About Open Sleep Music";
            var childSafetyAction = ChildSafety.MenuTitle;
            var actions = ChildSafety.Control.IsLocked
                ? new[] { shuffleAction, settingsAction, childSafetyAction, aboutAction }
                : new[] { shuffleAction, refreshAction, settingsAction, feedbackAction, folderAction, childSafetyAction, aboutAction };
            if (shuffleWorld is null) actions = actions.Where(item => item != shuffleAction).ToArray();
            var action = await DisplayActionSheetAsync(
                AppText.IsGerman ? "Menü" : "Menu",
                AppText.Get("Close"),
                null,
                actions);

            if (action == shuffleAction && shuffleWorld is not null)
            {
                _shuffleEnabled = !_shuffleEnabled;
                _stateStore.SaveShuffle(shuffleWorld.Id, _shuffleEnabled);
#if ANDROID
                UpdateAndroidSettings();
#endif
                UpdateNowPlayingDetails();
                UpdateNextTrack();
                StatusLabel.Text = _shuffleEnabled
                    ? AppText.Pick("Zufallswiedergabe ist eingeschaltet.", "Shuffle is enabled.")
                    : AppText.Pick("Wiedergabe erfolgt in Listenreihenfolge.", "Tracks play in list order.");
            }
            else if (action == refreshAction)
            {
                if (!await ChildSafety.RequireParentAsync(this)) return;
                await RefreshCatalogAsync();
                await RefreshLibraryAsync();
            }
            else if (action == settingsAction)
            {
                await OpenPlayerSettingsAsync();
            }
            else if (action == feedbackAction)
            {
                await ShareCatalogFeedbackAsync();
            }
            else if (action == folderAction)
            {
                await OpenDownloadFolderAsync();
            }
            else if (action == aboutAction)
            {
                await Navigation.PushModalAsync(new AboutPage());
            }
            else if (action == childSafetyAction)
            {
                await ChildSafety.OpenAsync(this, _worldCards.Where(card => card.HasTracks)
                    .Select(card => new ChildCollectionOption(card.World.Id, card.DisplayName, card.DownloadedCount)).ToArray());
            }
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception);
            StatusLabel.Text = AppText.Pick("Das Menü konnte nicht geöffnet werden.", "The menu could not be opened.");
        }
    }

    private void OnPlayerSettingsChanged(object? sender, PlayerSettings settings)
    {
        var languageChanged = settings.Language != _stateStore.LoadLanguage();
        _stateStore.SaveLanguage(settings.Language);
        _stateStore.SaveReducedMotion(settings.ReducedMotion);
        VolumeSlider.Value = settings.Volume;
        RepeatModePicker.SelectedIndex = settings.RepeatMode == PlaybackRepeatMode.Track ? 1 : 0;
        SleepTimerPicker.SelectedIndex = Array.IndexOf(SleepTimerMinutes, settings.SleepTimerMinutes);
        if (languageChanged)
        {
            AppText.Apply(settings.Language);
            if (Application.Current?.Windows.FirstOrDefault() is { } window) window.Page = new AppShell();
        }
    }

    internal bool ReducedMotion => _stateStore.LoadReducedMotion();

    internal async Task<PlaybackArtworkPaths> GetArtworkAsync(AudioTrack track, string worldId, CancellationToken cancellationToken = default)
    {
        var root = Path.Combine(FileSystem.AppDataDirectory, "artwork");
        var current = await _artworkManifest.ResolveAsync(track, root, worldId);
        var backgroundTask = _artworkCache.GetAsync(current, root, cancellationToken);
        var songMotifTask = current.SongMotifUri is null
            ? Task.FromResult<string?>(null)
            : _artworkCache.GetAsync(current with
            {
                Id = $"{current.Id}:song-motif",
                ArtworkUri = current.SongMotifUri,
                ArtworkFileName = current.SongMotifFileName,
                ArtworkSha256 = current.SongMotifSha256
            }, root, cancellationToken);
        var fallbackMotifTask = current.FallbackMotifUri is null
            ? Task.FromResult<string?>(null)
            : _artworkCache.GetAsync(current with
            {
                Id = $"{current.Id}:fallback-motif",
                ArtworkUri = current.FallbackMotifUri,
                ArtworkFileName = current.FallbackMotifFileName,
                ArtworkSha256 = current.FallbackMotifSha256
            }, root, cancellationToken);
        await Task.WhenAll(backgroundTask, songMotifTask, fallbackMotifTask);
        return new(backgroundTask.Result, songMotifTask.Result, fallbackMotifTask.Result);
    }

    internal ImmersivePlayerState GetImmersiveState(string worldId)
    {
#if ANDROID
        var snapshot = AndroidPlaybackBridge.Snapshot;
        var isPlaying = snapshot.IsPlaybackRequested;
        var position = snapshot.Position;
        var duration = snapshot.Duration;
#else
        var isPlaying = Player.CurrentState == MediaElementState.Playing && _shouldContinuePlayback;
        var speed = _currentTrack?.Track.PlaybackSpeed ?? 1;
        var position = PlaybackTimeline.ToPlaybackTime(Player.Position, speed, _currentTrack?.Track.StartOffsetMilliseconds ?? 0);
        var duration = PlaybackTimeline.Duration(CurrentMediaDuration(), speed, _currentTrack?.Track.StartOffsetMilliseconds ?? 0, _currentTrack?.Track.EndOffsetMilliseconds ?? 0);
        if (position > duration) position = duration;
#endif
        var selectedTrack = _currentTrack?.SleepWorld.Id == worldId ? _currentTrack : null;
        var card = _worldCards.First(candidate => candidate.World.Id == worldId);
        var trackId = selectedTrack?.Track.Id;
        var artworkTrack = selectedTrack?.Track;
        if (artworkTrack is null && card.World.Tracks.FirstOrDefault() is { } backgroundTrack)
        {
            artworkTrack = backgroundTrack with
            {
                SongMotifUri = null,
                SongMotifFileName = null,
                SongMotifSha256 = null
            };
        }
        return new ImmersivePlayerState(
            trackId,
            worldId,
            selectedTrack?.Track.Title ?? card.DisplayName,
            selectedTrack is not null && isPlaying,
            worldId is not null && trackId is not null && _stateStore.IsFavorite(worldId, trackId),
            worldId is not null && trackId is not null && _stateStore.IsBlocked(worldId, trackId),
            _repeatMode == PlaybackRepeatMode.Track,
            _sleepTimer.IsActive,
            _sleepTimer.IsActive ? AppText.TimerRemaining(_sleepTimer.Remaining) : AppText.Get("Off"),
            selectedTrack is null ? TimeSpan.Zero : position,
            selectedTrack is null ? TimeSpan.Zero : duration,
            artworkTrack);
    }

    internal bool AreAllTracksBlocked(string worldId)
    {
        var tracks = _catalogWorlds.FirstOrDefault(world => world.Id == worldId)?.Tracks;
        return tracks is { Count: > 0 } && tracks.All(track => _stateStore.IsBlocked(worldId, track.Id));
    }

    internal void ImmersiveTogglePlayback(string worldId)
    {
        if (_currentTrack?.SleepWorld.Id != worldId)
        {
            SelectWorld(_worldCards.First(card => card.World.Id == worldId));
            PlayInitialTrack();
        }
        else OnPlayPauseClicked(null, EventArgs.Empty);
    }

    internal void ImmersiveMove(string worldId, int offset)
    {
        if (_currentTrack?.SleepWorld.Id != worldId) { ImmersiveTogglePlayback(worldId); return; }
        if (offset < 0) OnPreviousClicked(null, EventArgs.Empty); else OnNextClicked(null, EventArgs.Empty);
    }

    internal void ImmersiveSeek(string worldId, double seconds)
    {
        if (_currentTrack?.SleepWorld.Id != worldId) return;
#if ANDROID
        AndroidPlaybackBridge.Seek(seconds);
#else
        _backgroundPlayer.SeekForMainPosition(seconds);
        _ = MediaSeeking.SeekAsync(Player, PlaybackTimeline.ToMediaTime(TimeSpan.FromSeconds(Math.Max(0, seconds)), _currentTrack?.Track.PlaybackSpeed ?? 1, _currentTrack?.Track.StartOffsetMilliseconds ?? 0, CurrentMediaDuration() > TimeSpan.Zero ? CurrentMediaDuration() : null, _currentTrack?.Track.EndOffsetMilliseconds ?? 0));
#endif
    }

    internal void ImmersiveToggleFavorite(string requestedWorldId)
    {
        if (_currentTrack?.SleepWorld.Id != requestedWorldId || !_activeLibrary.Contains(_currentTrack)) return;
        var worldId = _currentTrack.SleepWorld.Id;
        var trackId = _currentTrack.Track.Id;
        _stateStore.SetFavorite(worldId, trackId, !_stateStore.IsFavorite(worldId, trackId));
        ApplyTrackPreferences(_currentTrack);
    }

    internal void ImmersiveToggleBlocked(string requestedWorldId)
    {
        if (_currentTrack?.SleepWorld.Id != requestedWorldId || !_activeLibrary.Contains(_currentTrack)) return;
        var track = _currentTrack;
        var worldId = track.SleepWorld.Id;
        var trackId = track.Track.Id;
        _stateStore.SetBlocked(worldId, trackId, !_stateStore.IsBlocked(worldId, trackId));
        ApplyTrackPreferences(track);
    }

    internal Task OpenCurrentTrackDetailsAsync(string requestedWorldId) =>
        _currentTrack?.SleepWorld.Id != requestedWorldId || !_activeLibrary.Contains(_currentTrack)
            ? Task.CompletedTask
            : OpenTrackDetailsAsync(_currentTrack);

    internal async Task OpenPlayerSettingsAsync()
    {
        var page = new PlayerSettingsPage(new PlayerSettings(VolumeSlider.Value, _repeatMode, _sleepTimerMinutes, _stateStore.LoadLanguage(), _stateStore.LoadReducedMotion()));
        page.SettingsChanged += OnPlayerSettingsChanged;
        await Navigation.PushModalAsync(page);
    }

    internal async Task ChooseRepeatModeAsync()
    {
        var collection = $"{(_repeatMode == PlaybackRepeatMode.SleepWorld ? "✓ " : string.Empty)}{AppText.Get("Collection")}";
        var track = $"{(_repeatMode == PlaybackRepeatMode.Track ? "✓ " : string.Empty)}{AppText.Get("Track")}";
        var selected = await DisplayActionSheetAsync(AppText.Get("Repeat"), AppText.Get("Close"), null, collection, track);
        if (selected == collection) RepeatModePicker.SelectedIndex = 0;
        if (selected == track) RepeatModePicker.SelectedIndex = 1;
    }

    internal async Task ChooseSleepTimerAsync()
    {
        var baseLabels = new[] { AppText.Get("Off"), "15 min", "30 min", "45 min", "60 min", "90 min" };
        var labels = baseLabels
            .Select((label, index) => $"{(SleepTimerMinutes[index] == _sleepTimerMinutes ? "✓ " : string.Empty)}{label}")
            .ToArray();
        var selected = await DisplayActionSheetAsync(AppText.Get("SleepTimer"), AppText.Get("Close"), null, labels);
        var index = Array.IndexOf(labels, selected);
        if (index >= 0) SleepTimerPicker.SelectedIndex = index;
    }

    private void StartConfiguredSleepTimerIfNeeded()
    {
        var end = PlaybackSleepDeadline.ForUserStart(_sleepTimerMinutes, _sleepTimerEndUtc, DateTimeOffset.UtcNow);
        if (end is null || end == _sleepTimerEndUtc)
        {
            return;
        }
        _sleepTimer.Start(TimeSpan.FromMinutes(_sleepTimerMinutes));
        _sleepTimerEndUtc = end;
        SleepTimerLabel.Text = AppText.Format("MinutesRemaining", _sleepTimerMinutes);
        _stateStore.SaveSleepTimer(_sleepTimerMinutes, _sleepTimerEndUtc);
    }

    private async Task ShareCatalogFeedbackAsync()
    {
        if (!await ChildSafety.RequireParentAsync(this)) return;
        var comment = await DisplayPromptAsync(
            AppText.Get("FeedbackTitle"),
            AppText.Get("FeedbackHelp"),
            AppText.Get("Continue"),
            AppText.Get("Cancel"),
            AppText.Get("OptionalComment"),
            maxLength: 500,
            keyboard: Keyboard.Text);
        if (comment is null)
        {
            return;
        }

        var ratings = _catalogWorlds
            .SelectMany(world => world.Tracks.Select(track => new { World = world, Track = track }))
            .SelectMany(item =>
            {
                var state = _stateStore.IsBlocked(item.World.Id, item.Track.Id)
                    ? "blocked"
                    : _stateStore.IsFavorite(item.World.Id, item.Track.Id)
                        ? "favorite"
                        : null;
                return state is null
                    ? []
                    : new[] { new CatalogFeedbackEntry(item.World.Id, item.World.Name, item.Track.Id, item.Track.Title, state) };
            })
            .Concat(_catalogWorlds.SelectMany(world => (world.ExternalReferences ?? []).SelectMany(candidate =>
            {
                var state = _stateStore.IsBlocked("preselection", candidate.Id) ? "blocked"
                    : _stateStore.IsFavorite("preselection", candidate.Id) ? "favorite" : null;
                return state is null ? [] : new[] { new CatalogFeedbackEntry(world.Id, world.Name, candidate.Id, candidate.Title, state) };
            })))
            .ToArray();

        if (ratings.Length == 0 && string.IsNullOrWhiteSpace(comment))
        {
            await DisplayAlertAsync(
                AppText.Get("NoFeedback"),
                AppText.Get("NoFeedbackHelp"),
                "OK");
            return;
        }

        var favoriteCount = ratings.Count(item => item.State == "favorite");
        var blockedCount = ratings.Count(item => item.State == "blocked");
        var confirmed = await DisplayAlertAsync(
            AppText.Get("PrepareEmail"),
            AppText.Format("FeedbackSummary", AppSupport.EmailAddress, favoriteCount, blockedCount,
                string.IsNullOrWhiteSpace(comment) ? "." : AppText.Get("WithComment")),
            AppText.Get("OpenEmail"),
            AppText.Get("Cancel"));
        if (!confirmed || !await ChildSafety.RequireParentAsync(this))
        {
            return;
        }

        if (!Email.Default.IsComposeSupported)
        {
            await DisplayAlertAsync(
                AppText.Get("NoEmailApp"),
                AppText.Format("NoEmailAppHelp", AppSupport.EmailAddress),
                "OK");
            return;
        }

        var report = new CatalogFeedbackReport(
            1,
            DateTimeOffset.UtcNow,
            AppInfo.Current.VersionString,
            DeviceInfo.Current.Platform.ToString(),
            BuiltInCatalog.SleepWorlds.SelectMany(world => world.Tracks).DistinctBy(track => track.Id).Count(),
            ratings,
            string.IsNullOrWhiteSpace(comment) ? null : comment.Trim());
        var json = JsonSerializer.Serialize(report, FeedbackJsonContext.Default.CatalogFeedbackReport);
        try
        {
            var sharingRoot = Path.Combine(FileSystem.CacheDirectory, "sharing-root");
            Directory.CreateDirectory(sharingRoot);
            var path = Path.Combine(sharingRoot, $"open-sleep-music-feedback-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json");
            await File.WriteAllTextAsync(path, json);
            var message = new EmailMessage
            {
                To = [AppSupport.EmailAddress],
                Subject = AppText.Get("FeedbackSubject"),
                Body = AppText.Get("FeedbackBody"),
                BodyFormat = EmailBodyFormat.PlainText,
                Attachments = [new EmailAttachment(path)]
            };
            if (!await ChildSafety.RequireParentAsync(this)) return;
            await Email.Default.ComposeAsync(message);
            StatusLabel.Text = AppText.Get("EmailOpened");
        }
        catch (Exception)
        {
            await DisplayAlertAsync(
                AppText.Get("EmailFailed"),
                AppText.Format("EmailFailedHelp", AppSupport.EmailAddress),
                "OK");
        }
    }

    private void UpdateNowPlayingDetails(bool isRestored = false)
    {
        if (_currentTrack is null)
        {
            return;
        }

        var order = _shuffleEnabled ? AppText.Get("Shuffle") : AppText.Get("InOrder");
        var repeat = _repeatMode == PlaybackRepeatMode.Track ? AppText.Get("RepeatTrack") : AppText.Get("RepeatCollection");
        var resume = isRestored && _resumePositionSeconds > 0
            ? AppText.Format("PausedAt", FormatTime(TimeSpan.FromSeconds(_resumePositionSeconds)))
            : string.Empty;
        NowPlayingDetailLabel.Text = $"{_currentTrack.Track.Creator} · {order} · {repeat}{resume}";
    }

    private void UpdateNextTrack()
    {
        _nextTrack = null;
        if (_currentTrack is null || _activeLibrary.Count == 0)
        {
            NextTrackLabel.Text = AppText.Get("NextTrackEmpty");
            return;
        }

        if (_repeatMode == PlaybackRepeatMode.Track)
        {
            _nextTrack = _currentTrack;
        }
        else if (_shuffleEnabled && _activeLibrary.Count > 1)
        {
            var currentIndex = _activeLibrary.IndexOf(_currentTrack);
            var nextIndex = currentIndex < 0
                ? 0
                : PlaybackQueue.ChooseDifferent(
                    _activeLibrary.Count,
                    currentIndex,
                    Random.Shared.Next(_activeLibrary.Count - 1));
            _nextTrack = _activeLibrary[nextIndex];
        }
        else
        {
            var currentIndex = _activeLibrary.IndexOf(_currentTrack);
            var nextIndex = currentIndex < 0 ? 0 : (currentIndex + 1) % _activeLibrary.Count;
            _nextTrack = _activeLibrary[nextIndex];
        }

        NextTrackLabel.Text = AppText.Format("NextTrack", _nextTrack.Track.Title);
    }

    private async Task OpenDownloadFolderAsync()
    {
        if (!await ChildSafety.RequireParentAsync(this)) return;
        try
        {
            Directory.CreateDirectory(_downloadRoot);
            if (OperatingSystem.IsWindows())
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"\"{_downloadRoot}\"",
                    UseShellExecute = true
                });
                return;
            }

            var opened = await Launcher.Default.OpenAsync(new Uri(_downloadRoot));
            if (!opened)
            {
                StatusLabel.Text = AppText.Format("DownloadFolder", _downloadRoot);
            }
        }
        catch (Exception)
        {
            StatusLabel.Text = AppText.Format("DownloadFolder", _downloadRoot);
        }
    }

    private bool UpdatePlaybackStatus()
    {
#if !ANDROID
        _backgroundPlayer.Tick();
#endif
        if (!_downloadInProgress && _statusHideAtUtc is { } hideAt && DateTimeOffset.UtcNow >= hideAt)
        {
            StatusLabel.IsVisible = false;
            DownloadProgress.IsVisible = false;
            _statusHideAtUtc = null;
        }
#if ANDROID
        var androidState = AndroidPlaybackBridge.Snapshot;
        if (!_isSeeking && androidState.TrackId is not null && androidState.Duration > TimeSpan.Zero)
        {
            if (_currentTrack is { } current)
                _resumePositionSeconds = androidState.ResumePositionFor(current.Track.Id, current.SleepWorld.Id, _resumePositionSeconds);
            PositionSlider.Maximum = androidState.Duration.TotalSeconds;
            PositionSlider.Value = androidState.Position.TotalSeconds;
            TimeLabel.Text = $"{FormatTime(androidState.Position)} / {FormatTime(androidState.Duration)}";
            PersistPlaybackSnapshot();
        }
#else
        if (!_isSeeking && _loadedTrackId is not null && CurrentMediaDuration() > TimeSpan.Zero)
        {
            var speed = _currentTrack?.Track.PlaybackSpeed ?? 1;
            var duration = PlaybackTimeline.Duration(CurrentMediaDuration(), speed, _currentTrack?.Track.StartOffsetMilliseconds ?? 0, _currentTrack?.Track.EndOffsetMilliseconds ?? 0);
            var position = PlaybackTimeline.ToPlaybackTime(Player.Position, speed, _currentTrack?.Track.StartOffsetMilliseconds ?? 0);
            if (position > duration) position = duration;
            _backgroundPlayer.UpdateEndFade(position, duration, VolumeSlider.Value);
            PositionSlider.Maximum = duration.TotalSeconds;
            PositionSlider.Value = Math.Min(position.TotalSeconds, duration.TotalSeconds);
            TimeLabel.Text = $"{FormatTime(position)} / {FormatTime(duration)}";

            var endOffset = _currentTrack?.Track.EndOffsetMilliseconds ?? 0;
            var reachedTrimmedEnd = endOffset > 0 && PlaybackTimeline.HasReachedEnd(Player.Position, CurrentMediaDuration(), endOffset);
            // A catalog estimate must not end an untrimmed recording early.
            var reachedEnd = reachedTrimmedEnd || (Player.Duration > TimeSpan.Zero
                && Player.Position >= Player.Duration - TimeSpan.FromMilliseconds(500));
            if (_shouldContinuePlayback
                && !_isTrackTransitioning
                && reachedEnd
                && (reachedTrimmedEnd || Player.CurrentState != MediaElementState.Playing))
            {
                OnMediaEnded(Player, EventArgs.Empty);
            }

            PersistPlaybackSnapshot();
        }
#endif

        if (_sleepTimer.ConsumeIfElapsed())
        {
            _shouldContinuePlayback = false;
#if ANDROID
            // The Android playback service owns its fade-out while the app is backgrounded.
#else
            _ = FadeOutAndPauseDesktopAsync();
#endif
            PlayPauseButton.Text = "▶";
            _sleepTimerEndUtc = null;
            SleepTimerLabel.Text = _sleepTimerMinutes <= 0 ? AppText.Get("Off") : AppText.Format("Minutes", _sleepTimerMinutes);
            _stateStore.SaveSleepTimer(_sleepTimerMinutes, null);
            PersistPlaybackSnapshot(force: true);
        }
        else if (_sleepTimer.IsActive)
        {
            SleepTimerLabel.Text = AppText.TimerRemaining(_sleepTimer.Remaining);
        }
        return true;
    }

    private void PersistPlaybackSnapshot(bool force = false)
    {
        if (_currentTrack is null)
        {
            return;
        }
        var currentTrack = _currentTrack;

        var now = DateTimeOffset.UtcNow;
        if (!force && now - _lastPlaybackSaveUtc < TimeSpan.FromSeconds(5))
        {
            return;
        }

        var position = _loadedTrackId is null
            ? _resumePositionSeconds
#if ANDROID
            : AndroidPlaybackBridge.Snapshot.ResumePositionFor(currentTrack.Track.Id, currentTrack.SleepWorld.Id, _resumePositionSeconds);
#else
            : PlaybackTimeline.ToPlaybackTime(Player.Position, currentTrack.Track.PlaybackSpeed, currentTrack.Track.StartOffsetMilliseconds).TotalSeconds;
#endif
        _stateStore.SavePlayback(currentTrack.Track.Id, position, currentTrack.SleepWorld.Id);
        _lastPlaybackSaveUtc = now;
    }

    private void StopAndClearPlayback()
    {
        _shouldContinuePlayback = false;
#if ANDROID
        AndroidPlaybackBridge.Stop();
#else
        CancelDesktopManualFade();
        CancelDesktopSleepFade();
        Player.Stop();
        Player.Source = null;
        _backgroundPlayer.Stop();
#endif
        _loadedTrackId = null;
        _currentTrack = null;
        _playbackQueue.ClearPlayback();
        _nextTrack = null;
        _resumePositionSeconds = 0;
        NowPlayingLabel.Text = AppText.Get("NoTrack");
        NowPlayingDetailLabel.Text = AppText.Pick("Themensammlung auswählen oder einen Titel anklicken.", "Select a collection or tap a track.");
        NextTrackLabel.Text = AppText.Get("NextTrackEmpty");
        PositionSlider.Maximum = 1;
        PositionSlider.Value = 0;
        TimeLabel.Text = "0:00 / 0:00";
        PlayPauseButton.Text = "▶";
        UpdateWorldPlaybackState(false);
        _stateStore.ClearPlayback();
        SetPlaybackControlsEnabled(_visibleLibrary.Count > 0);
    }

#if !ANDROID
    private void ApplyDesktopVolume()
    {
        var factor = _manualFade.Factor * _sleepFadeFactor;
        Player.Volume = PlaybackVolume.ApplyGain(VolumeSlider.Value, _currentTrack?.Track.VolumeGain ?? 1) * factor;
        _backgroundPlayer.SetVolume(VolumeSlider.Value, factor);
    }

    private void PlayDesktop()
    {
        ApplyDesktopVolume();
        Player.Play();
        // A same-track seek/resume need not raise another Playing state event.
        if (Player.CurrentState == MediaElementState.Playing) StartPendingDesktopFadeIn();
    }

    private void StartPendingDesktopFadeIn()
    {
        if (!_manualFadeInPending || !_shouldContinuePlayback) return;
        _manualFadeInPending = false;
        _manualFade.FadeIn();
        StartDesktopManualFadeTimer();
    }

    private void StartDesktopManualFadeTimer()
    {
        if (_manualFadeTimer is null)
        {
            _manualFadeTimer = Dispatcher.CreateTimer();
            _manualFadeTimer.Interval = TimeSpan.FromMilliseconds(20);
            _manualFadeTimer.IsRepeating = true;
            _manualFadeTimer.Tick += (_, _) =>
            {
                var pause = _manualFade.Advance();
                ApplyDesktopVolume();
                if (pause)
                {
                    Player.Pause();
                    _backgroundPlayer.SetPlaying(false);
                    PersistPlaybackSnapshot(force: true);
                    CancelDesktopManualFade();
                }
                if (!_manualFade.IsActive) _manualFadeTimer.Stop();
            };
        }
        ApplyDesktopVolume();
        _manualFadeTimer.Start();
    }

    private void CancelDesktopManualFade(double factor = 1)
    {
        _manualFadeTimer?.Stop();
        _manualFade.Reset(factor);
        _manualFadeInPending = false;
        ApplyDesktopVolume();
    }

    private void CancelDesktopSleepFade()
    {
        _sleepFadeCancellation?.Cancel();
        _sleepFadeCancellation?.Dispose();
        _sleepFadeCancellation = null;
        _sleepFadeFactor = 1;
        ApplyDesktopVolume();
    }

    private async Task FadeOutAndPauseDesktopAsync()
    {
        // A user pause already in progress finishes its shorter manual fade.
        if (_manualFade.IsPausing) return;
        CancelDesktopManualFade(_manualFade.Factor);
        _sleepFadeCancellation?.Cancel();
        _sleepFadeCancellation?.Dispose();
        _sleepFadeCancellation = new CancellationTokenSource();
        var token = _sleepFadeCancellation.Token;
        try
        {
            const int steps = 30;
            for (var step = 1; step <= steps; step++)
            {
                token.ThrowIfCancellationRequested();
                _sleepFadeFactor = 1 - step / (double)steps;
                ApplyDesktopVolume();
                await Task.Delay(TimeSpan.FromMilliseconds(100), token);
            }
            token.ThrowIfCancellationRequested();
            Player.Pause();
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (!token.IsCancellationRequested)
            {
                _sleepFadeFactor = 1;
                _manualFade.Reset();
                ApplyDesktopVolume();
            }
        }
    }
#endif

#if ANDROID
    private async void OnAndroidOpenCurrentRequested(object? sender, EventArgs e) =>
        await OpenRequestedAndroidPlaybackAsync();

    private async Task OpenRequestedAndroidPlaybackAsync()
    {
        var trackId = AndroidPlaybackBridge.PeekOpenCurrentTrackId();
        if (trackId is null) return;

        var track = FindPlaybackTrack(trackId, AndroidPlaybackBridge.Snapshot.WorldId);
        if (track is null || !AndroidPlaybackBridge.ConsumeOpenCurrentRequest(trackId)) return;

        ApplyAndroidSnapshot(AndroidPlaybackBridge.Snapshot);
        var matchingPageIndex = Navigation.ModalStack
            .Select((page, index) => (page, index))
            .Where(item => item.page is ImmersivePlayerPage player && player.WorldId == track.SleepWorld.Id)
            .Select(item => item.index)
            .DefaultIfEmpty(-1)
            .Last();

        if (matchingPageIndex >= 0)
        {
            while (Navigation.ModalStack.Count - 1 > matchingPageIndex)
            {
                await Navigation.PopModalAsync(false);
            }
            return;
        }

        while (Navigation.ModalStack.Count > 0)
        {
            await Navigation.PopModalAsync(false);
        }
        await Navigation.PushModalAsync(new ImmersivePlayerPage(this, track.SleepWorld.Id), false);
    }

    private void UpdateAndroidSettings() => AndroidPlaybackBridge.UpdateSettings(
        _shuffleEnabled,
        _repeatMode == PlaybackRepeatMode.Track,
        VolumeSlider.Value,
        _sleepTimerEndUtc);

    private void OnAndroidPlaybackStateChanged(object? sender, PlaybackSnapshot snapshot) =>
        ApplyAndroidSnapshot(snapshot);

    private void ApplyAndroidSnapshot(PlaybackSnapshot snapshot)
    {
        if (snapshot.TrackId is null)
        {
            UpdateWorldPlaybackState(false);
            return;
        }
        var track = FindPlaybackTrack(snapshot.TrackId, snapshot.WorldId);
        if (track is not null && (_currentTrack?.Track.Id != snapshot.TrackId
            || _currentTrack?.SleepWorld.Id != track.SleepWorld.Id))
        {
            _shuffleEnabled = _stateStore.LoadShuffle(track.SleepWorld);
            if (_playbackQueue.ActiveWorldId != track.SleepWorld.Id)
                _playbackQueue.Activate(track.SleepWorld.Id, GetPlayableTracks(track.SleepWorld.Id));
            _currentTrack = track;
            _loadedTrackId = snapshot.TrackId;
            NowPlayingLabel.Text = track.Track.Title;
            UpdateNowPlayingDetails();
            UpdateNextTrack();
        }
        _shouldContinuePlayback = snapshot.IsPlaybackRequested;
        if (_currentTrack is { } current)
            _resumePositionSeconds = snapshot.ResumePositionFor(current.Track.Id, current.SleepWorld.Id, _resumePositionSeconds);
        PlayPauseButton.Text = snapshot.IsPlaybackRequested ? "⏸" : "▶";
        UpdateWorldPlaybackState(snapshot.IsPlaybackRequested);
        if (snapshot.Error is not null)
        {
            StatusLabel.Text = AppText.Pick("Dieser Titel konnte nicht wiedergegeben werden; der nächste Titel wird geöffnet.", "This track could not be played; opening the next track.");
        }
    }
#endif

    private static string FormatTime(TimeSpan value) =>
        value.TotalHours >= 1 ? value.ToString(@"h\:mm\:ss") : value.ToString(@"m\:ss");
}

internal sealed class SleepWorldCard(SleepWorld world) : INotifyPropertyChanged
{
    private int _downloadedCount;
    private long _sizeBytes;
    private bool _isLibraryChecked;
    private bool _libraryCheckFailed;
    private bool _isDownloading;
    private bool _isPlaying;
    private bool _isSelected;

    public SleepWorld World { get; } = world;
    public string DisplayName => AppText.WorldName(World.Id, World.Name);
    public string DisplayDescription => AppText.WorldDescription(World.Id, World.Description);

    public int DownloadedCount => _downloadedCount;
    public long SizeBytes => _sizeBytes;
    public bool IsLibraryChecked => _isLibraryChecked;

    public bool HasDownloads => DownloadedCount > 0;

    public bool HasTracks => World.Tracks.Count > 0;

    public bool HasResearchReferences => BuildChannel.IsPreview && World.ExternalReferences is { Count: > 0 };

    public bool CanShowResearchReferences => HasResearchReferences && !ChildSafety.Control.IsLocked;
    public bool CanUseAction => HasTracks && (IsLibraryChecked || _libraryCheckFailed)
        && (!ChildSafety.Control.IsLocked || HasDownloads);
    public void RefreshChildSafety()
    {
        OnPropertyChanged(nameof(CanShowResearchReferences));
        OnPropertyChanged(nameof(CanUseAction));
        OnPropertyChanged(nameof(ActionText));
    }

    public string ResearchReferencesText => AppText.Pick("Quellen probehören ↗", "Audition sources ↗");

    private bool _backgroundsReady = true;
    public bool IsComplete => IsLibraryChecked && World.Tracks.Count > 0 && DownloadedCount == World.Tracks.Count && _backgroundsReady;

    public bool IsDownloading => _isDownloading;

    public bool IsPlaying => _isPlaying;

    public bool IsSelected => _isSelected;

    public string ActionText => !HasTracks
        ? AppText.Pick("Noch keine Titel", "No tracks yet")
        : !IsLibraryChecked
        ? _libraryCheckFailed
            ? AppText.Pick("Erneut prüfen", "Retry check")
            : AppText.Pick("Sammlung wird geprüft …", "Checking collection …")
        : IsDownloading
        ? AppText.Pick("Download abbrechen", "Cancel download")
        : IsPlaying
        ? $"⏸ {AppText.Pick("Pausieren", "Pause")}"
        : IsComplete || ChildSafety.Control.IsLocked && HasDownloads
        ? $"▶ {AppText.Get("Play")}"
        : DownloadedCount == 0
            ? AppText.Get("Download")
            : AppText.IsGerman ? $"Vervollständigen ({DownloadedCount}/{World.Tracks.Count})" : $"Complete ({DownloadedCount}/{World.Tracks.Count})";

    public string StatusText => HasResearchReferences
        ? AppText.Pick($"{World.ExternalReferences!.Count} externe Hörreferenzen", $"{World.ExternalReferences!.Count} external listening references")
        : !HasTracks
        ? AppText.Pick("Kandidaten werden vorbereitet", "Candidates are being prepared")
        : !IsLibraryChecked
        ? _libraryCheckFailed
            ? AppText.Pick("Downloads konnten nicht geprüft werden", "Downloads could not be checked")
            : AppText.Pick("Lokaler Bestand wird geprüft", "Checking local library")
        : DownloadedCount == 0
        ? (AppText.IsGerman ? "Nicht heruntergeladen" : "Not downloaded")
        : IsComplete
            ? (AppText.IsGerman ? $"Vollständig · {DownloadedCount} Titel · {FormatSize(SizeBytes)}" : $"Complete · {DownloadedCount} tracks · {FormatSize(SizeBytes)}")
            : (AppText.IsGerman ? $"{DownloadedCount} von {World.Tracks.Count} Titeln · {FormatSize(SizeBytes)}" : $"{DownloadedCount} of {World.Tracks.Count} tracks · {FormatSize(SizeBytes)}");

    public event PropertyChangedEventHandler? PropertyChanged;

    public void BeginLibraryCheck()
    {
        if (IsLibraryChecked) return;
        _libraryCheckFailed = false;
        NotifyStatusChanged(nameof(IsLibraryChecked));
    }

    public void SetLibraryCheckFailed()
    {
        if (IsLibraryChecked) return;
        _libraryCheckFailed = true;
        NotifyStatusChanged(nameof(IsLibraryChecked));
    }

    public void SetLibraryStatus(int count, long sizeBytes, bool backgroundsReady)
    {
        // Publish a complete scan result together, including background readiness.
        _downloadedCount = count;
        _sizeBytes = sizeBytes;
        _backgroundsReady = backgroundsReady;
        _libraryCheckFailed = false;
        _isLibraryChecked = true;
        OnPropertyChanged(nameof(DownloadedCount));
        OnPropertyChanged(nameof(SizeBytes));
        NotifyStatusChanged(nameof(IsLibraryChecked));
    }

    public void SetDownloadInProgress(bool isDownloading)
    {
        if (_isDownloading == isDownloading)
        {
            return;
        }

        _isDownloading = isDownloading;
        OnPropertyChanged(nameof(IsDownloading));
        OnPropertyChanged(nameof(ActionText));
    }

    public void SetPlaying(bool isPlaying)
    {
        if (_isPlaying == isPlaying)
        {
            return;
        }

        _isPlaying = isPlaying;
        OnPropertyChanged(nameof(IsPlaying));
        OnPropertyChanged(nameof(ActionText));
    }

    public void SetSelected(bool isSelected)
    {
        if (_isSelected == isSelected) return;
        _isSelected = isSelected;
        OnPropertyChanged(nameof(IsSelected));
    }

    private void NotifyStatusChanged([CallerMemberName] string? propertyName = null)
    {
        OnPropertyChanged(propertyName);
        OnPropertyChanged(nameof(HasDownloads));
        OnPropertyChanged(nameof(CanUseAction));
        OnPropertyChanged(nameof(IsComplete));
        OnPropertyChanged(nameof(ActionText));
        OnPropertyChanged(nameof(StatusText));
    }

    private void OnPropertyChanged(string? propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private static string FormatSize(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB"];
        var value = (double)bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        return $"{value:0.#} {units[unit]}";
    }
}

internal sealed record LibraryTrackItem(LocalLibraryTrack LocalTrack, bool IsFavorite, bool IsBlocked)
{
    public string FavoriteGlyph => IsFavorite ? "★" : "☆";
    public Color FavoriteColor => IsFavorite ? Color.FromArgb("#F4C95D") : Color.FromArgb("#9E9AAF");
    public double Opacity => IsBlocked ? 0.45 : 1;
}

internal static class LibraryTrackListExtensions
{
    public static int IndexOf(this IReadOnlyList<LocalLibraryTrack> tracks, LocalLibraryTrack track)
    {
        for (var index = 0; index < tracks.Count; index++)
        {
            if (tracks[index] == track)
            {
                return index;
            }
        }
        return -1;
    }
}
