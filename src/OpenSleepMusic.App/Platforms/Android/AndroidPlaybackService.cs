using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Media;
using Android.Media.Session;
using Android.OS;
using OpenSleepMusic.App.Playback;
using OpenSleepMusic.Core.Playback;
using OpenSleepMusic.App.Localization;

namespace OpenSleepMusic.App;

[Service(Exported = false, ForegroundServiceType = ForegroundService.TypeMediaPlayback)]
internal sealed class AndroidPlaybackService : Service, AudioManager.IOnAudioFocusChangeListener
{
    private const int NotificationId = 4107;
    private const string ChannelId = "open-sleep-music-playback";
    private readonly List<QueueItem> _queue = [];
    private MediaPlayer? _player;
    private PowerManager.WakeLock? _transitionWakeLock;
    private readonly AndroidBackgroundPlayer _backgroundPlayer = new();
    private MediaPlayer? _finishingPlayer;
    private double _fadeVolumeFactor = 1;
    private double _backgroundEndFadeFactor = 1;
    private MediaSession? _session;
    private AudioManager? _audioManager;
    private AudioFocusRequestClass? _focusRequest;
    private Timer? _timer;
    private Timer? _positionTimer;
    private int _index;
    private bool _shuffle;
    private bool _repeatTrack;
    private bool _resumeAfterFocusGain;
    private bool _duckedForFocusLoss;
    private double _duckVolumeFactor = 1;
    private double _volume = .7;
    private readonly PlaybackSleepDeadline _sleepDeadline = new();
    private bool _playerPrepared;
    private bool _startSeekPending;
    private bool _playWhenPrepared;
    private BecomingNoisyReceiver? _noisyReceiver;
    private DateTimeOffset _lastSessionSaveUtc = DateTimeOffset.MinValue;
    private DateTimeOffset _lastPositionPublishUtc = DateTimeOffset.MinValue;
    private int _consecutiveFailures;
    private CancellationTokenSource? _fadeCancellation;
    private CancellationTokenSource? _sleepFadeCancellation;
    private readonly ManualPlaybackFade _manualFade = new();
    private Timer? _manualFadeTimer;
    private bool _fadeInWhenPrepared;

