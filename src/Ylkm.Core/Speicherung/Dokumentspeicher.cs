using System.Security.Cryptography;
using static Ylkm.Core.Sprache;

namespace Ylkm.Core.Speicherung;

/// <summary>
/// Eine Datei, die über eine Auswahl des Betriebssystems freigegeben wurde (Android). Es gibt nur diese eine Datei:
/// Der Ordner daneben ist nicht zugänglich, und sie lässt sich nur überschreiben, nicht in einem Schritt ersetzen.
/// </summary>
public interface IDokument
{
    /// <summary>Mit Dateiendung.</summary>
    string Name { get; }

    /// <summary>null, wenn es die Datei nicht mehr gibt oder der Zugriff entzogen wurde.</summary>
    long? Laenge { get; }

    byte[] Lesen();
    void Ueberschreiben(ReadOnlySpan<byte> inhalt);
}

/// <summary>
/// Tresor in einem <see cref="IDokument"/>. Backups liegen im geschützten Ordner der Anwendung. Weil ein Abbruch mitten im
/// Überschreiben die Datei zerstören würde, liegt der neue Stand vorher vollständig daneben und wird beim nächsten Lesen nachgeholt.
/// Alles hier ist bereits verschlüsselt.
/// </summary>
public sealed class Dokumentspeicher : ITresorSpeicher
{
    private readonly IDokument _dokument;
    private readonly string _angefangen;
    private readonly DateiSpeicher _kopie;

    /// <summary>Stand vor einem fehlgeschlagenen Schreiben, bis es gelingt. Sonst gälte der eigene halbe Stand als fremde Änderung.</summary>
    private byte[]? _vorFehler;

