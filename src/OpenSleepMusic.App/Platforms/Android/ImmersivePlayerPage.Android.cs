using Android.Views;
using AndroidX.Core.View;
using AndroidX.Fragment.App;

namespace OpenSleepMusic.App;

public partial class ImmersivePlayerPage
{
    private Android.Views.Window? _fullscreenWindow;
    private ViewTreeObserver? _fullscreenObserver;
    private int _previousSystemBarsBehavior;

    partial void UpdateFullscreen(bool enabled)
    {
        if (!enabled)
        {
            if (_fullscreenObserver is { IsAlive: true })
                _fullscreenObserver.WindowFocusChange -= OnFullscreenWindowFocusChanged;
            _fullscreenObserver = null;
            if (_fullscreenWindow is { } previousWindow)
            {
                var previousController = WindowCompat.GetInsetsController(previousWindow, previousWindow.DecorView);
                if (previousController is not null)
                {
                    previousController.SystemBarsBehavior = _previousSystemBarsBehavior;
                    previousController.Show(WindowInsetsCompat.Type.SystemBars());
                }
            }
            _fullscreenWindow = null;
            return;
        }

        // MAUI modal pages have their own DialogFragment window. OnAppearing
        // can precede its creation; Loaded and NavigatedTo cover attachment and
        // completed modal presentation, including fast subsequent navigation.
        if (!IsLoaded || Handler?.PlatformView is not Android.Views.View view) return;
        if (_fullscreenWindow is null)
        {
            var fragment = FragmentManager.FindFragment(view) as Fragment;
            while (fragment is not null && fragment is not DialogFragment)
                fragment = fragment.ParentFragment;
            if ((fragment as DialogFragment)?.Dialog?.Window is not { } window) return;
            var controller = WindowCompat.GetInsetsController(window, window.DecorView);
            if (controller is null) return;
            _fullscreenWindow = window;
            _previousSystemBarsBehavior = controller.SystemBarsBehavior;
            _fullscreenObserver = window.DecorView.ViewTreeObserver;
            if (_fullscreenObserver is not null)
                _fullscreenObserver.WindowFocusChange += OnFullscreenWindowFocusChanged;
        }
        HideFullscreenSystemBars();
    }

    private void OnFullscreenWindowFocusChanged(object? sender, ViewTreeObserver.WindowFocusChangeEventArgs e)
    {
        if (e.HasFocus) HideFullscreenSystemBars();
    }

    private void HideFullscreenSystemBars()
    {
        if (_fullscreenWindow is not { } window) return;
        var controller = WindowCompat.GetInsetsController(window, window.DecorView);
        if (controller is null) return;
        controller.SystemBarsBehavior = WindowInsetsControllerCompat.BehaviorShowTransientBarsBySwipe;
        controller.Hide(WindowInsetsCompat.Type.SystemBars());
    }
}
