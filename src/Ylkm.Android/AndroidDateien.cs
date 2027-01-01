using Android.App;
using Android.Content;
using Android.Provider;
using Ylkm.Core.Speicherung;
using Ylkm.UI.Dienste;
using Adresse = Android.Net.Uri;
using static Ylkm.Core.Sprache;

namespace Ylkm.Android;

/// <summary>Ein Ort ist hier eine content-Adresse, für die der Benutzer dauerhaft Zugriff erteilt hat.</summary>
internal sealed class AndroidDateien : Dateizugriff
{
    private static ContentResolver Aufloeser => AndroidGeraet.Kontext.ContentResolver!;
    private static string Backupordner => Path.Combine(AndroidGeraet.Kontext.NoBackupFilesDir!.AbsolutePath, "Backups");

    public override ITresorSpeicher Speicher(string ort) => new Dokumentspeicher(new Dokument(ort), ort, Backupordner);
    public override bool Vorhanden(string? ort) => ort is not null && new Dokument(ort).Laenge is not null;
    public override string Dateiname(string ort) => new Dokument(ort).Name;
    public override string OrtFuerNeuen(string ort) => ort;
    public override string? BackupOrdner(string ort) => null;

    public override string Anzeigeort(string ort) => Adresse.Parse(ort) is not { } a ? "" : a.Authority switch
    {
        // Kennung "primary:Documents/Tresore/x.ylkm"
        "com.android.externalstorage.documents" when a.LastPathSegment is { } id && id.Split(':', 2) is [var laufwerk, var pfad] =>
            (laufwerk == "primary" ? T("Interner Speicher") : T("Speicherkarte")) + "/" + pfad,
        "com.android.providers.downloads.documents" => "Downloads/" + Dateiname(ort),
        _ => Dateiname(ort),
    };

    public override void NeuenVerwerfen(string ort)
    {
        try
        {
            if (new Dokument(ort).Laenge is 0) DocumentsContract.DeleteDocument(Aufloeser, Adresse.Parse(ort)!);
        }
        catch (Java.Lang.Exception) { } // dann bleibt eine leere Datei zurück
    }

