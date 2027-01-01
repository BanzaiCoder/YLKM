using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Avalonia;
using Avalonia.Android;
using Avalonia.Controls;
using Ylkm.UI;
using Ylkm.UI.Mobil;

namespace Ylkm.Android;

[Application(Label = "YLKM", Icon = "@mipmap/symbol", AllowBackup = false)]
public sealed class Anwendung(nint verweis, JniHandleOwnership besitz) : AvaloniaAndroidApplication<App>(verweis, besitz)
{
    protected override AppBuilder CreateAppBuilder()
    {
        AndroidGeraet.Kontext = this;
        return AppBuilder.Configure(() => new App(AndroidGeraet.Dieses)).UseAndroid().WithInterFont();
    }
}

// Drehen, Tastatur, Teilen des Bildschirms usw. sollen die Ansicht nicht neu aufbauen
[Activity(Label = "YLKM", Theme = "@style/Ylkm", MainLauncher = true, Exported = true, LaunchMode = LaunchMode.SingleTask,
    WindowSoftInputMode = SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.SmallestScreenSize | ConfigChanges.ScreenLayout
        | ConfigChanges.UiMode | ConfigChanges.Density | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.Navigation
        | ConfigChanges.FontScale | ConfigChanges.Locale | ConfigChanges.LayoutDirection)]
public sealed class Hauptaktivitaet : AvaloniaMainActivity
{
    private static AndroidGeraet Geraet => AndroidGeraet.Dieses;

    protected override void OnCreate(Bundle? zustand)
    {
        Geraet.Aktivitaet = this;
        Geraet.SchutzAnwenden(Window); // vor dem ersten Bild
        base.OnCreate(zustand);
        if (Geraet.Haupt is { } haupt) haupt.SpracheGewechselt += Neuaufbauen;
    }

    protected override void OnStart()
    {
        // Wer lange weg war, soll den Tresor gesperrt vorfinden
        Geraet.Sichtbar(true);
        base.OnStart();
    }

    protected override void OnStop()
    {
        base.OnStop();
        Geraet.Sichtbar(false);
    }

    /// <summary>
    /// Auch nach einem Wechsel der Anzeigesprache. Die Ansicht muss unmittelbar der Inhalt bleiben: Nur ihm hält Avalonia
    /// den Platz für Statusleiste und Navigationstasten frei.
    /// </summary>
    private void Neuaufbauen()
    {
        if (Content is not Control { DataContext: { } bedienung } alt) return;
        alt.DataContext = null;
        Content = new MobilView { DataContext = bedienung };
    }

    private object? _vorher;

    /// <summary>
    /// Hat sich die Ansicht geändert, während sie nicht zu sehen war (etwa durch die Sperre), zeichnet Avalonia sie danach
    /// nur teilweise. Deshalb wird sie dann neu aufgebaut.
    /// </summary>
    public override void OnWindowFocusChanged(bool vorne)
    {
        base.OnWindowFocusChanged(vorne);
        if (Geraet.Haupt is not { } haupt) return;
        if (!vorne) _vorher = haupt.Inhalt;
        else if (_vorher is not null && _vorher != haupt.Inhalt)
        {
            Neuaufbauen();
        }
        if (vorne) _vorher = null;
        (Content as MobilView)?.LeistenAnpassen();
    }

    protected override void OnActivityResult(int anfrage, [GeneratedEnum] Result ergebnis, Intent? daten)
    {
        base.OnActivityResult(anfrage, ergebnis, daten);
        Geraet.AuswahlErledigt(anfrage, ergebnis == Result.Ok ? daten : null);
    }

    protected override void OnDestroy()
    {
        bool endgueltig = IsFinishing;
        if (Geraet.Haupt is { } haupt) haupt.SpracheGewechselt -= Neuaufbauen;
        if (Geraet.Aktivitaet == this) Geraet.Aktivitaet = null;
        if (endgueltig) Geraet.Beendet();
        base.OnDestroy();
        // Der Speicher der Anwendung soll nicht im Hintergrund liegen bleiben
        if (endgueltig) Process.KillProcess(Process.MyPid());
    }
}
