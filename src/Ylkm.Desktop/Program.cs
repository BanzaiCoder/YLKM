using Avalonia;
using Ylkm.UI;
using Ylkm.UI.Dienste;

namespace Ylkm.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var plattform = OperatingSystem.IsWindows() ? new WindowsPlattform() : new Plattform();
        return AppBuilder.Configure(() => new App(plattform)).UsePlatformDetect().WithInterFont()
            .StartWithClassicDesktopLifetime(args);
    }
}
