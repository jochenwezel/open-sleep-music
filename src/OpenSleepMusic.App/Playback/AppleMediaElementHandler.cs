#if IOS || MACCATALYST
using AVFoundation;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Core.Handlers;
using CommunityToolkit.Maui.Core.Views;
using CommunityToolkit.Maui.Views;
using CoreMedia;

namespace OpenSleepMusic.App.Playback;

internal sealed class AppleMediaElementHandler : MediaElementHandler
{
    protected override MauiMediaElement CreatePlatformView()
    {
        MediaManager = new ReadyMediaManager(
            MauiContext ?? throw new InvalidOperationException("Missing media context."),
            VirtualView, VirtualView.Dispatcher);
        // Let the toolkit retain ownership of its native view controller.
        return base.CreatePlatformView();
    }

    internal Task<bool> SeekAsync(TimeSpan position, MediaSource source) =>
        MediaManager is ReadyMediaManager manager
            ? manager.SeekWhenReadyAsync(position, source)
            : Task.FromResult(false);

    private sealed class ReadyMediaManager(IMauiContext context, IMediaElement element,
        Microsoft.Maui.Dispatching.IDispatcher dispatcher) : MediaManager(context, element, dispatcher)
    {
        public async Task<bool> SeekWhenReadyAsync(TimeSpan position, MediaSource source)
        {
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            while (ReferenceEquals(source, MediaElement.Source))
            {
                var player = Player;
                var item = player?.CurrentItem;
                if (player?.Status == AVPlayerStatus.Failed || item?.Status == AVPlayerItemStatus.Failed)
                    return false;
                if (player?.Status == AVPlayerStatus.ReadyToPlay && item?.Status == AVPlayerItemStatus.ReadyToPlay)
                {
                    var completed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    // A superseding seek/stop reports false. Complete the task
                    // instead of throwing from AVFoundation's native callback.
                    player.Seek(CMTime.FromSeconds(Math.Max(0, position.TotalSeconds), 1000),
                        finished => completed.TrySetResult(finished));
                    return await completed.Task.WaitAsync(TimeSpan.FromSeconds(10))
                        && ReferenceEquals(source, MediaElement.Source)
                        && ReferenceEquals(item, player.CurrentItem);
                }
                if (elapsed.Elapsed >= TimeSpan.FromSeconds(10)) return false;
                await Task.Delay(25);
            }
            return false;
        }
    }
}
#endif
