using Android.App;
using Android.Content;
using Android.OS;
using Android.Runtime;
using Android.Security.Keystore;
using Android.Views;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;
using Ylkm.UI.Dienste;
using Ylkm.UI.ViewModels;

namespace Ylkm.Android;

internal sealed class AndroidGeraet : Mobilgeraet
{
    public static AndroidGeraet Dieses { get; } = new();
    public static Context Kontext { get; set; } = null!;

    private bool _schutz = true;
    private Action? _sperren;
    private HauptViewModel? _haupt;
    private AndroidZwischenablage? _ablage;
    private BroadcastReceiver? _bildschirmAus;

    public Activity? Aktivitaet { get; set; }
    public HauptViewModel? Haupt => _haupt;

    public override IFingerabdruck Fingerabdruck => _finger ??= new AndroidFingerabdruck(() => Aktivitaet);
    private AndroidFingerabdruck? _finger;

    // ---- Bildschirmschutz ----

    /// <summary>Gilt auch für die Vorschau in der Übersicht der zuletzt benutzten Apps.</summary>
    public override void AufnahmenVerhindern(bool verhindern)
    {
        _schutz = verhindern;
        SchutzAnwenden(Aktivitaet?.Window);
    }

    public void SchutzAnwenden(Window? fenster)
    {
        if (_schutz) fenster?.AddFlags(WindowManagerFlags.Secure);
        else fenster?.ClearFlags(WindowManagerFlags.Secure);
    }

    public override void LeistenAnpassen(bool dunkel)
    {
        if (Aktivitaet?.Window is not { DecorView: { } ansicht } fenster) return;
        var leisten = new AndroidX.Core.View.WindowInsetsControllerCompat(fenster, ansicht);
        leisten.AppearanceLightStatusBars = leisten.AppearanceLightNavigationBars = !dunkel;
    }

    // ---- Dateien, Verweise, Zwischenablage ----

    public override Dateizugriff Dateien { get; } = new AndroidDateien();
    private AndroidDateiauswahl? _auswahl;
    public override IDateiauswahl Dateiauswahl => _auswahl ??= new AndroidDateiauswahl(() => Aktivitaet);
    public void AuswahlErledigt(int anfrage, Intent? daten) => _auswahl?.Erledigt(anfrage, daten);

    public override IWebadressen Webadressen { get; } = new AndroidVerweise();
    public override IZwischenablage Zwischenablage() => _ablage ??= new AndroidZwischenablage();

    private sealed class AndroidVerweise : IWebadressen
    {
        public Task OeffnenAsync(Uri adresse)
        {
            var absicht = new Intent(adresse.Scheme == Uri.UriSchemeMailto ? Intent.ActionSendto : Intent.ActionView, global::Android.Net.Uri.Parse(adresse.AbsoluteUri));
            absicht.AddFlags(ActivityFlags.NewTask);
            try { Kontext.StartActivity(absicht); }
            catch (ActivityNotFoundException) { } // kein passendes Programm vorhanden
            return Task.CompletedTask;
        }

        public Task OrdnerOeffnenAsync(string pfad) => Task.CompletedTask; // Backups sind nur innerhalb der Anwendung erreichbar
    }

    // ---- Sperren ----

    public override TimeProvider Uhr { get; } = new Geraeteuhr();

    /// <summary>Zählt auch im Ruhezustand weiter und lässt sich nicht verstellen.</summary>
    private sealed class Geraeteuhr : TimeProvider
    {
        public override long TimestampFrequency => 1_000_000_000;
        public override long GetTimestamp() => SystemClock.ElapsedRealtimeNanos();
    }

    public override void BeiSperreRufen(Action sperren)
    {
        _sperren = sperren;
        _bildschirmAus = new BildschirmAus(sperren);
        Kontext.RegisterReceiver(_bildschirmAus, new IntentFilter(Intent.ActionScreenOff));
    }

    private sealed class BildschirmAus(Action sperren) : BroadcastReceiver
    {
        public override void OnReceive(Context? context, Intent? intent) => sperren();
    }