    public override void OnCreate()
    {
        base.OnCreate();
        _transitionWakeLock = ((PowerManager?)GetSystemService(PowerService))?
            .NewWakeLock(WakeLockFlags.Partial, "OpenSleepMusic:TrackTransition");
        _transitionWakeLock?.SetReferenceCounted(false);
        ChildSafety.Control.Changed += OnChildSafetyChanged;
        _audioManager = (AudioManager?)GetSystemService(AudioService);
        CreateNotificationChannel();
        _session = new MediaSession(this, "OpenSleepMusic");
        _session.SetCallback(new SessionCallback(this));
        _session.SetFlags(MediaSessionFlags.HandlesMediaButtons | MediaSessionFlags.HandlesTransportControls);
        _session.Active = true;
    }

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        if (intent is null)
        {
            RestoreSession();
            return StartCommandResult.Sticky;
        }
        if (_queue.Count == 0 && intent.Action is AndroidPlaybackBridge.ActionPlay or AndroidPlaybackBridge.ActionToggle
            or AndroidPlaybackBridge.ActionNext or AndroidPlaybackBridge.ActionPrevious)
        {
            // An explicit media command may restore a paused session too. A sticky
            // restart alone must never turn a saved pause into automatic playback.
            RestoreSession(explicitPlay: true);
        }
        switch (intent?.Action)
        {
            case AndroidPlaybackBridge.ActionLoad:
                Load(intent);
                break;
            case AndroidPlaybackBridge.ActionToggle:
                if (IsPlaying() && !_manualFade.IsPausing) Pause(userInitiated: true); else Play(userInitiated: true);
                break;
            case AndroidPlaybackBridge.ActionPlay:
                Play(userInitiated: true);
                break;
            case AndroidPlaybackBridge.ActionPause:
                Pause(userInitiated: true);
                break;
            case AndroidPlaybackBridge.ActionNext:
                Move(1, forceSequential: !_shuffle, userInitiated: true);
                break;
            case AndroidPlaybackBridge.ActionPrevious:
                Move(-1, forceSequential: true, userInitiated: true);
                break;
            case AndroidPlaybackBridge.ActionSeek:
                Seek(intent.GetDoubleExtra("position", 0));
                break;
            case AndroidPlaybackBridge.ActionSettings:
                ApplySettings(intent);
                break;
            case AndroidPlaybackBridge.ActionStop:
                StopPlayback();
                break;
        }
        return StartCommandResult.Sticky;
    }

    public override IBinder? OnBind(Intent? intent) => null;

    public override void OnTaskRemoved(Intent? rootIntent)
    {
        StopPlayback();
        base.OnTaskRemoved(rootIntent);
    }

    public override void OnDestroy()
    {
        ChildSafety.Control.Changed -= OnChildSafetyChanged;
        CancelManualFade();
        CancelFade();
        CancelSleepFade();
        _timer?.Dispose();
        _positionTimer?.Dispose();
        _timer = null;
        _positionTimer = null;
        _playWhenPrepared = false;
        ReleaseTransitionWakeLock();
        _transitionWakeLock?.Dispose();
        _transitionWakeLock = null;
        ReleasePlayer();
        AndroidPlaybackBridge.Publish(AndroidPlaybackBridge.Snapshot with { IsPlaying = false, IsPreparing = false, IsPausing = false });
        AbandonAudioFocus();
        if (_session is not null)
        {
            _session.Active = false;
            _session.Release();
            _session.Dispose();
        }
        base.OnDestroy();
    }

    public void OnAudioFocusChange(AudioFocus focusChange)
    {
        if (_sleepDeadline.HasElapsed)
        {
            _resumeAfterFocusGain = false;
            if (focusChange is AudioFocus.Loss or AudioFocus.LossTransient) Pause();
            return;
        }
        switch (focusChange)
        {
            case AudioFocus.Loss:
                _resumeAfterFocusGain = false;
                _duckedForFocusLoss = false;
                CancelFade();
                Pause();
                _duckVolumeFactor = 1;
                SetPlayerVolume();
                break;
            case AudioFocus.LossTransient:
                _duckedForFocusLoss = false;
                if (_manualFade.IsPausing)
                {
                    _resumeAfterFocusGain = false;
                    Pause();
                    break;
                }
                _resumeAfterFocusGain = IsPlaying();
                if (_resumeAfterFocusGain)
                {
                    _ = FadeOutForFocusLossAsync();
                }
                break;
            case AudioFocus.LossTransientCanDuck:
                _resumeAfterFocusGain = false;
                _duckedForFocusLoss = IsPlaying();
                if (_duckedForFocusLoss)
                {
                    _ = FadeDuckingToAsync(.2);
                }
                break;
            case AudioFocus.Gain when _duckedForFocusLoss:
                _duckedForFocusLoss = false;
                _ = FadeDuckingToAsync(1);
                break;
            case AudioFocus.Gain when _resumeAfterFocusGain:
                _resumeAfterFocusGain = false;
                _ = ResumeWithFadeInAsync();
                break;
        }
    }

    private void Load(Intent intent)
    {
        var ids = intent.GetStringArrayListExtra("ids") ?? [];
        var titles = intent.GetStringArrayListExtra("titles") ?? [];
        var creators = intent.GetStringArrayListExtra("creators") ?? [];
        var paths = intent.GetStringArrayListExtra("paths") ?? [];
        var backgrounds = intent.GetStringArrayListExtra("backgrounds") ?? [];
        var gains = intent.GetDoubleArrayExtra("gains") ?? [];
        var speeds = intent.GetDoubleArrayExtra("speeds") ?? [];
        var durations = intent.GetDoubleArrayExtra("durations") ?? [];
        var startOffsets = intent.GetIntArrayExtra("startOffsets") ?? [];
        var endOffsets = intent.GetIntArrayExtra("endOffsets") ?? [];
        _queue.Clear();
        for (var i = 0; i < ids.Count && i < titles.Count && i < creators.Count && i < paths.Count; i++)
        {
            var gain = i < gains.Length ? gains[i] : 1;
            var speed = i < speeds.Length ? speeds[i] : 1;
            var startOffset = i < startOffsets.Length ? Math.Max(0, startOffsets[i]) : 0;
            var endOffset = i < endOffsets.Length ? Math.Max(0, endOffsets[i]) : 0;
            var duration = i < durations.Length ? durations[i] : CatalogDurationSeconds(ids[i]!);
            _queue.Add(new QueueItem(ids[i]!, titles[i]!, creators[i]!, paths[i]!, gain, speed, startOffset, endOffset, duration,
                i < backgrounds.Count ? BackgroundPlaybackSource.FromJson(backgrounds[i]) : null));
        }
        if (_queue.Count == 0)
        {
            StopPlayback();
            return;
        }
        _index = Math.Clamp(intent.GetIntExtra("index", 0), 0, _queue.Count - 1);
        var userInitiated = intent.GetBooleanExtra("userInitiated", false);
        if (userInitiated) ResetFocusRecovery(); else CancelFade();
        CancelSleepFade();
        if (userInitiated) _sleepDeadline.Restart(null);
        ApplySettings(intent);
        OpenCurrent(intent.GetDoubleExtra("position", 0), autoPlay: intent.GetBooleanExtra("autoPlay", true), fadeIn: userInitiated);
    }

    private void ApplySettings(Intent intent)
    {
        _shuffle = intent.GetBooleanExtra("shuffle", _shuffle);
        _repeatTrack = intent.GetBooleanExtra("repeat", _repeatTrack);
        _volume = Math.Clamp(intent.GetDoubleExtra("volume", _volume), 0, 1);
        SetPlayerVolume();
        var timerEnd = intent.GetLongExtra("timerEnd", 0);
        _sleepDeadline.Update(timerEnd > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(timerEnd) : null);
        ArmTimer();
        UpdateStateAndNotification();
    }

    private bool IsCurrentCollectionAllowed() => _queue.Count == 0 || ChildSafety.Control.IsCollectionAllowed(
        System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(_queue[_index].Path)) ?? "");

    private void OnChildSafetyChanged(object? sender, EventArgs e) => MainThread.BeginInvokeOnMainThread(() =>
    {
        if (!IsCurrentCollectionAllowed()) StopPlayback();
    });

    private void OpenCurrent(double positionSeconds = 0, bool autoPlay = true, bool fadeIn = false)
    {
        if (_queue.Count == 0) return;
        if (!IsCurrentCollectionAllowed()) { StopPlayback(); return; }
        var playWhenPrepared = autoPlay && !_sleepDeadline.HasElapsed;
        CancelManualFade(playWhenPrepared && fadeIn ? 0 : 1);
        _fadeInWhenPrepared = playWhenPrepared && fadeIn;
        if (playWhenPrepared) AcquireTransitionWakeLock(); else ReleaseTransitionWakeLock();
        ReleasePlayer();
        _startSeekPending = false;
        _playWhenPrepared = playWhenPrepared;
        var item = _queue[_index];
        try
        {
            _fadeVolumeFactor = 1;
            _backgroundPlayer.Configure(item.Background, positionSeconds);
            var player = new MediaPlayer();
            _player = player;
            _player.SetAudioAttributes(new AudioAttributes.Builder()!
                .SetUsage(AudioUsageKind.Media)!
                .SetContentType(AudioContentType.Music)!
                .Build());
            _player.SetWakeMode(this, WakeLockFlags.Partial);
            SetPlayerVolume();
            _player.SetDataSource(item.Path);
            _player.Prepared += (_, _) =>
            {
                if (!ReferenceEquals(_player, player)) return;
                _playerPrepared = true;
                UpdateSessionMetadata();
                _consecutiveFailures = 0;
                if (positionSeconds > 0 || item.StartOffsetMilliseconds > 0)
                {
                    _startSeekPending = true;
                    _player.SeekTo(ToMediaMilliseconds(positionSeconds));
                    return;
                }
                if (_playWhenPrepared && !_sleepDeadline.HasElapsed) Play();
                else UpdateStateAndNotification();
            };
            _player.SeekComplete += (_, _) =>
            {
                if (!ReferenceEquals(_player, player) || !_startSeekPending) return;
                _startSeekPending = false;
                if (_playWhenPrepared && !_sleepDeadline.HasElapsed) Play();
                else UpdateStateAndNotification();
            };
            _player.Completion += (_, _) =>
            {
                if (!ReferenceEquals(_player, player)) return;
                CompleteCurrentTrack(player);
            };
            _player.Error += (_, e) =>
            {
                e.Handled = true;
                if (!ReferenceEquals(_player, player)) return;
                SkipFailedTrack(item.Id, "Android MediaPlayer rejected the local audio file.");
            };
            StartForeground(NotificationId, BuildNotification(false));
            _player.PrepareAsync();
            UpdateSessionMetadata();
            PublishState(save: false);
        }
        catch (Exception exception)
        {
            AndroidPlaybackBridge.Publish(new(item.Id, false, TimeSpan.Zero, TimeSpan.Zero, exception.Message,
                WorldId: System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(item.Path))));
            SkipFailedTrack(item.Id, exception.Message);
        }
    }

    private void SkipFailedTrack(string trackId, string reason)
    {
        if (_sleepDeadline.HasElapsed) { Pause(); return; }
        _consecutiveFailures++;
        Android.Util.Log.Warn("OpenSleepMusic", $"Playback failed for {trackId}: {reason}");
        if (_consecutiveFailures >= _queue.Count)
        {
            Pause();
            return;
        }
        Move(1);
    }

    private void Play(bool userInitiated = false)
    {
        if (_queue.Count == 0) { StopPlayback(); return; }
        if (!IsCurrentCollectionAllowed()) { StopPlayback(); return; }
        var wasPlaying = IsPlaying();
        if (userInitiated)
        {
            var level = wasPlaying ? _manualFade.Factor * _fadeVolumeFactor * _duckVolumeFactor : 0;
            CancelManualFade(level);
            PrepareUserPlayback();
            _fadeInWhenPrepared = true;
        }
        if (_sleepDeadline.HasElapsed) return;
        _playWhenPrepared = true;
        if (!_playerPrepared || _startSeekPending)
        {
            AcquireTransitionWakeLock();
            PublishState(save: false);
            return;
        }
        CancelFade();
        if (_player is null || !RequestAudioFocus())
        {
            _playWhenPrepared = false;
            ReleaseTransitionWakeLock();
            UpdateStateAndNotification();
            return;
        }
        try
        {
            _player.PlaybackParams = new PlaybackParams()!.SetSpeed((float)CurrentSpeed())!.SetPitch(1)!;
            _player.Start();
            // MediaPlayer now owns its playback wake lock; only preparation needs ours.
            ReleaseTransitionWakeLock();
            _backgroundPlayer.SetPlaying(true);
            if (_fadeInWhenPrepared)
            {
                _fadeInWhenPrepared = false;
                _manualFade.FadeIn();
                StartManualFadeTimer();
            }
            RegisterNoisyReceiver();
            StartPositionUpdates();
            UpdateStateAndNotification();
        }
        catch (Exception exception)
        {
            _playWhenPrepared = false;
            ReleaseTransitionWakeLock();
            UpdateStateAndNotification();
            Android.Util.Log.Warn("OpenSleepMusic", exception.Message);
        }
    }

    private void Pause(bool userInitiated = false)
    {
        if (userInitiated)
        {
            if (_manualFade.IsPausing) return;
            var level = _manualFade.Factor * _fadeVolumeFactor * _duckVolumeFactor;
            CancelManualFade(level);
            ResetFocusRecovery();
            CancelSleepFade();
            if (IsPlaying())
            {
                _playWhenPrepared = false;
                _manualFade.FadeOut();
                StartManualFadeTimer();
                SaveSession(false, CurrentPositionMilliseconds());
                UpdateStateAndNotification();
                return;
            }
        }
        _backgroundPlayer.SetPlaying(false);
        _playWhenPrepared = false;
        ReleaseTransitionWakeLock();
        try { if (IsPlaying()) _player!.Pause(); }
        catch (Exception exception) { Android.Util.Log.Warn("OpenSleepMusic", exception.Message); }
        CancelManualFade();
        UnregisterNoisyReceiver();
        _positionTimer?.Dispose();
        _positionTimer = null;
        UpdateStateAndNotification();
        if (_queue.Count > 0)
        {
            SaveSession(false, CurrentPositionMilliseconds());
        }
    }

    private void Seek(double seconds)
    {
        if (_player is null || !_playerPrepared) return;
        _finishingPlayer = null;
        _backgroundEndFadeFactor = 1;
        SetPlayerVolume();
        _player.SeekTo(ToMediaMilliseconds(seconds));
        _backgroundPlayer.SeekForMainPosition(seconds);
        UpdateStateAndNotification();
    }

    private void Move(int offset, bool forceSequential = false, bool userInitiated = false)
    {
        if (userInitiated) PrepareUserPlayback();
        if (_sleepDeadline.HasElapsed) { Pause(); return; }
        if (_queue.Count == 0) return;
        if (_shuffle && !forceSequential && _queue.Count > 1)
        {
            _index = PlaybackQueue.ChooseDifferent(_queue.Count, _index, Random.Shared.Next(_queue.Count - 1));
        }
        else
        {
            _index = PlaybackQueue.MoveSequential(_queue.Count, _index, offset);
        }
        OpenCurrent();
    }

    private void StopPlayback()
    {
        CancelManualFade();
        ReleaseTransitionWakeLock();
        CancelFade();
        CancelSleepFade();
        ReleasePlayer();
        AbandonAudioFocus();
        _queue.Clear();
        _timer?.Dispose();
        _timer = null;
        _sleepDeadline.Restart(null);
        ClearSavedSession();
        UnregisterNoisyReceiver();
        if (_session is not null)
        {
            _session.SetPlaybackState(new PlaybackState.Builder()!
                .SetState(PlaybackStateCode.Stopped, 0, 0)!
                .Build());
            _session.Active = false;
        }
        AndroidPlaybackBridge.Publish(new(null, false, TimeSpan.Zero, TimeSpan.Zero));
        StopForeground(StopForegroundFlags.Remove);
        ((NotificationManager?)GetSystemService(NotificationService))?.Cancel(NotificationId);
        StopSelf();
    }

    private bool RequestAudioFocus()
    {
        if (_audioManager is null) return false;
        var attributes = new AudioAttributes.Builder()!
                .SetUsage(AudioUsageKind.Media)!
                .SetContentType(AudioContentType.Music)!
                .Build()!;
        _focusRequest ??= new AudioFocusRequestClass.Builder(AudioFocus.Gain)!
            .SetAudioAttributes(attributes)!
            .SetOnAudioFocusChangeListener(this)!
            .SetWillPauseWhenDucked(false)!
            .Build();
        return _audioManager.RequestAudioFocus(_focusRequest!) == AudioFocusRequest.Granted;
    }

    private void AbandonAudioFocus()
    {
        if (_audioManager is not null && _focusRequest is not null)
        {
            _audioManager.AbandonAudioFocusRequest(_focusRequest);
        }
    }

    private void ReleasePlayer()
    {
        _backgroundPlayer.Dispose();
        _finishingPlayer = null;
        _backgroundEndFadeFactor = 1;
        _playerPrepared = false;
        if (_player is null) return;
        try { _player.Stop(); } catch (Exception exception) { Android.Util.Log.Debug("OpenSleepMusic", exception.Message); }
        _player.Reset();
        _player.Release();
        _player.Dispose();
        _player = null;
    }

    private void AcquireTransitionWakeLock()
    {
        // Cover release/prepare/seek between tracks, including with the screen locked.
        // A hung native prepare must never leave an unbounded application wake lock.
        if (_transitionWakeLock?.IsHeld == false) _transitionWakeLock.Acquire(30_000);
    }

    private void ReleaseTransitionWakeLock()
    {
        if (_transitionWakeLock?.IsHeld == true) _transitionWakeLock.Release();
    }

    private void RegisterNoisyReceiver()
    {
        if (_noisyReceiver is not null) return;
        _noisyReceiver = new BecomingNoisyReceiver(this);
        var filter = new IntentFilter(AudioManager.ActionAudioBecomingNoisy);
        if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu)
        {
#pragma warning disable CA1416
            RegisterReceiver(_noisyReceiver, filter, ReceiverFlags.NotExported);
#pragma warning restore CA1416
        }
        else
        {
#pragma warning disable CA1422
            RegisterReceiver(_noisyReceiver, filter);
#pragma warning restore CA1422
        }
    }

    private void UnregisterNoisyReceiver()
    {
        if (_noisyReceiver is null) return;
        try { UnregisterReceiver(_noisyReceiver); } catch (Java.Lang.IllegalArgumentException) { }
        _noisyReceiver.Dispose();
        _noisyReceiver = null;
    }

    private void ArmTimer()
    {
        _timer?.Dispose();
        _timer = null;
        if (_sleepDeadline.HasElapsed)
        {
            if (_sleepFadeCancellation is null) _ = FadeOutForTimerAsync();
            return;
        }
        if (_sleepDeadline.EndsAt is not { } end) return;
        var delay = end - DateTimeOffset.UtcNow;
        _timer = new Timer(_ => MainThread.BeginInvokeOnMainThread(() =>
        {
            if (_sleepDeadline.HasElapsed && _sleepFadeCancellation is null) _ = FadeOutForTimerAsync();
        }), null, delay > TimeSpan.Zero ? delay : TimeSpan.Zero, Timeout.InfiniteTimeSpan);
    }

    private async Task FadeOutForTimerAsync()
    {
        if (_manualFade.IsPausing) return;
        CancelManualFade(_manualFade.Factor);
        _resumeAfterFocusGain = false;
        _playWhenPrepared = false;
        CancelFade();
        _sleepFadeCancellation = new CancellationTokenSource();
        var token = _sleepFadeCancellation.Token;
        SaveSession(false, CurrentPositionMilliseconds());
        try
        {
            const int steps = 30;
            for (var step = 1; step <= steps; step++)
            {
                token.ThrowIfCancellationRequested();
                SetFadeVolume(1 - step / (double)steps);
                await Task.Delay(TimeSpan.FromMilliseconds(100), token);
            }
            token.ThrowIfCancellationRequested();
            Pause();
        }
        catch (System.OperationCanceledException)
        {
        }
        finally
        {
            if (!token.IsCancellationRequested)
            {
                _fadeVolumeFactor = 1;
                SetPlayerVolume();
            }
        }
    }

    private async Task FadeOutForFocusLossAsync()
    {
        var token = BeginFade();
        try
        {
            const int steps = 5;
            for (var step = 1; step <= steps; step++)
            {
                token.ThrowIfCancellationRequested();
                SetFadeVolume(1 - step / (double)steps);
                await Task.Delay(TimeSpan.FromMilliseconds(50), token);
            }
            token.ThrowIfCancellationRequested();
            Pause();
            _duckVolumeFactor = 1;
        }
        catch (System.OperationCanceledException)
        {
        }
        finally
        {
            if (!token.IsCancellationRequested)
            {
                _fadeVolumeFactor = 1;
                SetPlayerVolume();
            }
        }
    }

    private async Task FadeDuckingToAsync(double targetFactor)
    {
        var token = BeginFade();
        var startingFactor = _duckVolumeFactor;
        try
        {
            var steps = targetFactor < startingFactor ? 5 : 6;
            for (var step = 1; step <= steps; step++)
            {
                token.ThrowIfCancellationRequested();
                var progress = step / (double)steps;
                _duckVolumeFactor = startingFactor + ((targetFactor - startingFactor) * progress);
                SetPlayerVolume();
                await Task.Delay(TimeSpan.FromMilliseconds(50), token);
            }
        }
        catch (System.OperationCanceledException)
        {
        }
    }

    private async Task ResumeWithFadeInAsync()
    {
        if (_sleepDeadline.HasElapsed) return;
        var token = BeginFade();
        if (_player is null || !_playerPrepared || !RequestAudioFocus()) return;
        try
        {
            SetFadeVolume(0);
            _player.Start();
            _playWhenPrepared = true;
            ReleaseTransitionWakeLock();
            _backgroundPlayer.SetPlaying(true);
            RegisterNoisyReceiver();
            StartPositionUpdates();
            UpdateStateAndNotification();

            const int steps = 6;
            for (var step = 1; step <= steps; step++)
            {
                token.ThrowIfCancellationRequested();
                SetFadeVolume(step / (double)steps);
                await Task.Delay(TimeSpan.FromMilliseconds(50), token);
            }
        }
        catch (System.OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            Android.Util.Log.Warn("OpenSleepMusic", exception.Message);
        }
        finally
        {
            if (!token.IsCancellationRequested) SetFadeVolume(1);
        }
    }

    private CancellationToken BeginFade()
    {
        _fadeCancellation?.Cancel();
        _fadeCancellation?.Dispose();
        _fadeCancellation = new CancellationTokenSource();
        return _fadeCancellation.Token;
    }

    private void CancelFade()
    {
        _fadeCancellation?.Cancel();
        _fadeCancellation?.Dispose();
        _fadeCancellation = null;
        _fadeVolumeFactor = 1;
        SetPlayerVolume();
    }

    private bool IsPlaying()
    {
        try { return _playerPrepared && _player?.IsPlaying == true; }
        catch (Exception) { return false; }
    }

    private void UpdateStateAndNotification()
    {
        PublishState();
        if (_queue.Count > 0)
        {
            StartForeground(NotificationId, BuildNotification(IsPlaying() && !_manualFade.IsPausing));
        }
    }

    private void PublishState(bool save = true)
    {
        var item = _queue.Count > 0 ? _queue[_index] : null;
        var duration = CurrentDurationMilliseconds();
        var position = CurrentPositionMilliseconds();
        var playing = IsPlaying();
        if (item is not null)
        {
            AndroidPlaybackBridge.Publish(new(item.Id, playing, TimeSpan.FromMilliseconds(position), TimeSpan.FromMilliseconds(duration),
                WorldId: System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(item.Path)),
                IsPreparing: _playWhenPrepared && (!_playerPrepared || _startSeekPending) && !_sleepDeadline.HasElapsed,
                IsPausing: _manualFade.IsPausing));
            _session?.SetPlaybackState(new PlaybackState.Builder()!
                .SetActions(PlaybackState.ActionPlay | PlaybackState.ActionPause | PlaybackState.ActionPlayPause |
                            PlaybackState.ActionSkipToNext | PlaybackState.ActionSkipToPrevious | PlaybackState.ActionSeekTo)!
                .SetState(playing && !_manualFade.IsPausing ? PlaybackStateCode.Playing : PlaybackStateCode.Paused,
                    position, playing && !_manualFade.IsPausing ? 1 : 0)!
                .Build());
            if (save && (playing || DateTimeOffset.UtcNow - _lastSessionSaveUtc >= TimeSpan.FromSeconds(5)))
            {
                SaveSession(playing && !_manualFade.IsPausing, position);
            }
        }
    }

    private void StartPositionUpdates()
    {
        _positionTimer?.Dispose();
        _positionTimer = new Timer(_ => MainThread.BeginInvokeOnMainThread(() =>
        {
            if (_positionTimer is null) return;
            _backgroundEndFadeFactor = BackgroundEndFade.VolumeFactor(
                TimeSpan.FromMilliseconds(CurrentPositionMilliseconds()),
                TimeSpan.FromMilliseconds(CurrentDurationMilliseconds()));
            SetPlayerVolume();
            _backgroundPlayer.Tick();
            if (_playerPrepared && IsPlaying() && _queue[_index].EndOffsetMilliseconds > 0
                && _player is { } player && PlaybackTimeline.HasReachedEnd(
                    TimeSpan.FromMilliseconds(player.CurrentPosition), CurrentMediaDuration(),
                    _queue[_index].EndOffsetMilliseconds))
            {
                CompleteCurrentTrack(player);
                return;
            }
            if (DateTimeOffset.UtcNow - _lastPositionPublishUtc >= TimeSpan.FromSeconds(1))
            {
                _lastPositionPublishUtc = DateTimeOffset.UtcNow;
                PublishState();
            }
        }), null, TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(100));
    }

    private void CompleteCurrentTrack(MediaPlayer player)
    {
        if (!ReferenceEquals(_player, player) || _finishingPlayer == player) return;
        if (_playWhenPrepared && !_sleepDeadline.HasElapsed) AcquireTransitionWakeLock();
        _finishingPlayer = player;
        if (player.IsPlaying) player.Pause();
        _backgroundEndFadeFactor = 0;
        SetPlayerVolume();
        _backgroundPlayer.Dispose();
        _finishingPlayer = null;
        _backgroundEndFadeFactor = 1;
        if (!_playWhenPrepared) { UpdateStateAndNotification(); return; }
        if (_sleepDeadline.HasElapsed) { Pause(); return; }
        if (_repeatTrack) OpenCurrent(); else Move(1);
    }

    private void SaveSession(bool playing, int positionMilliseconds)
    {
        if (_queue.Count == 0) return;
        var preferences = GetSharedPreferences("playback-session", FileCreationMode.Private);
        var serializedQueue = string.Join("\n", _queue.Select(item => string.Join("|",
            Encode(item.Id), Encode(item.Title), Encode(item.Creator), Encode(item.Path),
            item.Gain.ToString(System.Globalization.CultureInfo.InvariantCulture),
            item.Speed.ToString(System.Globalization.CultureInfo.InvariantCulture),
            item.StartOffsetMilliseconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
            item.EndOffsetMilliseconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
            item.DurationSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Encode(item.Background?.ToJson() ?? ""))));
        preferences?.Edit()?
            .PutString("queue", serializedQueue)?
            .PutInt("index", _index)?
            .PutInt("position", positionMilliseconds)?
            .PutBoolean("playing", playing && !_sleepDeadline.HasElapsed)?
            .PutBoolean("shuffle", _shuffle)?
            .PutBoolean("repeat", _repeatTrack)?
            .PutLong("timerEnd", _sleepDeadline.EndsAt?.ToUnixTimeMilliseconds() ?? 0)?
            .PutBoolean("timerElapsed", _sleepDeadline.HasElapsed)?
            .PutLong("volume", BitConverter.DoubleToInt64Bits(_volume))?
            .Apply();
        _lastSessionSaveUtc = DateTimeOffset.UtcNow;
    }

    private bool RestoreSession(bool explicitPlay = false)
    {
        var preferences = GetSharedPreferences("playback-session", FileCreationMode.Private);
        if (preferences is null || !explicitPlay && !preferences.GetBoolean("playing", false)) return false;
        var serializedQueue = preferences.GetString("queue", null);
        if (string.IsNullOrWhiteSpace(serializedQueue)) return false;
        _queue.Clear();
        foreach (var line in serializedQueue.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var fields = line.Split('|');
            if (fields.Length >= 4)
            {
                var gain = fields.Length >= 5 && double.TryParse(fields[4], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsedGain)
                    ? parsedGain
                    : 1;
                var speed = fields.Length >= 6 && double.TryParse(fields[5], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsedSpeed)
                    ? parsedSpeed
                    : 1;
                var startOffset = fields.Length >= 7 && int.TryParse(fields[6], System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out var parsedOffset) && parsedOffset >= 0
                    ? parsedOffset
                    : 0;
                var endOffset = fields.Length >= 8 && int.TryParse(fields[7], System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out var parsedEndOffset) && parsedEndOffset >= 0
                    ? parsedEndOffset : 0;
                var id = Decode(fields[0]);
                var duration = fields.Length >= 9 && double.TryParse(fields[8], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var parsedDuration) && double.IsFinite(parsedDuration) && parsedDuration > 0
                    ? parsedDuration : CatalogDurationSeconds(id);
                var background = fields.Length >= 10 ? BackgroundPlaybackSource.FromJson(Decode(fields[9])) : null;
                _queue.Add(new QueueItem(id, Decode(fields[1]), Decode(fields[2]), Decode(fields[3]), gain, speed, startOffset, endOffset, duration, background));
            }
        }
        if (_queue.Count == 0) return false;
        _index = Math.Clamp(preferences.GetInt("index", 0), 0, _queue.Count - 1);
        _shuffle = preferences.GetBoolean("shuffle", false);
        _repeatTrack = preferences.GetBoolean("repeat", false);
        _volume = Math.Clamp(BitConverter.Int64BitsToDouble(preferences.GetLong("volume", BitConverter.DoubleToInt64Bits(.7))), 0, 1);
        var timerEnd = preferences.GetLong("timerEnd", 0);
        _sleepDeadline.Restore(
            timerEnd > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(timerEnd) : null,
            preferences.GetBoolean("timerElapsed", false));
        // Retain an elapsed deadline across a process restart. Preparing the saved
        // track is safe, but only a later explicit user action may start it again.
        if (!_sleepDeadline.HasElapsed) ArmTimer();
        OpenCurrent(preferences.GetInt("position", 0) / 1000d, autoPlay: !explicitPlay && !_sleepDeadline.HasElapsed);
        return true;
    }

    private void ClearSavedSession() =>
        GetSharedPreferences("playback-session", FileCreationMode.Private)?.Edit()?.Clear()?.Apply();

    private static string Encode(string value) => Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(value));
    private static string Decode(string value) => System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(value));

    private void UpdateSessionMetadata()
    {
        if (_session is null || _queue.Count == 0) return;
        var item = _queue[_index];
        _session.SetMetadata(new MediaMetadata.Builder()!
            .PutString(MediaMetadata.MetadataKeyTitle, item.Title)!
            .PutString(MediaMetadata.MetadataKeyArtist, item.Creator)!
            .PutLong(MediaMetadata.MetadataKeyDuration, CurrentDurationMilliseconds())!
            .Build());
    }

    private Notification BuildNotification(bool playing)
    {
        var item = _queue.Count > 0 ? _queue[_index] : null;
        var openIntent = new Intent(this, typeof(MainActivity))
            .SetAction(AndroidPlaybackBridge.ActionOpenCurrent)
            .PutExtra("trackId", item?.Id)
            .AddFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        var contentIntent = PendingIntent.GetActivity(this, 0, openIntent,
            PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);
        var builder = new Notification.Builder(this, ChannelId)!
            .SetSmallIcon(Android.Resource.Drawable.IcMediaPlay)
            .SetContentTitle(item?.Title ?? "Open Sleep Music")
            .SetContentText(item?.Creator ?? AppText.Pick("Schlafmusik", "Sleep music"))
            .SetContentIntent(contentIntent)
            .SetOnlyAlertOnce(true)
            .SetOngoing(playing)
            .SetCategory(Notification.CategoryTransport)
            .SetVisibility(NotificationVisibility.Public)!;
        builder.AddAction(new Notification.Action.Builder(
            Android.Graphics.Drawables.Icon.CreateWithResource(this, Android.Resource.Drawable.IcMediaPrevious),
            AppText.Get("PreviousTrack"), ActionIntent(AndroidPlaybackBridge.ActionPrevious, 1))!.Build());
        builder.AddAction(new Notification.Action.Builder(
            Android.Graphics.Drawables.Icon.CreateWithResource(this,
                playing ? Android.Resource.Drawable.IcMediaPause : Android.Resource.Drawable.IcMediaPlay),
            playing ? AppText.Get("Pause") : AppText.Get("Play"), ActionIntent(AndroidPlaybackBridge.ActionToggle, 2))!.Build());
        builder.AddAction(new Notification.Action.Builder(
            Android.Graphics.Drawables.Icon.CreateWithResource(this, Android.Resource.Drawable.IcMediaNext),
            AppText.Get("NextTrackAction"), ActionIntent(AndroidPlaybackBridge.ActionNext, 3))!.Build());
        if (_session is not null)
        {
            var style = new Notification.MediaStyle()!;
            style.SetMediaSession(_session.SessionToken);
            style.SetShowActionsInCompactView(0, 1, 2);
            builder.SetStyle(style);
        }
        return builder.Build()!;
    }

    private PendingIntent ActionIntent(string action, int requestCode) => PendingIntent.GetService(
        this,
        requestCode,
        new Intent(this, typeof(AndroidPlaybackService)).SetAction(action),
        PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;

    private void CreateNotificationChannel()
    {
        var manager = (NotificationManager?)GetSystemService(NotificationService);
        manager?.CreateNotificationChannel(new NotificationChannel(ChannelId, AppText.Pick("Wiedergabe", "Playback"), NotificationImportance.Low)
        {
            Description = AppText.Pick("Steuerung der laufenden Schlafmusik", "Controls for current sleep music")
        });
    }

    private double CurrentVolume() => _queue.Count == 0
        ? _volume
        : PlaybackVolume.ApplyGain(_volume, _queue[_index].Gain);

    private double CurrentSpeed() => _queue.Count == 0 ? 1 : Math.Clamp(_queue[_index].Speed, .5, 2);

    private int CurrentStartOffsetMilliseconds() => _queue.Count == 0 ? 0 : _queue[_index].StartOffsetMilliseconds;

    private int ToMediaMilliseconds(double playbackSeconds) => (int)Math.Clamp(
        PlaybackTimeline.ToMediaTime(TimeSpan.FromSeconds(playbackSeconds), CurrentSpeed(), CurrentStartOffsetMilliseconds(),
            _playerPrepared && CurrentMediaDuration() > TimeSpan.Zero ? CurrentMediaDuration() : null,
            _queue.Count == 0 ? 0 : _queue[_index].EndOffsetMilliseconds).TotalMilliseconds,
        0, int.MaxValue);

    private int ToPlaybackMilliseconds(int mediaMilliseconds) =>
        (int)Math.Clamp(PlaybackTimeline.ToPlaybackTime(TimeSpan.FromMilliseconds(mediaMilliseconds),
            CurrentSpeed(), CurrentStartOffsetMilliseconds()).TotalMilliseconds, 0, int.MaxValue);

    private int CurrentPositionMilliseconds() => _playerPrepared
        ? Math.Min(CurrentDurationMilliseconds(), ToPlaybackMilliseconds(_player?.CurrentPosition ?? 0))
        : 0;

    private int CurrentDurationMilliseconds() => !_playerPrepared || _queue.Count == 0 ? 0 : (int)Math.Clamp(
        PlaybackTimeline.Duration(CurrentMediaDuration(), CurrentSpeed(),
            CurrentStartOffsetMilliseconds(), _queue[_index].EndOffsetMilliseconds).TotalMilliseconds, 0, int.MaxValue);

    private TimeSpan CurrentMediaDuration() => PlaybackTimeline.ResolveMediaDuration(
        _playerPrepared ? TimeSpan.FromMilliseconds(_player?.Duration ?? 0) : TimeSpan.Zero,
        _queue.Count == 0 ? 0 : _queue[_index].DurationSeconds);

    private static double CatalogDurationSeconds(string id) => OpenSleepMusic.Core.Catalog.BuiltInCatalog.SleepWorlds
        .SelectMany(world => world.Tracks).FirstOrDefault(track => track.Id == id)?.DurationSeconds ?? 0;

    private void PrepareUserPlayback()
    {
        ResetFocusRecovery();
        if (_sleepDeadline.HasElapsed) _sleepDeadline.Restart(null);
        CancelSleepFade();
    }

    private void ResetFocusRecovery()
    {
        _resumeAfterFocusGain = false;
        _duckedForFocusLoss = false;
        CancelFade();
        _duckVolumeFactor = 1;
        SetPlayerVolume();
    }

    private void CancelSleepFade()
    {
        _sleepFadeCancellation?.Cancel();
        _sleepFadeCancellation?.Dispose();
        _sleepFadeCancellation = null;
        _fadeVolumeFactor = 1;
        SetPlayerVolume();
    }

    private double EffectiveCurrentVolume() => CurrentVolume() * _duckVolumeFactor;

    private void StartManualFadeTimer()
    {
        _manualFadeTimer?.Dispose();
        SetPlayerVolume();
        _manualFadeTimer = new Timer(_ => MainThread.BeginInvokeOnMainThread(() =>
        {
            if (!_manualFade.IsActive) return;
            var pause = _manualFade.Advance();
            SetPlayerVolume();
            if (pause) Pause();
            if (!_manualFade.IsActive)
            {
                _manualFadeTimer?.Dispose();
                _manualFadeTimer = null;
            }
        }), null, TimeSpan.FromMilliseconds(20), TimeSpan.FromMilliseconds(20));
    }

    private void CancelManualFade(double factor = 1)
    {
        _manualFadeTimer?.Dispose();
        _manualFadeTimer = null;
        _manualFade.Reset(factor);
        _fadeInWhenPrepared = false;
        SetPlayerVolume();
    }

    private void SetPlayerVolume()
    {
        var volume = (float)(EffectiveCurrentVolume() * _fadeVolumeFactor * _manualFade.Factor);
        _player?.SetVolume(volume, volume);
        _backgroundPlayer.SetVolume(_volume * (_queue.Count == 0 ? 0 : _queue[_index].Background?.Volume ?? 0)
            * _duckVolumeFactor * _fadeVolumeFactor * _manualFade.Factor * _backgroundEndFadeFactor);
    }

    private void SetFadeVolume(double factor) { _fadeVolumeFactor = factor; SetPlayerVolume(); }

    private sealed record QueueItem(string Id, string Title, string Creator, string Path, double Gain, double Speed, int StartOffsetMilliseconds, int EndOffsetMilliseconds, double DurationSeconds, BackgroundPlaybackSource? Background);

    private sealed class BecomingNoisyReceiver(AndroidPlaybackService owner) : BroadcastReceiver
    {
        public override void OnReceive(Context? context, Intent? intent)
        {
            if (intent?.Action == AudioManager.ActionAudioBecomingNoisy)
            {
                owner.ResetFocusRecovery();
                owner.Pause();
            }
        }
    }

    private sealed class SessionCallback(AndroidPlaybackService owner) : MediaSession.Callback
    {
        public override void OnPlay() => owner.Play(userInitiated: true);
        public override void OnPause() => owner.Pause(userInitiated: true);
        public override void OnSkipToNext() => owner.Move(1, forceSequential: !owner._shuffle, userInitiated: true);
        public override void OnSkipToPrevious() => owner.Move(-1, forceSequential: true, userInitiated: true);
        public override void OnSeekTo(long pos) => owner.Seek(pos / 1000d);
        public override void OnStop() => owner.StopPlayback();
    }
}
