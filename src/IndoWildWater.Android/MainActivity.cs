using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Avalonia;
using Avalonia.Android;
using IndoWildWater.Game;
using IndoWildWater.UI;

namespace IndoWildWater.Droid;

[Application]
public sealed class GameApplication(nint handle, JniHandleOwnership ownership) : AvaloniaAndroidApplication<App>(handle, ownership)
{
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
    {
        // The sound system asks Android for its output through these two, so they come before any sound.
        ThreeNet.ThreeNetRuntime.UseAndroidContext(Java.Interop.JniEnvironment.Runtime.InvocationPointer, JNIEnv.NewGlobalRef(ApplicationContext!.Handle));
        App.Platform = new Platform
        {
            Assets = new PackagedAssets(Assets!),
            Pictures = GetExternalFilesDir(Android.OS.Environment.DirectoryPictures)?.AbsolutePath ?? FilesDir!.AbsolutePath,
            Touch = true,
        };
        return base.CustomizeAppBuilder(builder);
    }
}

[Activity(
    Label = "Indo Wild Water",
    Theme = "@style/Game",
    Icon = "@mipmap/icon",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTask,
    ScreenOrientation = ScreenOrientation.SensorLandscape,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.Navigation)]
public sealed class MainActivity : AvaloniaMainActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        // For development: am start -n <this> --es play citarik:RiverRace:raft --ei bench 10
        App.StartWith = App.Parse(Intent?.GetStringExtra("play"));
        base.OnCreate(savedInstanceState);
        if (Intent?.GetIntExtra("bench", 0) is int seconds and > 0)
        {
            Bench.Start(seconds, line => Android.Util.Log.Info("IndoWildWater", line));
        }

        // Holding a stick does not count as touching the screen for the system's timer.
        Window?.AddFlags(WindowManagerFlags.KeepScreenOn);
    }

    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);
        if (hasFocus)
        {
            HideBars();
        }
    }

    protected override void OnPause()
    {
        Shell.Current?.Sleep();
        base.OnPause();
    }

    protected override void OnResume()
    {
        base.OnResume();
        Shell.Current?.Wake();
    }

    private void HideBars()
    {
        if (Window is not { } window)
        {
            return;
        }

        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(35))
            {
                // From Android 15 on every window reaches the edges by itself.
                window.SetDecorFitsSystemWindows(false);
            }

            if (window.InsetsController is { } bars)
            {
                bars.Hide(WindowInsets.Type.SystemBars());
                bars.SystemBarsBehavior = (int)WindowInsetsControllerBehavior.ShowTransientBarsBySwipe;
            }
        }
        else
        {
#pragma warning disable CA1422 // The only way before Android 11.
            window.DecorView.SystemUiFlags = SystemUiFlags.ImmersiveSticky | SystemUiFlags.HideNavigation | SystemUiFlags.Fullscreen
                | SystemUiFlags.LayoutFullscreen | SystemUiFlags.LayoutHideNavigation | SystemUiFlags.LayoutStable;
#pragma warning restore CA1422
        }
    }
}
