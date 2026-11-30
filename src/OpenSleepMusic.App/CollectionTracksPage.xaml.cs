using OpenSleepMusic.Core.Library;
using OpenSleepMusic.Core.Catalog;
using OpenSleepMusic.Core.Playback;
using OpenSleepMusic.App.Localization;
using OpenSleepMusic.App.Navigation;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace OpenSleepMusic.App;

public partial class CollectionTracksPage : ContentPage
{
    private readonly SleepWorld _world;
    private readonly IReadOnlyList<LocalLibraryTrack> _tracks;
    private readonly AppStateStore _stateStore;
    private readonly IReadOnlyList<SleepWorld> _catalog;

    private readonly Func<LocalLibraryTrack, Task> _playRequested;
    private readonly ModalPlaybackNavigation _playbackNavigation = new();
    private readonly IReadOnlyList<CollectionTrackListItem> _items;
    internal string WorldId => _world.Id;
    internal bool ContainsCatalogOnlyTracks => _items.Any(item => !item.IsDownloaded);
    internal event EventHandler<LocalLibraryTrack>? PreferenceChanged;
    internal event EventHandler? PlaybackFilterChanged;

    internal CollectionTracksPage(SleepWorld world, IReadOnlyList<LocalLibraryTrack> tracks, AppStateStore stateStore,
        Func<LocalLibraryTrack, Task> playRequested, IReadOnlyList<SleepWorld> catalog)
    {
        InitializeComponent();
        TitleLabel.Text = AppText.WorldName(world.Id, world.Name);
        _world = world;
        _tracks = tracks;
        _stateStore = stateStore;
        _catalog = catalog;
        _playRequested = playRequested;
        var downloadsById = tracks.ToDictionary(track => track.Track.Id);
        var visibleTracks = ChildSafety.Control.IsLocked ? tracks.Select(track => track.Track) : world.Tracks;
        _items = visibleTracks.Select(track => new CollectionTrackListItem(track, downloadsById.GetValueOrDefault(track.Id))).ToArray();
        TracksView.ItemsSource = _items;
        FavoritesModeButton.IsVisible = tracks.Count > 0;
        SemanticProperties.SetDescription(CloseButton, AppText.Pick("Titelliste schließen", "Close track list"));
        RefreshItemStates();
    }

    private async void OnCloseClicked(object? sender, EventArgs e)
    {
        if (!_playbackNavigation.IsOpening) await Navigation.PopModalAsync();
    }

    private async void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_playbackNavigation.IsOpening || e.CurrentSelection.FirstOrDefault() is not CollectionTrackListItem item) return;
        TracksView.SelectedItem = null;
        if (item.LocalTrack is not { } track)
        {
            await OpenDetailsAsync(item);
            return;
        }
        if (item.IsBlocked)
        {
            await DisplayAlertAsync(AppText.IsGerman ? "Titel blockiert" : "Track blocked", AppText.IsGerman ? "Die Blockierung kann über die Titelinformationen aufgehoben werden." : "You can unblock it in track information.", "OK");
            return;
        }
        try
        {
            await _playbackNavigation.OpenAsync(
                () => Task.CompletedTask,
                () => _playRequested(track));
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception);
            await Shell.Current.DisplayAlertAsync(AppText.Get("Play"),
                AppText.Pick("Der Player konnte nicht geöffnet werden. Bitte erneut versuchen.",
                    "The player could not be opened. Please try again."), AppText.Get("Close"));
        }
    }

    private void OnFavoriteClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: CollectionTrackListItem { LocalTrack: { } track } item }) return;
        _stateStore.SetFavorite(WorldId, track.Track.Id, !item.IsFavorite);
        RefreshItemStates();
        PreferenceChanged?.Invoke(this, track);
    }

    private async void OnDetailsClicked(object? sender, EventArgs e)
    {
        if (_playbackNavigation.IsOpening) return;
        if (sender is not Button { CommandParameter: CollectionTrackListItem item }) return;
        await OpenDetailsAsync(item);
    }

    private Task OpenDetailsAsync(CollectionTrackListItem item)
    {
        if (!ChildSafety.Control.IsCollectionVisible(WorldId, item.IsDownloaded)) return Task.CompletedTask;
        var page = new TrackDetailsPage(item.Track, _world, _stateStore, _catalog, item.LocalTrack?.FilePath);
        if (item.LocalTrack is { } track)
        {
            page.PreferenceChanged += (_, _) =>
            {
                RefreshItemStates();
                PreferenceChanged?.Invoke(this, track);
            };
        }
        return Navigation.PushModalAsync(page);
    }

    private void OnFavoritesModeClicked(object? sender, EventArgs e)
    {
        _stateStore.SetFavoritesOnly(WorldId, !_stateStore.IsFavoritesOnly(WorldId));
        RefreshItemStates();
        PlaybackFilterChanged?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshItemStates()
    {
        foreach (var item in _items)
        {
            if (!item.IsDownloaded) continue;
            item.Update(
                _stateStore.IsFavorite(WorldId, item.Track.Id),
                _stateStore.IsBlocked(WorldId, item.Track.Id));
        }
        var favoritesOnly = _stateStore.IsFavoritesOnly(WorldId);
        FavoritesModeButton.Text = favoritesOnly
            ? AppText.Pick("★ Nur Favoriten abspielen", "★ Play favorites only")
            : AppText.Pick("☆ Alle Titel abspielen", "☆ Play all tracks");
        var summary = $"{_tracks.Count} offline";
        if (ContainsCatalogOnlyTracks)
            summary = AppText.Pick($"{_items.Count} Titel · {summary}", $"{_items.Count} tracks · {summary}");
        if (_tracks.Count > 0)
        {
            var playable = TrackPreferenceFilter.Apply(_tracks,
                id => _stateStore.IsFavorite(WorldId, id), id => _stateStore.IsBlocked(WorldId, id), favoritesOnly);
            var favorites = _items.Count(item => item.IsFavorite);
            summary += AppText.Pick($" · {favorites} Favoriten · {playable.Count} in Wiedergabe",
                $" · {favorites} favorites · {playable.Count} playable");
        }
        SummaryLabel.Text = summary;
    }
}

internal sealed class CollectionTrackListItem(AudioTrack track, LocalLibraryTrack? localTrack) : INotifyPropertyChanged
{
    public AudioTrack Track { get; } = track;
    public LocalLibraryTrack? LocalTrack { get; } = localTrack;
    public bool IsDownloaded => LocalTrack is not null;
    public string Subtitle => IsDownloaded ? Track.Creator : $"{AppText.Pick("Nicht heruntergeladen", "Not downloaded")} · {Track.Creator}";
    public bool IsFavorite { get; private set; }
    public bool IsBlocked { get; private set; }
    public string FavoriteGlyph => IsFavorite ? "★" : "☆";
    public Color FavoriteColor => IsFavorite ? Color.FromArgb("#F4C95D") : Color.FromArgb("#9E9AAF");
    public double Opacity => IsBlocked ? 0.42 : 1;
    public event PropertyChangedEventHandler? PropertyChanged;

    public void Update(bool isFavorite, bool isBlocked)
    {
        IsFavorite = isFavorite;
        IsBlocked = isBlocked;
        OnPropertyChanged(nameof(IsFavorite));
        OnPropertyChanged(nameof(IsBlocked));
        OnPropertyChanged(nameof(FavoriteGlyph));
        OnPropertyChanged(nameof(FavoriteColor));
        OnPropertyChanged(nameof(Opacity));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
