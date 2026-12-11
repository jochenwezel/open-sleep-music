using Microsoft.Extensions.Logging;

using CommunityToolkit.Maui;
#if WINDOWS
using Microsoft.Maui.LifecycleEvents;
#endif

namespace OpenSleepMusic.App;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.UseMauiCommunityToolkitMediaElement()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

#if IOS || MACCATALYST
		builder.ConfigureMauiHandlers(handlers => handlers.AddHandler<
			CommunityToolkit.Maui.Views.MediaElement, Playback.AppleMediaElementHandler>());
#endif

#if WINDOWS
		// Use the generated ICO for the native window and taskbar, independently
		// of the icon Windows obtains from the executable or launch host.
		builder.ConfigureLifecycleEvents(events => events.AddWindows(windows =>
			windows.OnWindowCreated(window =>
				window.AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "appicon.ico")))));
#endif

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
