#if !ANDROID
using CommunityToolkit.Maui.Views;

namespace OpenSleepMusic.App.Playback;

internal static class MediaSeeking
{
    public static async Task<bool> SeekAsync(MediaElement element, TimeSpan position)
    {
        var source = element.Source;
        if (source is null) return false;
        try
        {
#if IOS || MACCATALYST
            // Toolkit 7 maps SeekTo through async void: an AVPlayer readiness
            // exception escapes the caller's try/catch and terminates the app.
            return element.Handler is AppleMediaElementHandler handler
                && await handler.SeekAsync(position, source);
#else
            await element.SeekTo(position);
            return ReferenceEquals(source, element.Source);
#endif
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            return false;
        }
    }
}
#endif