    /// <param name="ort">Unverwechselbare Adresse der Datei. Bestimmt, welche Backups dazugehören.</param>
    /// <param name="ordner">Nur für diese Anwendung zugänglich.</param>
    public Dokumentspeicher(IDokument dokument, string ort, string ordner, TimeProvider? zeit = null)
    {
        _dokument = dokument;
        string kennung = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(ort)));
        string eigener = Path.Combine(ordner, kennung), frueher = Path.Combine(ordner, kennung[..16]); // bis 1.5.1 gekürzt
        if (Directory.Exists(frueher) && !Directory.Exists(eigener)) Directory.Move(frueher, eigener);
        _angefangen = Path.Combine(eigener, "angefangen.bin");
        // Verwaltet die Backups genauso wie unter Windows; die Datei selbst dient nur als Vorlage für die Namen
        _kopie = new DateiSpeicher(Path.Combine(eigener, SichererName(dokument.Name)), zeit);
    }

    /// <summary>Eine leere Datei hat die Auswahl gerade erst angelegt, sie zählt nicht als Tresor.</summary>
    public bool Vorhanden => _dokument.Laenge is > 0 || (_dokument.Laenge is 0 && File.Exists(_angefangen));

    public byte[] Lesen()
    {
        if (_dokument.Laenge is not { } laenge) throw new FileNotFoundException();
        if (laenge > Krypto.Tresorformat.MaxDateigroesse) throw new TresorBeschaedigtException(T("Die Datei ist zu groß für eine Tresordatei."));
        byte[] inhalt = _dokument.Lesen();
        return File.Exists(_angefangen) ? Nachholen(inhalt) : inhalt;
    }

    public void Schreiben(ReadOnlySpan<byte> inhalt, bool mitBackup)
    {
        byte[] bisher = _vorFehler ?? (_dokument.Laenge is > 0 ? _dokument.Lesen() : []);
        if (mitBackup && bisher.Length > 0) BackupAnlegen(bisher);

        Directory.CreateDirectory(Path.GetDirectoryName(_angefangen)!);
        using (var datei = new FileStream(_angefangen, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            // Länge und Inhalt des bisherigen Stands, Prüfsumme und Inhalt des neuen
            datei.Write(BitConverter.GetBytes(bisher.Length));
            datei.Write(bisher);
            datei.Write(SHA256.HashData(inhalt));
            datei.Write(inhalt);
            datei.Flush(flushToDisk: true);
        }
        _vorFehler = bisher;
        _dokument.Ueberschreiben(inhalt);
        if (!_dokument.Lesen().AsSpan().SequenceEqual(inhalt)) throw new IOException(T("Die Datei wurde nicht vollständig geschrieben."));
        _vorFehler = null;
        File.Delete(_angefangen);
    }

    public void BackupsLoeschen() => _kopie.BackupsLoeschen();

    /// <summary>Neuestes zuerst.</summary>
    public IReadOnlyList<string> Backups() => _kopie.Backups();

    /// <summary>Entscheidet, ob der zuletzt begonnene Stand noch in die Datei gehört.</summary>
    private byte[] Nachholen(byte[] vorhanden)
    {
        byte[] gemerkt = [];
        using (var datei = File.OpenRead(_angefangen))
            // Enthält höchstens zwei Stände. Zu viel oder Unlesbares zählt wie ein abgebrochenes Vormerken.
            gemerkt = Dateihilfe.BegrenztLesen(datei, 2 * Krypto.Tresorformat.MaxDateigroesse - 1 + 64) ?? [];
        byte[] bisher = [];
        byte[]? neu = null; // bleibt so, wenn schon das Vormerken abgebrochen wurde, dann ist die Datei unberührt
        if (gemerkt.Length > sizeof(int) && BitConverter.ToInt32(gemerkt) is >= 0 and var laenge
            && (long)sizeof(int) + laenge + SHA256.HashSizeInBytes is var kopf && gemerkt.Length > kopf)
        {
            var rest = gemerkt.AsSpan((int)kopf);
            if (SHA256.HashData(rest).AsSpan().SequenceEqual(gemerkt.AsSpan((int)kopf - SHA256.HashSizeInBytes, SHA256.HashSizeInBytes)))
                (bisher, neu) = (gemerkt[sizeof(int)..(sizeof(int) + laenge)], rest.ToArray());
        }
        if (neu is not null && !vorhanden.AsSpan().SequenceEqual(neu))
        {
            if (Abgebrochen(vorhanden, bisher, neu))
            {
                if (_vorFehler is not null) return _vorFehler; // läuft noch, das nächste Speichern bringt es in Ordnung
                _dokument.Ueberschreiben(neu);
                if (!_dokument.Lesen().AsSpan().SequenceEqual(neu)) return neu; // beim nächsten Speichern erneut
                vorhanden = neu;
            }
            else BackupAnlegen(neu); // inzwischen von einem anderen Gerät geändert: nichts überschreiben, aber auch nichts verlieren
        }
        File.Delete(_angefangen);
        return vorhanden;
    }

    /// <summary>
    /// true, wenn die Datei unberührt oder nur ein Anfang des neuen Stands angekommen ist. Je nach Speicherort steht dahinter
    /// nichts oder noch der Rest des bisherigen.
    /// </summary>
    private static bool Abgebrochen(byte[] vorhanden, byte[] bisher, byte[] neu)
    {
        int gleich = vorhanden.AsSpan().CommonPrefixLength(neu);
        return gleich == vorhanden.Length
            || (vorhanden.Length == bisher.Length && vorhanden.AsSpan(gleich).SequenceEqual(bisher.AsSpan(gleich)));
    }

    private void BackupAnlegen(byte[] inhalt)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_kopie.Pfad)!);
        Dateihilfe.SicherSchreiben(_kopie.Pfad, inhalt);
        try { _kopie.AlsBackupAblegen(); }
        finally { Dateihilfe.VersuchenZuLoeschen(_kopie.Pfad); }
    }

    private static string SichererName(string name)
    {
        string stamm = string.Concat(Path.GetFileNameWithoutExtension(name).Select(z => char.IsControl(z) || "/\\:*?\"<>|".Contains(z) ? '_' : z)).Trim();
        return (stamm.Length == 0 ? "Tresor" : stamm.Length > 80 ? stamm[..80] : stamm) + DateiSpeicher.Dateiendung;
    }
}
