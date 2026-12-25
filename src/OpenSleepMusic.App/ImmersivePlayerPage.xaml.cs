using OpenSleepMusic.App.Localization;
using OpenSleepMusic.App.Playback;
using OpenSleepMusic.App.Visuals;
using OpenSleepMusic.Core.Catalog;

namespace OpenSleepMusic.App;

public partial class ImmersivePlayerPage : ContentPage
{
    private const double BackgroundArtworkOpacity = 0.62;
    private readonly MainPage _owner;
    private readonly string _worldId;
    private bool _seeking;
    private bool _controlsVisible = true;

    internal string WorldId => _worldId;
    private bool _animateBack;
    private bool _fadeBackgroundBack;
    private bool _driftSongMotifBack;
    private int _backgroundTransitionVersion;
    private int _songMotifTransitionVersion;
    private string? _artworkRequestKey;
    private string? _backgroundImageKey;
    private string? _songMotifImageKey;
    private CancellationTokenSource? _artworkCancellation;
    private readonly VolumeOverlayView _volumeOverlay;
    private readonly IDispatcherTimer _refreshTimer;
    private PlaybackVisualTheme? _theme;

    internal ImmersivePlayerPage(MainPage owner, string worldId, bool showControls = true)
    {
        InitializeComponent();
        _owner = owner;
        _worldId = worldId;
        SetControlsVisible(showControls);
        ApplyTheme(PlaybackVisualCatalog.For(worldId, null));
        _volumeOverlay = new VolumeOverlayView();
        Scene.Add(_volumeOverlay);
        _refreshTimer = Dispatcher.CreateTimer();
        _refreshTimer.Interval = TimeSpan.FromMilliseconds(500);
        _refreshTimer.IsRepeating = true;
        Loaded += (_, _) => { UpdateFullscreen(true); StartRefreshing(); };
        Unloaded += (_, _) => { UpdateFullscreen(false); StopRefreshing(); };
        SizeChanged += (_, _) => ApplyResponsiveLayout();
    }

    private void ApplyResponsiveLayout()
    {
        if (Width <= 0 || Height <= 0) return;
        var landscape = Width > Height;
        BackgroundArtworkImage.Rotation = landscape ? 0 : 90;
        BackgroundArtworkImage.WidthRequest = landscape ? Width : Height;
        BackgroundArtworkImage.HeightRequest = landscape ? Height : Width;
        TopBar.RowDefinitions.Clear();
        if (landscape)
        {
            TopBar.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetRow(TitleLabel, 0);
            Grid.SetColumn(TitleLabel, 2);
            Grid.SetColumnSpan(TitleLabel, 1);
            TopBar.RowSpacing = 0;
        }
        else
        {
            TopBar.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            TopBar.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetRow(TitleLabel, 1);
            Grid.SetColumn(TitleLabel, 0);
            Grid.SetColumnSpan(TitleLabel, 6);
            TopBar.RowSpacing = 8;
        }
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        UpdateFullscreen(true);
        StartRefreshing();
    }

    protected override void OnDisappearing()
    {
        UpdateFullscreen(false);
        StopRefreshing();
        base.OnDisappearing();
    }

    protected override void OnNavigatedTo(NavigatedToEventArgs args)
    {
        base.OnNavigatedTo(args);
        UpdateFullscreen(true);
    }

    partial void UpdateFullscreen(bool enabled);

    private void StartRefreshing()
    {
        if (!IsLoaded || _refreshTimer.IsRunning) return;
        _refreshTimer.Tick += OnRefreshTick;
        _refreshTimer.Start();
        RefreshState();
        StartAmbientAnimations();
    }

    private void StopRefreshing()
    {
        _refreshTimer.Stop();
        _refreshTimer.Tick -= OnRefreshTick;
        StopAmbientAnimations();
    }

    private void OnRefreshTick(object? sender, EventArgs e) => RefreshState();

