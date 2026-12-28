namespace Ylkm.Core.Modell;

/// <summary>Die Namen stehen in der Tresordatei und dürfen nicht umbenannt werden.</summary>
public enum Feldtyp
{
    Text,
    TextMehrzeilig,
    Zahl,
    Pin,
    Passwort,
    Postleitzahl,
    Webadresse,
    Email,
    Telefonnummer,
    Datum,
    Iban,
    Kreditkartennummer,
}

public static class FeldtypInfo
{
    /// <summary>Vorauswahl der Checkbox "Sensibel" beim Anlegen eines Feldes.</summary>
    public static bool IstStandardmaessigSensibel(this Feldtyp typ) =>
        typ is Feldtyp.Passwort or Feldtyp.Pin or Feldtyp.Kreditkartennummer;

    public static string Anzeigename(this Feldtyp typ) => typ switch
    {
        Feldtyp.Text => "Text",
        Feldtyp.TextMehrzeilig => "Text (mehrzeilig)",
        Feldtyp.Zahl => "Zahl",
        Feldtyp.Pin => "PIN",
        Feldtyp.Passwort => "Passwort",
        Feldtyp.Postleitzahl => "Postleitzahl",
        Feldtyp.Webadresse => "Webadresse",
        Feldtyp.Email => "E-Mail",
        Feldtyp.Telefonnummer => "Telefonnummer",
        Feldtyp.Datum => "Datum",
        Feldtyp.Iban => "IBAN",
        Feldtyp.Kreditkartennummer => "Kreditkartennummer",
        _ => typ.ToString(),
    };
}

public sealed class Feld
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Bezeichnung { get; set; }
    public required Feldtyp Typ { get; set; }
    public bool Sensibel { get; set; }

    /// <summary>Herkunft aus einer eigenen Vorlage, sonst null.</summary>
    public Guid? VorlagenFeldId { get; set; }

    /// <summary>Immer Text, damit führende Nullen (PIN, Postleitzahl, Telefon) erhalten bleiben.</summary>
    public string Wert { get; set; } = "";

    /// <summary>Neues Feld mit der zum Typ passenden Vorauswahl für "Sensibel".</summary>
    public static Feld Neu(string bezeichnung, Feldtyp typ, string wert = "") => new()
    {
        Bezeichnung = bezeichnung,
        Typ = typ,
        Sensibel = typ.IstStandardmaessigSensibel(),
        Wert = wert,
    };
}
