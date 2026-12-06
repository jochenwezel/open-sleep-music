namespace OpenSleepMusic.Core.Playback;

/// <summary>A reversible, clock-based envelope for manual play/pause commands.</summary>
public sealed class ManualPlaybackFade(TimeProvider? timeProvider = null)
{
    public static TimeSpan Duration { get; } = TimeSpan.FromMilliseconds(800);
    private readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;
    private long _startedAt;
    private double _from;
    private double _to;

    public double Factor { get; private set; } = 1;
    public bool IsActive { get; private set; }
    public bool IsPausing { get; private set; }

    public void FadeIn()
    {
        Advance();
        Begin(1, pausing: false);
    }

    public void FadeOut()
    {
        // Repeated Pause commands must not extend an already requested pause.
        if (IsPausing) return;
        Advance();
        Begin(0, pausing: true);
    }

    private void Begin(double target, bool pausing)
    {
        _from = Factor;
        _to = target;
        _startedAt = _clock.GetTimestamp();
        IsPausing = pausing;
        IsActive = true;
    }

    /// <returns>True exactly once when the requested fade-out reaches silence.</returns>
    public bool Advance()
    {
        if (!IsActive) return false;
        var progress = Math.Clamp(_clock.GetElapsedTime(_startedAt).TotalMilliseconds / Duration.TotalMilliseconds, 0, 1);
        Factor = _from + (_to - _from) * progress;
        if (progress < 1) return false;
        IsActive = false;
        return IsPausing;
    }

    public void Reset(double factor = 1)
    {
        Factor = Math.Clamp(factor, 0, 1);
        IsActive = IsPausing = false;
    }
}