    public override void Starten(HauptViewModel haupt) => _haupt = haupt;

    /// <summary>Im Hintergrund hält Android die Anwendung an. Damit die Sperre trotzdem kommt, weckt ein Wecker sie auf.</summary>
    public void Sichtbar(bool sichtbar)
    {
        if (_haupt is not { } haupt) return;
        if (sichtbar) haupt.UntaetigkeitPruefen();
        if (Kontext.GetSystemService(Context.AlarmService) is not AlarmManager wecker) return;
        var absicht = PendingIntent.GetBroadcast(Kontext, 1, new Intent(Kontext, typeof(Sperrwecker)), PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
        wecker.Cancel(absicht);
        if (!sichtbar && (haupt.HatTresor || haupt.Arbeitet))
            wecker.SetAndAllowWhileIdle(AlarmType.ElapsedRealtimeWakeup, SystemClock.ElapsedRealtime() + (long)haupt.BisZurSperre.TotalMilliseconds + 500, absicht);
    }

    public void SperrePruefen()
    {
        _haupt?.UntaetigkeitPruefen();
        if (Aktivitaet is null || _haupt is { HatTresor: true }) Sichtbar(false); // etwas zu früh geweckt: noch einmal
    }

    // ---- Beenden ----

    public override void Beenden() => Aktivitaet?.FinishAndRemoveTask();

    public void Beendet()
    {
        _haupt?.SofortSperren();
        _ablage?.AllesLeeren();
        if (_bildschirmAus is not null) Kontext.UnregisterReceiver(_bildschirmAus);
        _bildschirmAus = null;
    }

    public override string Bildschirm => Kontext.Resources?.DisplayMetrics is { } m ? $"{m.WidthPixels}×{m.HeightPixels} ({m.Density * 100:0} %)" : "unbekannt";

    // ---- Schlüsselspeicher des Geräts ----

    private const string Speicherart = "AndroidKeyStore", Schluesselname = "ylkm-vorlagen", Verfahren = "AES/GCM/NoPadding";

    private static IKey Schluessel()
    {
        var speicher = KeyStore.GetInstance(Speicherart)!;
        speicher.Load(null);
        if (speicher.GetKey(Schluesselname, null) is { } vorhanden) return vorhanden;
        var erzeuger = KeyGenerator.GetInstance(KeyProperties.KeyAlgorithmAes, Speicherart)!;
        erzeuger.Init(new KeyGenParameterSpec.Builder(Schluesselname, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt)
            .SetBlockModes(KeyProperties.BlockModeGcm)!.SetEncryptionPaddings(KeyProperties.EncryptionPaddingNone)!.SetKeySize(256)!.Build());
        return erzeuger.GenerateKey()!;
    }

    public override byte[]? Schuetzen(byte[] daten)
    {
        try
        {
            var chiffre = Cipher.GetInstance(Verfahren)!;
            chiffre.Init(Javax.Crypto.CipherMode.EncryptMode, Schluessel());
            byte[] iv = chiffre.GetIV()!;
            return [(byte)iv.Length, .. iv, .. chiffre.DoFinal(daten)!];
        }
        catch (Java.Lang.Exception) { return null; }
    }

    public override byte[]? Entschuetzen(byte[] daten)
    {
        try
        {
            // Länge der Nonce, Nonce und Inhalt samt Prüfwert müssen vollständig da sein
            if (daten.Length < 1 || daten[0] is < 12 or > 16 || daten.Length < 1 + daten[0] + 16) return null;
            var chiffre = Cipher.GetInstance(Verfahren)!;
            chiffre.Init(Javax.Crypto.CipherMode.DecryptMode, Schluessel(), new GCMParameterSpec(128, daten, 1, daten[0]));
            return chiffre.DoFinal(daten, 1 + daten[0], daten.Length - 1 - daten[0]);
        }
        catch (Java.Lang.Exception) { return null; }
    }
}

[BroadcastReceiver(Exported = false)]
internal sealed class Sperrwecker : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent) => AndroidGeraet.Dieses.SperrePruefen();
}
