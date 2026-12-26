using System.Diagnostics;
using Panda.Core.Configuration;

namespace Panda.Services;

public sealed class ShellLauncher : IShellLauncher
{
    public void Open(string target) =>
        Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
}