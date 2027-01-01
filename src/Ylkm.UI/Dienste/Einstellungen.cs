using System.Text.Json;
using System.Text.Json.Serialization;
using Ylkm.Core.Speicherung;

namespace Ylkm.UI.Dienste;

public enum Erscheinung { WieWindows, Hell, Dunkel }

/// <param name="X">Bildschirmpunkte, wie Breite und Höhe unabhängig davon, ob das Fenster maximiert ist.</param>
public sealed record Fensterlage(int X, int Y, double Breite, double Hoehe, bool Maximiert);

/// <summary>Unverschlüsselt im Benutzerprofil. Hier darf nie etwas aus dem Tresor stehen.</summary>
public sealed class Einstellungen
{
    public string? LetzterTresor { get; set; }
    public Erscheinung Erscheinung { get; set; }

    /// <summary>„de“ oder „en“, null: wie das System.</summary>
    public string? Sprache { get; set; }

    /// <summary>Minuten ohne Eingabe bis zur automatischen Sperre.</summary>
    public int SperreNachMinuten { get; set; } = 5;

    /// <summary>Kennungen der Tresore, bei denen schon einmal gefragt wurde, ob der Fingerabdruck genutzt werden soll.</summary>
    public HashSet<string> FingerabdruckGefragt { get; set; } = [];

    /// <summary>Lage des Fensters beim letzten Schließen, null beim ersten Start.</summary>
    public Fensterlage? Fenster { get; set; }

    /// <summary>Breite des Tresorschubladenverzeichnisses.</summary>
    public double Verzeichnisbreite { get; set; } = 340;

    [JsonIgnore]
    public string Pfad { get; private set; } = "";

    public static string Standardpfad => PfadIn(Programminfo.Kuerzel);

    private static string PfadIn(string ordner) => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ordner, "einstellungen.json");

    /// <summary>Beim ersten Start unter dem neuen Namen gelten die Einstellungen aus „Passworttresor“ weiter.</summary>
    public static Einstellungen LadenMitUebernahme() => LadenMitUebernahme(Standardpfad, PfadIn("Passworttresor"));

    internal static Einstellungen LadenMitUebernahme(string pfad, string frueher)
    {
        if (File.Exists(pfad) || !File.Exists(frueher)) return Laden(pfad);
        var einstellungen = Laden(frueher);
        einstellungen.Pfad = pfad;
        einstellungen.Speichern();
        return einstellungen;
    }

    public static Einstellungen Laden(string pfad)
    {
        Einstellungen? geladen = null;
        try
        {
            if (File.Exists(pfad))
                geladen = JsonSerializer.Deserialize(File.ReadAllBytes(pfad), EinstellungenJson.Default.Einstellungen);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            // Unwichtig: Dann gelten die Vorgaben.
        }
        geladen ??= new Einstellungen();
        geladen.SperreNachMinuten = Math.Clamp(geladen.SperreNachMinuten, 1, 60);
        if (geladen.Verzeichnisbreite is not (>= 240 and <= 2000)) geladen.Verzeichnisbreite = 340;
        geladen.Pfad = pfad;
        return geladen;
    }

    public void Speichern()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Pfad)!);
            Dateihilfe.SicherSchreiben(Pfad, JsonSerializer.SerializeToUtf8Bytes(this, EinstellungenJson.Default.Einstellungen));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Unwichtig: Der Tresor muss beim nächsten Start nur neu ausgewählt werden.
        }
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(Einstellungen))]
internal sealed partial class EinstellungenJson : JsonSerializerContext;