    public override Stream Lesen(string ort) => new Dokument(ort).Oeffnen("r");
    public override void Verwerfen(string ort)
    {
        try { DocumentsContract.DeleteDocument(Aufloeser, Adresse.Parse(ort)!); }
        catch (Java.Lang.Exception)
        {
            try { new Dokument(ort).Ueberschreiben([]); } // löschen verboten: wenigstens leeren
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    public override Stream Schreiben(string ort) => new Dokument(ort).Oeffnen("wt");

    public override IReadOnlyList<Backupstand>? InterneBackups()
    {
        if (!Directory.Exists(Backupordner)) return [];
        var alle = new List<Backupstand>();
        foreach (string datei in Directory.EnumerateFiles(Backupordner, "*" + DateiSpeicher.Dateiendung, SearchOption.AllDirectories))
            if (DateiSpeicher.BackupZerlegen(datei) is { } b) alle.Add(new Backupstand(b.Name, b.Zeitpunkt, datei));
        return [.. alle.OrderByDescending(b => b.Zeitpunkt)];
    }

    private sealed class Dokument(string ort) : IDokument
    {
        private readonly Adresse _adresse = Adresse.Parse(ort)!;

        public string Name => Abfragen(IOpenableColumns.DisplayName, z => z.GetString(0)) ?? "Tresor" + DateiSpeicher.Dateiendung;

        public long? Laenge
        {
            get
            {
                // Manche Speicherorte nennen keine oder eine veraltete Größe, daher die Datei selbst fragen
                try
                {
                    using var datei = Aufloeser.OpenAssetFileDescriptor(_adresse, "r");
                    if (datei is null) return null;
                    if (datei.Length >= 0) return datei.Length;
                    using var strom = Oeffnen("r");
                    long laenge = 0;
                    byte[] block = new byte[81920];
                    // Mehr als erlaubt muss niemand zählen, das Lesen lehnt es dann ab
                    for (int n; laenge <= int.MaxValue && (n = strom.Read(block)) > 0;) laenge += n;
                    return laenge;
                }
                catch (Java.Lang.Exception) { return null; }
                catch (IOException) { return null; }
                catch (UnauthorizedAccessException) { return null; }
            }
        }

        private T? Abfragen<T>(string spalte, Func<global::Android.Database.ICursor, T?> lesen)
        {
            try
            {
                using var zeiger = Aufloeser.Query(_adresse, [spalte], null, null, null);
                return zeiger is not null && zeiger.MoveToFirst() && !zeiger.IsNull(0) ? lesen(zeiger) : default;
            }
            catch (Java.Lang.Exception) { return default; }
        }

        public Stream Oeffnen(string art)
        {
            try
            {
                return (art == "r" ? Aufloeser.OpenInputStream(_adresse) : Aufloeser.OpenOutputStream(_adresse, art))
                    ?? throw new IOException(T("Der Speicherort antwortet nicht."));
            }
            catch (Java.Lang.SecurityException) { throw new UnauthorizedAccessException(); }
            catch (Java.IO.FileNotFoundException) { throw new FileNotFoundException(); }
            catch (Java.Lang.Exception e) { throw new IOException(e.Message); }
        }

        public byte[] Lesen()
        {
            using var strom = Oeffnen("r");
            try { return Dateihilfe.TresorLesen(strom); }
            catch (Java.Lang.Exception e) { throw new IOException(e.Message); }
        }

        public void Ueberschreiben(ReadOnlySpan<byte> inhalt)
        {
            // t: Ein kürzerer Inhalt darf keinen Rest des alten übrig lassen
            try
            {
                using var datei = Aufloeser.OpenFileDescriptor(_adresse, "wt") ?? throw new IOException(T("Der Speicherort antwortet nicht."));
                using var strom = new Java.IO.FileOutputStream(datei.FileDescriptor);
                strom.Write(inhalt.ToArray());
                strom.Flush();
                // Erst zurückkehren, wenn alles auf dem Datenträger ist. Speicherorte im Netz kennen das nicht.
                try { datei.FileDescriptor!.Sync(); }
                catch (Java.IO.SyncFailedException) { }
                strom.Close();
            }
            catch (Java.Lang.SecurityException) { throw new UnauthorizedAccessException(); }
            catch (Java.IO.FileNotFoundException) { throw new FileNotFoundException(); }
            catch (Java.Lang.Exception e) { throw new IOException(e.Message); }
        }
    }
}

/// <summary>Dateiauswahl von Android. Die App sieht nur, was hier ausgewählt wurde.</summary>
internal sealed class AndroidDateiauswahl(Func<Activity?> aktivitaet) : IDateiauswahl
{
    private const int Anfrage = 4711;
    private const string Beliebig = "*/*", Tresorart = "application/octet-stream";
    private TaskCompletionSource<Intent?>? _wartet;

    public void Erledigt(int anfrage, Intent? daten)
    {
        if (anfrage == Anfrage) _wartet?.TrySetResult(daten);
    }

    // Android kennt die Endung .ylkm nicht und kann deshalb nicht danach filtern
    public Task<string?> OeffnenAsync() => WaehlenAsync(new Intent(Intent.ActionOpenDocument).SetType(Beliebig)!, dauerhaft: true);

    public Task<string?> NeuAsync(string vorschlag = "Mein Tresor") =>
        WaehlenAsync(Anlegen(vorschlag + DateiSpeicher.Dateiendung, Tresorart), dauerhaft: true);

    public Task<string?> ImportAsync() => WaehlenAsync(new Intent(Intent.ActionOpenDocument).SetType(Beliebig)!, dauerhaft: false);

    public Task<string?> SchluesseldateiAsync() => ImportAsync();

    public Task<string?> ExportAsync(string vorschlag, string endung) =>
        WaehlenAsync(Anlegen($"{vorschlag}.{endung}", endung switch { "csv" => "text/csv", "xml" => "text/xml", _ => "text/html" }), dauerhaft: false);

    private static Intent Anlegen(string name, string art) => new Intent(Intent.ActionCreateDocument).SetType(art)!.PutExtra(Intent.ExtraTitle, name)!;

    private async Task<string?> WaehlenAsync(Intent absicht, bool dauerhaft)
    {
        if (aktivitaet() is not { } a) return null;
        absicht.AddCategory(Intent.CategoryOpenable);
        const ActivityFlags rechte = ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission;
        if (dauerhaft) absicht.AddFlags(rechte | ActivityFlags.GrantPersistableUriPermission);
        _wartet?.TrySetResult(null);
        _wartet = new TaskCompletionSource<Intent?>();
        try { a.StartActivityForResult(absicht, Anfrage); }
        catch (ActivityNotFoundException) { return null; }
        if ((await _wartet.Task)?.Data is not { } adresse) return null;
        if (dauerhaft)
            try { AndroidGeraet.Kontext.ContentResolver!.TakePersistableUriPermission(adresse, rechte); }
            catch (Java.Lang.SecurityException) { } // dann muss die Datei nach einem Neustart erneut gewählt werden
        return adresse.ToString();
    }
}
