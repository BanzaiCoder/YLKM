using System.Text.Json.Serialization;

namespace Ylkm.Core.Modell;

/// <summary>Der gesamte entschlüsselte Tresorinhalt.</summary>
public sealed class TresorDokument
{
    /// <summary>
    /// 2: Tresorschubladen verweisen auf ihre Vorlage (ab v0.4).
    /// 3: Notizen in jeder Tresorschublade, mitgelieferte Vorlagen liegen im Tresor (ab v1.1).
    /// </summary>
    public const int AktuellesSchema = 3;

    public int Schema { get; set; } = AktuellesSchema;

    /// <summary>Unsichtbare oberste Ebene des Tresorschubladenverzeichnisses.</summary>
    public Verzeichnis Wurzel { get; init; } = new() { Name = "Tresor" };

    public List<PapierkorbEintrag> Papierkorb { get; init; } = [];

    /// <summary>Alle Vorlagen außer „Leer“. Der Name in der Datei stammt aus früheren Versionen.</summary>
    [JsonPropertyName("EigeneVorlagen")]
    public List<Vorlage> Vorlagen { get; init; } = [];

    /// <summary>
    /// Nur in der Datei: Felder vom Typ BIC/SWIFT. Dort stehen sie als „Text“, weil ältere Programmversionen
    /// an einem unbekannten Feldtyp scheitern würden. Diese Liste überlesen sie einfach.
    /// </summary>
    public List<Guid>? BicFelder { get; set; }

    /// <summary>Wie <see cref="BicFelder"/>, für MAC-Adressen.</summary>
    public List<Guid>? MacFelder { get; set; }

    /// <summary>Wie <see cref="BicFelder"/>, für IP-Adressen.</summary>
    public List<Guid>? IpFelder { get; set; }

    /// <summary>
    /// Kennungen der Favoriten in selbst gewählter Reihenfolge. Was hier fehlt, folgt in der Reihenfolge des Baums.
    /// Ältere Programmversionen überlesen diese Angabe.
    /// </summary>
    public List<Guid>? FavoritenReihenfolge { get; set; }

    /// <summary>Neuer Tresor mit den mitgelieferten Vorlagen.</summary>
    public static TresorDokument Neu(IReadOnlyList<Vorlage>? vorlagen = null) =>
        new() { Vorlagen = [.. vorlagen ?? Vorlage.Mitgeliefert] };
}

public sealed class Verzeichnis
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Name { get; set; }
    public List<Verzeichnis> Unterverzeichnisse { get; init; } = [];
    public List<Tresorschublade> Schubladen { get; init; } = [];
}

public sealed class Tresorschublade
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Name { get; set; }
    public List<Feld> Felder { get; init; } = [];

    /// <summary>Freier Text ohne eigenes Feld. Nicht sensibel: wird offen angezeigt und durchsucht.</summary>
    public string Notizen { get; set; } = "";

    /// <summary>
    /// Woher Zeilen der Notizen stammen, die ein Vorlagenwechsel dorthin gelegt hat. Damit finden sie in ihr Feld zurück.
    /// Ältere Programmversionen überlesen diese Angabe.
    /// </summary>
    public List<Notizherkunft>? NotizHerkunft { get; set; }

    /// <summary>Vorlage, aus der die Tresorschublade stammt, sonst null.</summary>
    public Guid? VorlageId { get; set; }

    /// <summary>Erscheint zusätzlich im Verzeichnis „Favoriten“. Ältere Programmversionen überlesen diese Angabe.</summary>
    public bool IstFavorit { get; set; }
    public DateTimeOffset ErstelltAm { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset GeaendertAm { get; set; } = DateTimeOffset.UtcNow;
}

/// <param name="Text">Genau so, wie es in den Notizen steht.</param>
public sealed record Notizherkunft(string Bezeichnung, Feldtyp Typ, string Text);

/// <summary>Enthält entweder ein Verzeichnis (samt Inhalt) oder eine Tresorschublade.</summary>
public sealed class PapierkorbEintrag
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public DateTimeOffset GeloeschtAm { get; init; } = DateTimeOffset.UtcNow;
    public Guid HerkunftId { get; init; }
    public Verzeichnis? Verzeichnis { get; init; }
    public Tresorschublade? Schublade { get; init; }
}
