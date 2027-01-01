using static Ylkm.Core.Sprache;

namespace Ylkm.Core.Speicherung;

/// <summary>Gemeinsames für alle Dateien, die YLKM selbst schreibt.</summary>
public static class Dateihilfe
{
    /// <summary>
    /// Schreibt daneben, wartet, bis alles auf dem Datenträger ist, und ersetzt erst dann. Nach einem Stromausfall
    /// steht dort also der alte oder der neue Stand, nie ein halber.
    /// </summary>
    public static void SicherSchreiben(string pfad, ReadOnlySpan<byte> inhalt, bool ersetzen = true)
    {
        string temporaer = $"{pfad}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var datei = new FileStream(temporaer, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                datei.Write(inhalt);
                datei.Flush(flushToDisk: true);
            }
            File.Move(temporaer, pfad, overwrite: ersetzen);
        }
        finally
        {
            VersuchenZuLoeschen(temporaer); // ohne Wirkung, wenn das Verschieben geklappt hat
        }
    }

    /// <summary>Scheitert still, etwa in einem finally: Dort würde ein Fehler die eigentliche Ursache verdecken.</summary>
    public static void VersuchenZuLoeschen(string pfad)
    {
        try { File.Delete(pfad); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    /// <summary>Bricht ab, sobald die Grenze überschritten ist. Eine vorher genannte Länge kann falsch sein oder sich ändern.</summary>
    /// <returns>null, wenn es zu viel ist.</returns>
    public static byte[]? BegrenztLesen(Stream quelle, int hoechstens)
    {
        using var puffer = new MemoryStream(quelle.CanSeek ? (int)Math.Clamp(quelle.Length - quelle.Position, 0, hoechstens) : 0);
        byte[] block = new byte[81920];
        for (int n; (n = quelle.Read(block)) > 0;)
        {
            if (puffer.Length + n > hoechstens) return null;
            puffer.Write(block, 0, n);
        }
        return puffer.Length == puffer.Capacity ? puffer.GetBuffer() : puffer.ToArray();
    }

    /// <summary>Tresordatei mit der dafür geltenden Obergrenze.</summary>
    /// <exception cref="TresorBeschaedigtException"/>
    public static byte[] TresorLesen(Stream quelle) => BegrenztLesen(quelle, Krypto.Tresorformat.MaxDateigroesse)
        ?? throw new TresorBeschaedigtException(T("Die Datei ist zu groß für eine Tresordatei."));
}
