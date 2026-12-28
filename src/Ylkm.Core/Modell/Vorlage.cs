using System.Security.Cryptography;
using System.Text;

namespace Ylkm.Core.Modell;

public sealed record VorlagenFeld(string Bezeichnung, Feldtyp Typ, bool Sensibel)
{
    /// <summary>Bleibt beim Umbenennen gleich. Felder in Tresorschubladen verweisen darauf.</summary>
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <param name="verknuepfen">Mit Verweis auf die Vorlage, damit spätere Änderungen an ihr ankommen.</param>
    public Feld AlsFeld(bool verknuepfen) => new()
    {
        Bezeichnung = Bezeichnung, Typ = Typ, Sensibel = Sensibel, VorlagenFeldId = verknuepfen ? Id : null,
    };
}

/// <summary>Feldaufbau einer Tresorschublade ohne Werte.</summary>
public sealed record Vorlage(string Name, IReadOnlyList<VorlagenFeld> Felder)
{
    /// <summary>In allen Tresoren gleich, damit eine Änderung oder Umbenennung überall ankommt.</summary>
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary>Beim Abgleich zwischen Tresoren gilt die neuere Fassung. null: seit Version 1.3.2 nicht geändert.</summary>
    public DateTimeOffset? GeaendertAm { get; init; }

    public bool HatGleichenInhalt(Vorlage andere) => Name == andere.Name && Felder.Select(Aufbau).SequenceEqual(andere.Felder.Select(Aufbau));

    private static (string, Feldtyp, bool) Aufbau(VorlagenFeld f) => (f.Bezeichnung, f.Typ, f.Sensibel);

    /// <summary>Grundausstattung neuer Tresore. Im Tresor sind es normale, änderbare Vorlagen.</summary>
    public static IReadOnlyList<Vorlage> Mitgeliefert { get; } = MitFestenKennungen(
    [
        new("Account-Login",
        [
            F("Webadresse", Feldtyp.Webadresse),
            F("Benutzername", Feldtyp.Text),
            F("E-Mail", Feldtyp.Email),
            F("Passwort", Feldtyp.Passwort),
        ]),
        new("Bankverbindung",
        [
            F("Bank", Feldtyp.Text),
            F("Kontoinhaber", Feldtyp.Text),
            F("IBAN", Feldtyp.Iban),
            F("BIC", Feldtyp.Text),
            F("Online-Banking", Feldtyp.Webadresse),
            F("Zugangsnummer", Feldtyp.Text),
            F("PIN", Feldtyp.Pin),
            F("Telefon Sperrung", Feldtyp.Telefonnummer),
        ]),
        new("Kreditkarte",
        [
            F("Karteninhaber", Feldtyp.Text),
            F("Kartennummer", Feldtyp.Kreditkartennummer),
            // Text statt Datum, da nur Monat/Jahr
            F("Gültig bis (MM/JJ)", Feldtyp.Text),
            F("Prüfnummer", Feldtyp.Pin),
            F("PIN", Feldtyp.Pin),
            F("Telefon Sperrung", Feldtyp.Telefonnummer),
        ]),
    ]);

    /// <summary>Steht immer zur Auswahl und lässt sich nicht ändern.</summary>
    public static Vorlage Leer { get; } = new("Leer", []);

    /// <summary>Gleicher Aufbau mit neuen Kennungen.</summary>
    public Vorlage Kopie(string name) => new(name, [.. Felder.Select(f => f with { Id = Guid.NewGuid() })]);

    public List<Feld> FelderErzeugen(bool verknuepfen) => [.. Felder.Select(f => f.AlsFeld(verknuepfen))];

    private static IReadOnlyList<Vorlage> MitFestenKennungen(Vorlage[] vorlagen) =>
        [.. vorlagen.Select(v => v with { Id = Kennung(v.Name), Felder = [.. v.Felder.Select(f => f with { Id = Kennung($"{v.Name}/{f.Bezeichnung}") })] })];

    // Bei jedem Programmstart und in jedem Tresor dieselbe. Kein Geheimnis, SHA-256 dient nur zum Verteilen.
    private static Guid Kennung(string text) => new(SHA256.HashData(Encoding.UTF8.GetBytes("YLKM/" + text)).AsSpan(0, 16));

    private static VorlagenFeld F(string bezeichnung, Feldtyp typ) =>
        new(bezeichnung, typ, typ.IstStandardmaessigSensibel());
}
