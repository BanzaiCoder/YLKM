using System.Text.Json;
using System.Text.Json.Serialization;
using Ylkm.Core.Krypto;
using Ylkm.Core.Modell;

namespace Ylkm.Core.Speicherung;

// Zur Übersetzungszeit erzeugt: funktioniert auch in gekürzten EXE- und Android-Paketen.
// MaxDepth: je Verzeichnisebene 2 JSON-Ebenen, dazu Reserve (Standard wären nur 64).
[JsonSourceGenerationOptions(UseStringEnumConverter = true, MaxDepth = 2 * Tresorverwaltung.MaxTiefe + 56,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(TresorDokument))]
internal sealed partial class TresorJson : JsonSerializerContext;

internal static class DokumentSerialisierung
{
    private const int Blockgroesse = 4096;

    public static GeheimerPuffer Schreiben(TresorDokument dokument)
    {
        var puffer = new GeheimerPuffer();
        try
        {
            using (var writer = new Utf8JsonWriter(puffer, new JsonWriterOptions { MaxDepth = TresorJson.Default.Options.MaxDepth }))
                JsonSerializer.Serialize(writer, dokument, TresorJson.Default.TresorDokument);
            puffer.AuffuellenAuf(Blockgroesse);
            return puffer;
        }
        catch
        {
            puffer.Dispose();
            throw;
        }
    }

    /// <summary>Bringt Tresore älterer Programmversionen auf den aktuellen Aufbau.</summary>
    private static void Aktualisieren(TresorDokument dokument)
    {
        if (dokument.Schema < 2)
        {
            // Vorlagen hatten noch keine Kennungen
            for (int i = 0; i < dokument.Vorlagen.Count; i++)
            {
                var alt = dokument.Vorlagen[i];
                dokument.Vorlagen[i] = alt.Kopie(alt.Name);
            }
        }
        if (dokument.Schema < 3) AufSchema3(dokument);
        dokument.Schema = TresorDokument.AktuellesSchema;
    }

    private static void AufSchema3(TresorDokument dokument)
    {
        // Das Feld "Notizen" der alten Vorlagen geht im neuen Notizenbereich auf
        static bool IstNotizfeld(string bezeichnung, Feldtyp typ, bool sensibel) =>
            bezeichnung.Trim() == "Notizen" && typ == Feldtyp.TextMehrzeilig && !sensibel;

        for (int i = 0; i < dokument.Vorlagen.Count; i++)
        {
            var v = dokument.Vorlagen[i];
            dokument.Vorlagen[i] = v with { Felder = [.. v.Felder.Where(f => !IstNotizfeld(f.Bezeichnung, f.Typ, f.Sensibel))] };
        }
        dokument.Vorlagen.InsertRange(0, Vorlage.Mitgeliefert.Select(v => v.Kopie(v.Name)));

        foreach (var schublade in new Tresorverwaltung(dokument).AlleSchubladen)
        {
            var notizen = schublade.Felder.Where(f => IstNotizfeld(f.Bezeichnung, f.Typ, f.Sensibel)).ToList();
            schublade.Notizen = string.Join("\n", notizen.Select(f => f.Wert).Where(w => !string.IsNullOrWhiteSpace(w)));
            foreach (var feld in notizen) schublade.Felder.Remove(feld);

            // Unveränderter Aufbau einer mitgelieferten Vorlage: dieser zuordnen, bisher wurde das nicht vermerkt
            if (schublade.VorlageId is not null) continue;
            var passend = dokument.Vorlagen.Take(Vorlage.Mitgeliefert.Count).FirstOrDefault(v =>
                v.Felder.Select(f => (f.Bezeichnung, f.Typ)).SequenceEqual(schublade.Felder.Select(f => (f.Bezeichnung, f.Typ))));
            if (passend is null) continue;
            schublade.VorlageId = passend.Id;
            for (int i = 0; i < passend.Felder.Count; i++) schublade.Felder[i].VorlagenFeldId = passend.Felder[i].Id;
        }
    }

    public static TresorDokument Lesen(ReadOnlySpan<byte> json)
    {
        try
        {
            var dokument = JsonSerializer.Deserialize(json, TresorJson.Default.TresorDokument)
                ?? throw new TresorBeschaedigtException("Der Tresorinhalt ist leer.");
            if (dokument.Schema > TresorDokument.AktuellesSchema) throw new TresorVersionException();
            Aktualisieren(dokument);
            return dokument;
        }
        catch (JsonException)
        {
            // Ursache bewusst nicht weitergeben: Sie könnte Teile des Inhalts nennen.
            throw new TresorBeschaedigtException("Der Tresorinhalt konnte nicht gelesen werden.");
        }
    }
}