    private void RefreshState()
    {
        if (!IsLoaded) return;
        var state = _owner.GetImmersiveState(_worldId);
        var theme = PlaybackVisualCatalog.For(state.WorldId, state.TrackId);
        if (theme != _theme)
        {
            ApplyTheme(theme);
            if (IsLoaded)
            {
                StopAmbientAnimations();
                StartAmbientAnimations();
            }
        }
        RequestArtwork(state.Track, theme.MotifAsset);
        TitleLabel.Text = state.Title ?? AppText.Get("NoTrack");
        var allBlocked = _owner.AreAllTracksBlocked(_worldId);
        BlockedCollectionPanel.IsVisible = allBlocked;
        BlockedCollectionLabel.Text = AppText.Pick(
            "Alle Titel dieser Sammlung sind blockiert.", "All tracks in this collection are blocked.");
        UnblockTrackListButton.Text = AppText.Pick("Titelliste öffnen", "Open track list");
        PlayButton.IsEnabled = FloatingPlayButton.IsEnabled = !allBlocked;
        FavoriteButton.IsEnabled = state.TrackId is not null;
        BlockButton.IsEnabled = state.TrackId is not null;
        PositionSlider.IsEnabled = state.TrackId is not null;
        FavoriteButton.Text = state.IsFavorite ? "★" : "☆";
        BlockButton.Text = state.IsBlocked ? "🚫" : "⊘";
        BlockButton.TextColor = state.IsBlocked ? Color.FromArgb("#FFB0C8") : Colors.White;
        SemanticProperties.SetDescription(
            BlockButton,
            state.IsBlocked
                ? AppText.Pick("Aktueller Titel ist blockiert", "Current track is blocked")
                : AppText.Pick("Aktuellen Titel blockieren", "Block current track"));
        PlayButton.Text = FloatingPlayButton.Text = state.IsPlaying ? "Ⅱ" : "▶︎";
        RepeatButton.Text = state.RepeatTrack ? "↻¹" : "↻";
        RepeatButton.TextColor = state.RepeatTrack ? Color.FromArgb("#AFA7FF") : Color.FromArgb("#C9C5D8");
        SemanticProperties.SetDescription(
            RepeatButton,
            state.RepeatTrack
                ? AppText.Pick("Wiederholung: einzelner Titel", "Repeat: single track")
                : AppText.Pick("Wiederholung: Themensammlung", "Repeat: collection"));
        TimerButton.Text = "Zzz";
        TimerButton.TextColor = state.IsSleepTimerActive
            ? Color.FromArgb("#AFA7FF")
            : Color.FromArgb("#C9C5D8");
        SemanticProperties.SetDescription(
            TimerButton,
            AppText.Pick($"Schlaftimer: {state.TimerText}", $"Sleep timer: {state.TimerText}"));
        SemanticProperties.SetDescription(
            TrackListButton,
            AppText.Pick("Titelliste öffnen", "Open track list"));
        if (!_seeking)
        {
            PositionSlider.Maximum = Math.Max(1, state.Duration.TotalSeconds);
            PositionSlider.Value = Math.Clamp(state.Position.TotalSeconds, 0, PositionSlider.Maximum);
        }
        PositionLabel.Text = FormatTime(state.Position);
        DurationLabel.Text = FormatTime(state.Duration);
    }

    private void ApplyTheme(PlaybackVisualTheme theme)
    {
        _theme = theme;
        Scene.BackgroundColor = Color.FromArgb(theme.StartColor);
        BackgroundColor = Color.FromArgb(theme.StartColor);
        AmbientBackground.Color = Color.FromArgb(theme.StartColor);
    }

    private async Task TransitionBackgroundAsync(ImageSource? source, string imageKey)
    {
        if (_backgroundImageKey == imageKey) return;
        _backgroundImageKey = imageKey;
        var version = ++_backgroundTransitionVersion;
        await BackgroundArtworkImage.FadeToAsync(0, 250, Easing.SinInOut);
        if (version != _backgroundTransitionVersion) return;
        if (!IsLoaded) { _backgroundImageKey = null; return; }
        BackgroundArtworkImage.Source = source;
        BackgroundArtworkImage.IsVisible = source is not null;
        if (source is not null)
        {
            await BackgroundArtworkImage.FadeToAsync(BackgroundArtworkOpacity, 650, Easing.SinInOut);
            if (version == _backgroundTransitionVersion) StartBackgroundFade();
        }
    }

    private void RequestArtwork(AudioTrack? track, string fallbackAsset)
    {
        var selectedArtwork = track is null ? null : CollectionArtwork.ForCollection(track, _worldId);
        var key = selectedArtwork is null
            ? $"fallback:{fallbackAsset}"
            : $"{_worldId}:{selectedArtwork.Id}:{selectedArtwork.ArtworkSha256}:{selectedArtwork.SongMotifSha256}:{selectedArtwork.FallbackMotifSha256}";
        if (_artworkRequestKey == key) return;
        _artworkRequestKey = key;
        _artworkCancellation?.Cancel();
        _artworkCancellation?.Dispose();
        _artworkCancellation = new CancellationTokenSource();
        if (track is null)
        {
            _ = TransitionBackgroundAsync(null, "none");
            _ = TransitionSongMotifAsync(ImageSource.FromFile(fallbackAsset), $"asset:{fallbackAsset}");
            return;
        }
        _ = LoadArtworkAsync(track, fallbackAsset, key, _artworkCancellation.Token);
    }

