using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ylkm.Core;
using Ylkm.Core.Modell;
using Ylkm.Core.Speicherung;

namespace Ylkm.UI.Dienste;

/// <summary>
/// Gemeinsame Vorlagen aller Tresore dieses Benutzerkontos. Enthält nur Namen und Feldaufbau, nie Inhalte.
/// Weil auch Namen etwas verraten können, liegt die Datei verschlüsselt für das Windows-Benutzerkonto vor.
/// </summary>
/// <param name="pfad">null: nur für die Dauer des Programmlaufs.</param>
public sealed class Vorlagensammlung(string? pfad = null, Plattform? plattform = null)
{
    internal sealed class Inhalt
    {
        public List<Vorlage> Vorlagen { get; set; } = [.. Vorlage.Mitgeliefert];

        /// <summary>Bewusst gelöschte Namen, damit ein anderer Tresor sie nicht wieder einbringt.</summary>
        public HashSet<string> Entfernt { get; set; } = [];
    }

    private Inhalt? _inhalt;

    public static string Standardpfad => Path.Combine(Path.GetDirectoryName(Einstellungen.Standardpfad)!, "vorlagen.dat");

    public IReadOnlyList<Vorlage> FuerNeuenTresor => Laden().Vorlagen;

    /// <param name="Uebernommen">Namen der Vorlagen, die im Tresor neu oder geändert sind.</param>
    /// <param name="Geaendert">Der Tresor muss gespeichert werden.</param>
    public sealed record Ergebnis(IReadOnlyList<string> Uebernommen, bool Geaendert);

    /// <summary>
    /// Beim Öffnen eines Tresors, in beide Richtungen: Der Tresor erhält neue und neuere Vorlagen, die Sammlung ebenso.
    /// Gelöscht wird dabei nichts.
    /// </summary>
    public Ergebnis Abgleichen(Tresorverwaltung tresor)
    {
        var inhalt = Laden();
        var uebernommen = new List<string>();
        bool tresorGeaendert = false, sammlungGeaendert = false;

        foreach (var eigene in tresor.Dokument.Vorlagen.ToList())
        {
            int i = inhalt.Vorlagen.FindIndex(v => v.Id == eigene.Id);
            if (i < 0) i = inhalt.Vorlagen.FindIndex(v => Gleich(v.Name, eigene.Name));
            if (i < 0)
            {
                if (inhalt.Entfernt.Contains(Schluessel(eigene.Name))) continue;
                inhalt.Vorlagen.Add(eigene);
                sammlungGeaendert = true;
                continue;
            }

            var andere = inhalt.Vorlagen[i];
            tresorGeaendert |= tresor.KennungenAngleichen(eigene.Id, andere);
            if (tresor.VorlageSuchen(andere.Id) is not { } jetzt || jetzt.HatGleichenInhalt(andere)) continue;
            try
            {
                int vergleich = Rang(jetzt).CompareTo(Rang(andere));
                if (vergleich < 0) tresor.FassungUebernehmen(andere);
                else if (vergleich == 0)
                {
                    // Beide vor Version 1.3.2 angepasst, unbekannt welche zuletzt: Felder beider behalten
                    tresor.VorlageAendern(jetzt.Id, jetzt.Name,
                        [.. jetzt.Felder, .. andere.Felder.Where(a => jetzt.Felder.All(f => f.Id != a.Id && !Gleich(f.Bezeichnung, a.Bezeichnung)))]);
                }
                var danach = tresor.VorlageSuchen(jetzt.Id)!;
                if (!danach.HatGleichenInhalt(jetzt))
                {
                    tresorGeaendert = true;
                    uebernommen.Add(danach.Name);
                }
                if (vergleich >= 0)
                {
                    inhalt.Vorlagen[i] = danach;
                    sammlungGeaendert = true;
                }
            }
            catch (TresorException)
            {
                // Der neue Name ist in diesem Tresor schon anders vergeben: Dann bleibt hier alles beim Alten.
            }
        }

        foreach (var fremde in inhalt.Vorlagen)
        {
            if (tresor.Dokument.Vorlagen.Any(v => v.Id == fremde.Id || Gleich(v.Name, fremde.Name))) continue;
            tresor.VorlageHinzufuegen(fremde);
            tresorGeaendert = true;
            uebernommen.Add(fremde.Name);
        }

        if (sammlungGeaendert) Speichern(inhalt);
        return new Ergebnis(uebernommen, tresorGeaendert);
    }

