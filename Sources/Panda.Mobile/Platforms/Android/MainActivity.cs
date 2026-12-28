using Android.App;
using Android.Content.PM;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Views;

namespace Panda.Mobile;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, ScreenOrientation = ScreenOrientation.Portrait, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    private const int SystemSplashSize = 185;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        KeepSplash();
    }

    private void KeepSplash()
    {
        if (GetDrawable(Resource.Drawable.splash) is not { } image)
        {
            return;
        }

        var splash = new LayerDrawable([new ColorDrawable(new Android.Graphics.Color(GetColor(Resource.Color.maui_splash_color))), image]);
        splash.SetLayerGravity(1, GravityFlags.Center);
        if (OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            var size = (int)(SystemSplashSize * (Resources?.DisplayMetrics?.Density ?? 1));
            splash.SetLayerSize(1, size, size);
        }

        Window?.SetBackgroundDrawable(splash);
    }
}
