using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Panda.Services;

internal static class ForegroundWindow
{
    private const int AnyProcess = -1;

    private const int Restore = 9;

    public static void AllowOtherProcesses() => AllowSetForegroundWindow(AnyProcess);

    public static void Show(Window window)
    {
        if (window.WindowState == WindowState.Minimized)
        {
            ShowWindow(new WindowInteropHelper(window).Handle, Restore);
        }

        if (!window.Activate() && !window.Topmost)
        {
            window.Topmost = true;
            window.Topmost = false;
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr window, int command);
}
