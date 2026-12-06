using OpenSleepMusic.Core.Playback;

namespace OpenSleepMusic.Core.Tests;

public sealed class ManualPlaybackFadeTests
{
    [Fact]
    public void PauseRetainsPlaybackUntil800MillisecondsAndCompletesOnlyOnce()
    {
        var clock = new FadeClock();
        var fade = new ManualPlaybackFade(clock);
        fade.FadeOut();
        clock.Advance(400);
        Assert.False(fade.Advance());
        Assert.Equal(.5, fade.Factor, 6);
        clock.Advance(399);
        Assert.False(fade.Advance());
        clock.Advance(1);
        Assert.True(fade.Advance());
        Assert.Equal(0, fade.Factor);
        Assert.False(fade.Advance());
    }

    [Fact]
    public void ResumeDuringFadeOutReversesFromCurrentLevelAndNeverCompletesOldPause()
    {
        var clock = new FadeClock();
        var fade = new ManualPlaybackFade(clock);
        fade.FadeOut();
        clock.Advance(400);
        fade.FadeIn();
        Assert.Equal(.5, fade.Factor, 6);
        Assert.False(fade.IsPausing);
        clock.Advance(400);
        Assert.False(fade.Advance());
        Assert.Equal(.75, fade.Factor, 6);
        clock.Advance(400);
        Assert.False(fade.Advance());
        Assert.Equal(1, fade.Factor);
        Assert.False(fade.IsActive);
    }

    [Fact]
    public void StartFadesFromSilenceAndCanBePausedBeforeFullVolume()
    {
        var clock = new FadeClock();
        var fade = new ManualPlaybackFade(clock);
        fade.Reset(0);
        fade.FadeIn();
        clock.Advance(200);
        fade.FadeOut();
        Assert.Equal(.25, fade.Factor, 6);
        clock.Advance(400);
        Assert.False(fade.Advance());
        Assert.Equal(.125, fade.Factor, 6);
        clock.Advance(400);
        Assert.True(fade.Advance());
    }

    [Fact]
    public void RepeatedPauseDoesNotDelaySilenceAndResetCancelsPendingCompletion()
    {
        var clock = new FadeClock();
        var fade = new ManualPlaybackFade(clock);
        fade.FadeOut();
        clock.Advance(700);
        fade.FadeOut();
        clock.Advance(100);
        Assert.True(fade.Advance());
        fade.Reset();
        fade.FadeOut();
        clock.Advance(300);
        fade.Reset();
        clock.Advance(1000);
        Assert.False(fade.Advance());
        Assert.False(fade.IsPausing);
        Assert.Equal(1, fade.Factor);
    }

    private sealed class FadeClock : TimeProvider
    {
        private long _timestamp;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => _timestamp;
        public void Advance(int milliseconds) => _timestamp += milliseconds;
    }
}
