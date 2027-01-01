using System.Text.Json;
using System.Text.Json.Serialization;
using Ylkm.Core.Krypto;
using Ylkm.Core.Modell;
using static Ylkm.Core.Sprache;

namespace Ylkm.Core.Speicherung;

// Zur Übersetzungszeit erzeugt: funktioniert auch in gekürzten EXE- und Android-Paketen.
// MaxDepth: je Verzeichnisebene 2 JSON-Ebenen, dazu Reserve (Standard wären nur 64).
[JsonSourceGenerationOptions(UseStringEnumConverter = true, Converters = [typeof(FeldtypUmsetzer)], MaxDepth = 2 * Tresorverwaltung.MaxTiefe + 56,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(TresorDokument))]
internal sealed partial class TresorJson : JsonSerializerContext;

/// <summary>Schreibt Feldtypen, die es in Version 1.5.0 noch nicht gab, als „Text“, siehe <see cref="TresorDokument.BicFelder"/>.</summary>
internal sealed class FeldtypUmsetzer : JsonConverter<Feldtyp>
{
    public override Feldtyp Read(ref Utf8JsonReader reader, Type typ, JsonSerializerOptions optionen) =>
        reader.TokenType == JsonTokenType.String && Enum.TryParse(reader.GetString(), out Feldtyp wert) && Enum.IsDefined(wert) ? wert : throw new JsonException();

    public static bool IstNeu(Feldtyp typ) => typ is Feldtyp.Bic or Feldtyp.MacAdresse or Feldtyp.IpAdresse;

    public override void Write(Utf8JsonWriter writer, Feldtyp wert, JsonSerializerOptions optionen) =>
        writer.WriteStringValue((IstNeu(wert) ? Feldtyp.Text : wert).ToString());
}

internal static class DokumentSerialisierung
{
    private const int Blockgroesse = 4096;

    public static GeheimerPuffer Schreiben(TresorDokument dokument)
    {
        var neue = dokument.Vorlagen.SelectMany(v => v.Felder).Select(f => (f.Id, f.Typ))
            .Concat(new Tresorverwaltung(dokument).AlleSchubladen.SelectMany(s => s.Felder).Select(f => (f.Id, f.Typ)))
            .Where(f => FeldtypUmsetzer.IstNeu(f.Typ)).ToLookup(f => f.Typ, f => f.Id);
        dokument.BicFelder = Liste(Feldtyp.Bic);
        dokument.MacFelder = Liste(Feldtyp.MacAdresse);
        dokument.IpFelder = Liste(Feldtyp.IpAdresse);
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

        List<Guid>? Liste(Feldtyp typ) => neue.Contains(typ) ? [.. neue[typ]] : null;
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
        NeueTypenZuordnen(dokument);
    }

    private static void NeueTypenZuordnen(TresorDokument dokument)
    {
        var typen = new Dictionary<Guid, Feldtyp>();
        Merken(dokument.BicFelder, Feldtyp.Bic);
        Merken(dokument.MacFelder, Feldtyp.MacAdresse);
        Merken(dokument.IpFelder, Feldtyp.IpAdresse);
        dokument.BicFelder = dokument.MacFelder = dokument.IpFelder = null;

        var felder = new Tresorverwaltung(dokument).AlleSchubladen.SelectMany(s => s.Felder).ToList();
        for (int i = 0; i < dokument.Vorlagen.Count; i++)
        {
            var alt = dokument.Vorlagen[i];
            var neu = alt.MitBicFeld();
            foreach (var feld in neu.Felder.Except(alt.Felder)) Merken(felder.Where(f => f.VorlagenFeldId == feld.Id).Select(f => f.Id), Feldtyp.Bic);
            if (neu.Felder.Any(f => typen.ContainsKey(f.Id))) neu = neu with { Felder = [.. neu.Felder.Select(f => f with { Typ = Typ(f.Id, f.Typ) })] };
            dokument.Vorlagen[i] = neu;
        }
        foreach (var feld in felder) feld.Typ = Typ(feld.Id, feld.Typ);

        Feldtyp Typ(Guid id, Feldtyp bisher) => bisher == Feldtyp.Text ? typen.GetValueOrDefault(id, bisher) : bisher;

        void Merken(IEnumerable<Guid>? ids, Feldtyp typ)
        {
            foreach (var id in ids ?? []) typen[id] = typ;
        }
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
        dokument.Vorlagen.InsertRange(0, Vorlage.Deutsch.Select(v => v.Kopie(v.Name)));

        foreach (var schublade in new Tresorverwaltung(dokument).AlleSchubladen)
        {
            var notizen = schublade.Felder.Where(f => IstNotizfeld(f.Bezeichnung, f.Typ, f.Sensibel)).ToList();
            schublade.Notizen = string.Join("\n", notizen.Select(f => f.Wert).Where(w => !string.IsNullOrWhiteSpace(w)));
            foreach (var feld in notizen) schublade.Felder.Remove(feld);

            // Unveränderter Aufbau einer mitgelieferten Vorlage: dieser zuordnen, bisher wurde das nicht vermerkt
            if (schublade.VorlageId is not null) continue;
            var passend = dokument.Vorlagen.Take(Vorlage.Deutsch.Count).FirstOrDefault(v =>
                v.Felder.Select(f => (f.Bezeichnung, f.Typ == Feldtyp.Bic ? Feldtyp.Text : f.Typ)).SequenceEqual(schublade.Felder.Select(f => (f.Bezeichnung, f.Typ))));
            if (passend is null) continue;
            schublade.VorlageId = passend.Id;
            for (int i = 0; i < passend.Felder.Count; i++)
            {
                schublade.Felder[i].VorlagenFeldId = passend.Felder[i].Id;
                schublade.Felder[i].Typ = passend.Felder[i].Typ;
            }
        }
    }

    public static TresorDokument Lesen(ReadOnlySpan<byte> json)
    {
        try
        {
            var dokument = JsonSerializer.Deserialize(json, TresorJson.Default.TresorDokument)
                ?? throw new TresorBeschaedigtException(T("Der Tresorinhalt ist leer."));
            if (dokument.Schema > TresorDokument.AktuellesSchema) throw new TresorVersionException();
            Aktualisieren(dokument);
            return dokument;
        }
        catch (JsonException)
        {
            // Ursache bewusst nicht weitergeben: Sie könnte Teile des Inhalts nennen.
            throw new TresorBeschaedigtException(T("Der Tresorinhalt konnte nicht gelesen werden."));
        }
    }
}
