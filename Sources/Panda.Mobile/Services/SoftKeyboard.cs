namespace Panda.Mobile.Services;

public static class SoftKeyboard
{
    public static void Hide()
    {
#if ANDROID
        var window = Platform.CurrentActivity?.Window?.DecorView;
        var keyboard = window?.Context?.GetSystemService(Android.Content.Context.InputMethodService) as Android.Views.InputMethods.InputMethodManager;
        keyboard?.HideSoftInputFromWindow(window?.WindowToken, Android.Views.InputMethods.HideSoftInputFlags.None);
#endif
    }
}