    /// <summary>Überträgt Änderungen, die gerade in einem Tresor gespeichert wurden.</summary>
    public void Uebertragen(IReadOnlyList<Vorlage> vorher, IReadOnlyList<Vorlage> nachher)
    {
        var weg = vorher.Where(a => nachher.All(n => n.Id != a.Id)).ToList();
        var geaendert = nachher.Where(n => !vorher.Contains(n)).ToList();
        if (weg.Count == 0 && geaendert.Count == 0) return;

        var inhalt = Laden();
        foreach (var v in weg)
        {
            inhalt.Vorlagen.RemoveAll(a => a.Id == v.Id || Gleich(a.Name, v.Name));
            inhalt.Entfernt.Add(Schluessel(v.Name));
        }
        foreach (var v in geaendert)
        {
            int i = inhalt.Vorlagen.FindIndex(a => a.Id == v.Id || Gleich(a.Name, v.Name));
            inhalt.Vorlagen.RemoveAll(a => a.Id == v.Id || Gleich(a.Name, v.Name));
            inhalt.Vorlagen.Insert(i < 0 ? inhalt.Vorlagen.Count : Math.Min(i, inhalt.Vorlagen.Count), v);
            inhalt.Entfernt.Remove(Schluessel(v.Name));
        }
        Speichern(inhalt);
    }

    // Ohne Zeitpunkt geht eine angepasste Vorlage vor der unveränderten mitgelieferten
    private static DateTimeOffset Rang(Vorlage v) =>
        v.GeaendertAm ?? (v.IstMitgeliefert ? DateTimeOffset.MinValue : DateTimeOffset.MinValue.AddDays(1));

    private static string Schluessel(string name) => name.Trim().ToUpperInvariant();
    private static bool Gleich(string a, string b) => Schluessel(a) == Schluessel(b);

    // Jedes Mal frisch, falls das Programm zweimal läuft
    private Inhalt Laden()
    {
        if (pfad is null) return _inhalt ??= new Inhalt();
        try
        {
            if (File.Exists(pfad) && plattform?.Entschuetzen(File.ReadAllBytes(pfad)) is { } klar)
                try
                {
                    if (JsonSerializer.Deserialize(klar, SammlungJson.Default.Inhalt) is { } gelesen)
                    {
                        gelesen.Vorlagen = [.. gelesen.Vorlagen.Select(v => v.MitBicFeld())];
                        return gelesen;
                    }
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(klar);
                }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            // Nicht lesbar: Dann gelten die Standardvorlagen. Die Vorlagen in den Tresoren sind davon nicht betroffen.
        }
        return new Inhalt();
    }

    private void Speichern(Inhalt inhalt)
    {
        _inhalt = inhalt;
        if (pfad is null || plattform is null) return;
        byte[] klar = JsonSerializer.SerializeToUtf8Bytes(inhalt, SammlungJson.Default.Inhalt);
        byte[]? daten = plattform.Schuetzen(klar);
        CryptographicOperations.ZeroMemory(klar);
        if (daten is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(pfad)!);
            Dateihilfe.SicherSchreiben(pfad, daten);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Unwichtig: Im Tresor ist die Vorlage gespeichert, nur andere Tresore kennen sie noch nicht.
        }
    }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(Vorlagensammlung.Inhalt))]
internal sealed partial class SammlungJson : JsonSerializerContext;
