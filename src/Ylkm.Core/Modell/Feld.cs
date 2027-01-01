using static Ylkm.Core.Sprache;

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
    IpAdresse,
    MacAdresse,
    Email,
    Telefonnummer,
    Datum,
    Iban,
    Bic,
    Kreditkartennummer,
}

public static class FeldtypInfo
{
    /// <summary>Vorauswahl der Checkbox "Sensibel" beim Anlegen eines Feldes.</summary>
    public static bool IstStandardmaessigSensibel(this Feldtyp typ) =>
        typ is Feldtyp.Passwort or Feldtyp.Pin or Feldtyp.Kreditkartennummer;

    public static string Anzeigename(this Feldtyp typ) => typ switch
    {
        Feldtyp.Text => T("Text"),
        Feldtyp.TextMehrzeilig => T("Text (mehrzeilig)"),
        Feldtyp.Zahl => T("Zahl"),
        Feldtyp.Pin => "PIN",
        Feldtyp.Passwort => T("Passwort"),
        Feldtyp.Postleitzahl => T("Postleitzahl"),
        Feldtyp.Webadresse => T("Webadresse"),
        Feldtyp.IpAdresse => T("IP-Adresse (v4/v6)"),
        Feldtyp.MacAdresse => "MAC-Adresse",
        Feldtyp.Email => "E-Mail",
        Feldtyp.Telefonnummer => T("Telefonnummer"),
        Feldtyp.Datum => T("Datum"),
        Feldtyp.Iban => "IBAN",
        Feldtyp.Bic => "BIC/SWIFT",
        Feldtyp.Kreditkartennummer => T("Kreditkartennummer"),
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