    private async Task LoadArtworkAsync(AudioTrack track, string fallbackAsset, string key, CancellationToken cancellationToken)
    {
        try
        {
            var artwork = await _owner.GetArtworkAsync(track, _worldId, cancellationToken);
            if (cancellationToken.IsCancellationRequested || key != _artworkRequestKey) return;
            var background = artwork.BackgroundPath is null
                ? (Source: (ImageSource?)null, Key: "none")
                : await LoadCachedImageSourceAsync(artwork.BackgroundPath, cancellationToken);
            var motifPath = artwork.SongMotifPath ?? artwork.FallbackMotifPath;
            var motif = motifPath is null
                ? (Source: (ImageSource?)ImageSource.FromFile(fallbackAsset), Key: $"asset:{fallbackAsset}")
                : await LoadCachedImageSourceAsync(motifPath, cancellationToken);
            if (cancellationToken.IsCancellationRequested || key != _artworkRequestKey) return;
            await Task.WhenAll(
                TransitionBackgroundAsync(background.Source, background.Key),
                TransitionSongMotifAsync(motif.Source, motif.Key));
        }
        catch (OperationCanceledException) { }
    }

    private async Task TransitionSongMotifAsync(ImageSource? source, string imageKey)
    {
        if (_songMotifImageKey == imageKey) return;
        _songMotifImageKey = imageKey;
        var version = ++_songMotifTransitionVersion;
        await SongMotifImage.FadeToAsync(0, 250, Easing.SinInOut);
        if (version != _songMotifTransitionVersion) return;
        if (!IsLoaded) { _songMotifImageKey = null; return; }
        SongMotifImage.Source = source;
        SongMotifImage.IsVisible = source is not null;
        if (source is not null)
        {
            await SongMotifImage.FadeToAsync(0.78, 650, Easing.SinInOut);
            if (version == _songMotifTransitionVersion) StartSongMotifDrift();
        }
    }

    private static async Task<(ImageSource? Source, string Key)> LoadCachedImageSourceAsync(string path, CancellationToken cancellationToken)
    {
        var bytes = await File.ReadAllBytesAsync(path, cancellationToken);
        // Compare the resolved image bytes, including manifest overrides and fallback files.
        var key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
        return (ImageSource.FromStream(() => new MemoryStream(bytes, writable: false)), key);
    }

    private void StartAmbientAnimations()
    {
        if (!IsLoaded || _owner.ReducedMotion) return;
        StartColorAnimation();
        StartBackgroundFade();
        StartSongMotifDrift();
    }

    private void StartColorAnimation()
    {
        if (!IsLoaded || _owner.ReducedMotion) return;
        if (_theme is null) return;
        var from = Color.FromArgb(_animateBack ? _theme.EndColor : _theme.StartColor);
        var to = Color.FromArgb(_animateBack ? _theme.StartColor : _theme.EndColor);
        AmbientBackground.Animate("ambient-color", value => AmbientBackground.Color = Interpolate(from, to, value), 50,
            (uint)_theme.ColorPhaseDuration.TotalMilliseconds, Easing.SinInOut, (_, cancelled) =>
        {
            if (cancelled) return;
            _animateBack = !_animateBack;
            StartColorAnimation();
        });
    }

    private void StartBackgroundFade()
    {
        if (!IsLoaded || _owner.ReducedMotion || !BackgroundArtworkImage.IsVisible
            || _theme?.MotifFadeDuration is not { } duration) return;
        var from = _fadeBackgroundBack ? _theme.MotifMinimumOpacity : BackgroundArtworkOpacity;
        var to = _fadeBackgroundBack ? BackgroundArtworkOpacity : _theme.MotifMinimumOpacity;
        BackgroundArtworkImage.Animate("ambient-motif", value => BackgroundArtworkImage.Opacity = from + ((to - from) * value), 50,
            (uint)duration.TotalMilliseconds, Easing.SinInOut, (_, cancelled) =>
        {
            if (cancelled) return;
            _fadeBackgroundBack = !_fadeBackgroundBack;
            StartBackgroundFade();
        });
    }

