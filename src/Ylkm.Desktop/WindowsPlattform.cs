using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia.Controls;
using Avalonia.Threading;
using Microsoft.Win32;
using Ylkm.UI.Dienste;

namespace Ylkm.Desktop;

[SupportedOSPlatform("windows")]
internal sealed class WindowsPlattform : Plattform
{
    public override IZwischenablage Zwischenablage(TopLevel fenster) =>
        new WindowsZwischenablage(() => fenster.TryGetPlatformHandle()?.Handle ?? 0);

    private const uint Zulassen = 0, SchwarzeFlaeche = 1, Ausblenden = 0x11;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowDisplayAffinity(nint fenster, uint art);

    public override void AufnahmenVerhindern(TopLevel fenster, bool verhindern)
    {
        if (fenster.TryGetPlatformHandle()?.Handle is not { } handle || handle == 0) return;
        // Vollständig ausblenden geht ab Windows 10 Version 2004, davor erscheint eine schwarze Fläche
        if (!SetWindowDisplayAffinity(handle, verhindern ? Ausblenden : Zulassen) && verhindern)
            if (!SetWindowDisplayAffinity(handle, SchwarzeFlaeche)) AufnahmeschutzFehlt?.Invoke();
        // Beim Umschalten lässt Windows die Titelzeile weg, bis sich das Fenster bewegt
        if (IsWindowVisible(handle)) DispatcherTimer.RunOnce(() => RahmenErneuern(fenster, handle), TimeSpan.FromMilliseconds(100));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rechteck { public int Links, Oben, Rechts, Unten; }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint fenster);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint fenster, int eigenschaft, ref int wert, int groesse);

    private static void Animation(nint fenster, int aus)
    {
        const int uebergaengeAus = 3;
        _ = DwmSetWindowAttribute(fenster, uebergaengeAus, ref aus, sizeof(int));
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint fenster, out Rechteck lage);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint fenster, nint davor, int x, int y, int breite, int hoehe, uint art);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RedrawWindow(nint fenster, nint ausschnitt, nint bereich, uint art);

    private static void RahmenErneuern(TopLevel fenster, nint handle)
    {
        if (fenster is Window { WindowState: WindowState.Maximized } maximiert)
        {
            // Maximiert hilft nur eine echte Größenänderung: kurz auf Normalgröße und zurück, ohne die Animation von Windows
            Animation(handle, aus: 1);
            maximiert.WindowState = WindowState.Normal;
            DispatcherTimer.RunOnce(() =>
            {
                if (maximiert.WindowState == WindowState.Normal) maximiert.WindowState = WindowState.Maximized;
                DispatcherTimer.RunOnce(() => Animation(handle, aus: 0), TimeSpan.FromMilliseconds(300));
            }, TimeSpan.FromMilliseconds(50));
            return;
        }

        const uint nurVerschieben = 0x1 | 0x4 | 0x10; // Größe, Reihenfolge und Aktivierung unverändert
        const uint rahmenNeu = nurVerschieben | 0x2 | 0x20;
        SetWindowPos(handle, 0, 0, 0, 0, 0, rahmenNeu);
        RedrawWindow(handle, 0, 0, 0x1 | 0x80 | 0x100 | 0x400); // samt Rahmen und sofort
        if (!GetWindowRect(handle, out var vorher)) return;
        // Einen Bildpunkt hin und zurück, wie ein kurzes Verschieben von Hand
        SetWindowPos(handle, 0, vorher.Links + 1, vorher.Oben, 0, 0, nurVerschieben);
        DispatcherTimer.RunOnce(() =>
        {
            if (GetWindowRect(handle, out var jetzt) && jetzt.Links == vorher.Links + 1 && jetzt.Oben == vorher.Oben)
                SetWindowPos(handle, 0, vorher.Links, vorher.Oben, 0, 0, nurVerschieben);
        }, TimeSpan.FromMilliseconds(50));
    }

    // ---- Verschlüsselung für das Benutzerkonto (DPAPI) ----

    [StructLayout(LayoutKind.Sequential)]
    private struct Datenblock { public int Laenge; public nint Daten; }

    [DllImport("crypt32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(ref Datenblock ein, nint text, ref Datenblock zusatz, nint frei, nint abfrage, uint art, out Datenblock aus);

    [DllImport("crypt32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(ref Datenblock ein, nint text, ref Datenblock zusatz, nint frei, nint abfrage, uint art, out Datenblock aus);

    [DllImport("kernel32.dll")]
    private static extern nint LocalFree(nint speicher);

    /// <summary>Kein Geheimnis. Bindet die Daten an diese Anwendung: Andere Programme können sie nicht nebenbei mit entschlüsseln.</summary>
    private static readonly byte[] Bindung = "YLKM/vorlagen/2"u8.ToArray();

    public override byte[]? Schuetzen(byte[] daten) => Umwandeln(daten, schuetzen: true, Bindung);

    // Bis 1.5.1 ohne Bindung gespeichert
    public override byte[]? Entschuetzen(byte[] daten) => Umwandeln(daten, schuetzen: false, Bindung) ?? Umwandeln(daten, schuetzen: false, []);

    private static byte[]? Umwandeln(byte[] daten, bool schuetzen, byte[] bindung)
    {
        var griffBindung = GCHandle.Alloc(bindung, GCHandleType.Pinned);
        var zusatz = new Datenblock { Laenge = bindung.Length, Daten = bindung.Length == 0 ? 0 : griffBindung.AddrOfPinnedObject() };
        const uint ohneOberflaeche = 1;
        var griff = GCHandle.Alloc(daten, GCHandleType.Pinned);
        try
        {
            var ein = new Datenblock { Laenge = daten.Length, Daten = griff.AddrOfPinnedObject() };
            Datenblock aus;
            bool gelungen = schuetzen
                ? CryptProtectData(ref ein, 0, ref zusatz, 0, 0, ohneOberflaeche, out aus)
                : CryptUnprotectData(ref ein, 0, ref zusatz, 0, 0, ohneOberflaeche, out aus);
            if (!gelungen) return null;
            try
            {
                byte[] ergebnis = new byte[aus.Laenge];
                Marshal.Copy(aus.Daten, ergebnis, 0, aus.Laenge);
                Marshal.Copy(new byte[aus.Laenge], 0, aus.Daten, aus.Laenge); // nicht im freigegebenen Speicher stehen lassen
                return ergebnis;
            }
            finally
            {
                LocalFree(aus.Daten);
            }
        }
        finally
        {
            griff.Free();
            griffBindung.Free();
        }
    }

    public override void BeiSperreRufen(Action sperren)
    {
        SystemEvents.SessionSwitch += (_, e) =>
        {
            if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect)
                sperren();
        };
        SystemEvents.PowerModeChanged += (_, e) =>
        {
            if (e.Mode == PowerModes.Suspend) sperren();
        };
    }
}
