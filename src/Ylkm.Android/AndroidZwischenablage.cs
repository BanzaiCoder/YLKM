using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Ylkm.UI.Dienste;
using static Ylkm.Core.Sprache;

namespace Ylkm.Android;

internal sealed class AndroidZwischenablage : IZwischenablage
{
    private const string Marke = "YLKM";
    private static ClipboardManager? Ablage => AndroidGeraet.Kontext.GetSystemService(Context.ClipboardService) as ClipboardManager;

    public Task SetzenAsync(string text, TimeSpan? loeschenNach)
    {
        if (Ablage is not { } ablage) throw new InvalidOperationException();
        var inhalt = ClipData.NewPlainText(Marke, text)!;
        // Hält den Text aus Vorschau, Verlauf und Abgleich heraus. Die Konstante gibt es erst ab Android 13, beachtet wird sie schon früher.
        var zusatz = new PersistableBundle();
        zusatz.PutBoolean("android.content.extra.IS_SENSITIVE", true);
        inhalt.Description!.Extras = zusatz;
        try { ablage.PrimaryClip = inhalt; }
        catch (Java.Lang.Exception e) { throw new InvalidOperationException(T("Die Zwischenablage ist nicht erreichbar."), e); }

        KopierWache.Beenden();
        if (loeschenNach is not null) KopierWache.Starten(loeschenNach.Value);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Im Hintergrund darf eine App nicht nachsehen, was in der Zwischenablage liegt. Dann gilt sie als unverändert:
    /// Lieber etwas zu viel löschen als ein Passwort stehen lassen.
    /// </summary>
    public Task<bool> IstUnveraendertAsync() =>
        Task.FromResult(Ablage?.PrimaryClipDescription is not { } b || b.Label == Marke);

    public Task LeerenAsync()
    {
        AllesLeeren();
        return Task.CompletedTask;
    }

    public void AllesLeeren()
    {
        try { Ablage?.ClearPrimaryClip(); }
        catch (Java.Lang.Exception e) { throw new InvalidOperationException(T("Die Zwischenablage ist nicht erreichbar."), e); }
        finally { KopierWache.Beenden(); }
    }
}

/// <summary>
/// Android hält Apps im Hintergrund nach wenigen Sekunden an, ein kopiertes Passwort bliebe dann liegen. Dieser kurze Dienst
/// hält die App wach, bis die Zwischenablage geleert ist.
/// </summary>
[Service(Exported = false, ForegroundServiceType = ForegroundService.TypeShortService)]
internal sealed class KopierWache : Service
{
    private const string Kanal = "zwischenablage";
    private const string Dauer = "sekunden";
    private static int _laeuft; // 0 oder 1, auch aus anderen Threads
    private Handler? _uhr;

    public static void Starten(TimeSpan loeschenNach)
    {
        try
        {
            Interlocked.Exchange(ref _laeuft, 1);
            AndroidGeraet.Kontext.StartForegroundService(new Intent(AndroidGeraet.Kontext, typeof(KopierWache)).PutExtra(Dauer, (int)loeschenNach.TotalSeconds));
        }
        catch (Java.Lang.Exception)
        {
            Interlocked.Exchange(ref _laeuft, 0); // nicht erlaubt: Dann löscht die App spätestens, wenn sie wieder sichtbar ist
        }
    }

    public static void Beenden()
    {
        if (Interlocked.Exchange(ref _laeuft, 0) == 0) return;
        try { AndroidGeraet.Kontext.StopService(new Intent(AndroidGeraet.Kontext, typeof(KopierWache))); }
        catch (Java.Lang.Exception) { } // endet dann von selbst
    }

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        int sekunden = intent?.GetIntExtra(Dauer, 30) ?? 30;
        if (GetSystemService(NotificationService) is NotificationManager melder)
            melder.CreateNotificationChannel(new NotificationChannel(Kanal, T("Zwischenablage"), NotificationImportance.Low));
        var hinweis = new Notification.Builder(this, Kanal)
            .SetSmallIcon(Resource.Drawable.hinweis)!
            .SetContentTitle(T("Zwischenablage"))!
            .SetContentText(F($"Der kopierte Inhalt wird in {sekunden} Sekunden gelöscht."))!
            .Build()!;
        if (OperatingSystem.IsAndroidVersionAtLeast(34)) StartForeground(1, hinweis, ForegroundService.TypeShortService);
        else StartForeground(1, hinweis);
        // Eigene Uhr als zweites Netz, falls die Oberfläche inzwischen angehalten wurde
        _uhr ??= new Handler(Looper.MainLooper!);
        _uhr.RemoveCallbacksAndMessages(null);
        _uhr.PostDelayed(Aufraeumen, (sekunden + 5) * 1000L);
        return StartCommandResult.NotSticky;
    }

    /// <summary>Ein neueres Kopieren beendet diesen Dienst vorher, hier liegt also höchstens noch der eigene Text.</summary>
    private void Aufraeumen()
    {
        if (Interlocked.Exchange(ref _laeuft, 0) == 1)
            try { (GetSystemService(ClipboardService) as ClipboardManager)?.ClearPrimaryClip(); }
            catch (Java.Lang.Exception) { }
        StopSelf();
    }

    public override void OnDestroy()
    {
        _uhr?.RemoveCallbacksAndMessages(null);
        base.OnDestroy();
    }

    public override void OnTimeout(int startId) => Aufraeumen();
}