    private void StopAmbientAnimations()
    {
        AmbientBackground.AbortAnimation("ambient-color");
        BackgroundArtworkImage.AbortAnimation("ambient-motif");
        SongMotifImage.AbortAnimation("ambient-song-motif");
        SongMotifImage.TranslationY = 0;
    }

    private void StartSongMotifDrift()
    {
        SongMotifImage.AbortAnimation("ambient-song-motif");
        if (!IsLoaded || _owner.ReducedMotion || !SongMotifImage.IsVisible) return;
        var from = _driftSongMotifBack ? -3d : 3d;
        var to = _driftSongMotifBack ? 3d : -3d;
        SongMotifImage.Animate(
            "ambient-song-motif",
            value => SongMotifImage.TranslationY = from + ((to - from) * value),
            50,
            12_000,
            Easing.SinInOut,
            (_, cancelled) =>
            {
                if (cancelled) return;
                _driftSongMotifBack = !_driftSongMotifBack;
                StartSongMotifDrift();
            });
    }

    private void OnSceneTapped(object? sender, TappedEventArgs e)
    {
        if (VolumeButton.IsVisible && e.GetPosition(VolumeButton) is { } buttonPoint &&
            new Rect(0, 0, VolumeButton.Width, VolumeButton.Height).Contains(buttonPoint)) return;
        if (_volumeOverlay.IsVisible)
        {
            if (e.GetPosition(_volumeOverlay) is { } overlayPoint &&
                !new Rect(0, 0, _volumeOverlay.Width, _volumeOverlay.Height).Contains(overlayPoint))
                _volumeOverlay.Hide();
            return;
        }
        SetControlsVisible(!_controlsVisible);
    }

    private void SetControlsVisible(bool visible)
    {
        _controlsVisible = visible;
        foreach (var button in TopBar.Children.OfType<Button>())
            button.IsVisible = _controlsVisible;
        TransportControls.IsVisible = _controlsVisible;
        FloatingPlayButton.IsVisible = !_controlsVisible;
    }

    private async void OnBackClicked(object? sender, EventArgs e) => await Navigation.PopModalAsync();
    private void OnPlayClicked(object? sender, EventArgs e) { _owner.ImmersiveTogglePlayback(_worldId); RefreshState(); }
    private void OnPreviousClicked(object? sender, EventArgs e) => _owner.ImmersiveMove(_worldId, -1);
    private void OnNextClicked(object? sender, EventArgs e) => _owner.ImmersiveMove(_worldId, 1);
    private void OnFavoriteClicked(object? sender, EventArgs e) { _owner.ImmersiveToggleFavorite(_worldId); RefreshState(); }
    private void OnBlockClicked(object? sender, EventArgs e) { _owner.ImmersiveToggleBlocked(_worldId); RefreshState(); }
    private void OnVolumeClicked(object? sender, EventArgs e) => _volumeOverlay.Toggle();
    private async void OnTrackListClicked(object? sender, EventArgs e) =>
        await _owner.OpenImmersiveCollectionTracksAsync(_worldId);
    private async void OnTitleTapped(object? sender, TappedEventArgs e) => await _owner.OpenCurrentTrackDetailsAsync(_worldId);
    private async void OnRepeatClicked(object? sender, EventArgs e) { await _owner.ChooseRepeatModeAsync(); RefreshState(); }
    private async void OnTimerClicked(object? sender, EventArgs e) { await _owner.ChooseSleepTimerAsync(); RefreshState(); }
    private void OnSeekStarted(object? sender, EventArgs e) => _seeking = true;
    private void OnSeekCompleted(object? sender, EventArgs e) { _seeking = false; _owner.ImmersiveSeek(_worldId, PositionSlider.Value); }
    private static Color Interpolate(Color a, Color b, double value) => Color.FromRgba(
        a.Red + (b.Red - a.Red) * value, a.Green + (b.Green - a.Green) * value,
        a.Blue + (b.Blue - a.Blue) * value, 1);
    private static string FormatTime(TimeSpan value) => value.TotalHours >= 1 ? value.ToString(@"h\:mm\:ss") : value.ToString(@"m\:ss");
}

internal sealed record ImmersivePlayerState(string? TrackId, string? WorldId, string? Title, bool IsPlaying, bool IsFavorite, bool IsBlocked, bool RepeatTrack, bool IsSleepTimerActive, string TimerText, TimeSpan Position, TimeSpan Duration, AudioTrack? Track);

internal sealed record PlaybackArtworkPaths(
    string? BackgroundPath,
    string? SongMotifPath,
    string? FallbackMotifPath);
