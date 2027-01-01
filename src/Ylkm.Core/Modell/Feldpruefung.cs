using System.Globalization;
using System.Net.Mail;
using static Ylkm.Core.Sprache;

namespace Ylkm.Core.Modell;

/// <summary>Liefert nur Hinweise. Speichern ist immer möglich.</summary>
public static class Feldpruefung
{
    private static readonly CultureInfo Deutsch = CultureInfo.GetCultureInfo("de-DE");

    /// <returns>Hinweistext oder null, wenn alles plausibel ist. Leere Felder sind in Ordnung.</returns>
    public static string? Pruefen(Feldtyp typ, string wert)
    {
        string w = wert.Trim();
        if (w.Length == 0) return null;

        return typ switch
        {
            Feldtyp.Zahl when !decimal.TryParse(w, NumberStyles.Number, Deutsch, out _) =>
                T("Das ist keine gültige Zahl."),
            Feldtyp.Pin when !w.All(char.IsAsciiDigit) =>
                T("Eine PIN besteht normalerweise nur aus Ziffern."),
            Feldtyp.Postleitzahl when !(w.Length is >= 3 and <= 10 && w.All(z => char.IsAsciiLetterOrDigit(z) || z is ' ' or '-')) =>
                T("Das sieht nicht wie eine Postleitzahl aus."),
            Feldtyp.Webadresse when !IstWebadresse(WebadresseErgaenzen(w)) =>
                T("Das sieht nicht wie eine Webadresse aus."),
            Feldtyp.Email when !(MailAddress.TryCreate(w, out var adresse) && adresse.Address == w) =>
                T("Das sieht nicht wie eine E-Mail-Adresse aus."),
            Feldtyp.Telefonnummer when !(w.Count(char.IsAsciiDigit) >= 3 && w.All(z => char.IsAsciiDigit(z) || " +-/().".Contains(z))) =>
                T("Das sieht nicht wie eine Telefonnummer aus."),
            Feldtyp.Datum => Datumseingabe.Pruefen(w),
            Feldtyp.Iban => Iban.Pruefen(w),
            Feldtyp.MacAdresse => MacAdresse.Pruefen(w),
            Feldtyp.Bic => Bic.Pruefen(w),
            Feldtyp.Kreditkartennummer => Kartennummer.Pruefen(w),
            _ => null,
        };
    }

    /// <summary>Bringt Webadressen, Datum, IBAN, BIC, MAC-Adressen und Kartennummern in die übliche Schreibweise. Alles andere bleibt, wie es ist.</summary>
    public static string Vereinheitlichen(Feldtyp typ, string wert) => typ switch
    {
        Feldtyp.Webadresse => WebadresseErgaenzen(wert),
        Feldtyp.Iban => Iban.Vereinheitlichen(wert),
        Feldtyp.MacAdresse => MacAdresse.Vereinheitlichen(wert),
        Feldtyp.Bic => Bic.Vereinheitlichen(wert),
        Feldtyp.Kreditkartennummer => Kartennummer.Vereinheitlichen(wert),
        Feldtyp.Datum => Datumseingabe.Vereinheitlichen(wert),
        _ => wert,
    };

    /// <summary>„domain.de“ wird zu „https://domain.de“. Angaben mit eigenem Schema wie http:// bleiben unverändert.</summary>
    public static string WebadresseErgaenzen(string wert)
    {
        string w = wert.Trim();
        if (w.Length == 0 || w.Any(char.IsWhiteSpace) || w.Contains("://", StringComparison.Ordinal)) return w;
        if (w.StartsWith("//", StringComparison.Ordinal)) return "https:" + w;

        // "mailto:x" und "javascript:x" haben ein Schema, "domain.de:8080" einen Port
        int doppelpunkt = w.IndexOf(':'), ende = w.IndexOfAny(['/', '?', '#']);
        if (doppelpunkt >= 0 && (ende < 0 || doppelpunkt < ende))
        {
            string port = w[(doppelpunkt + 1)..(ende < 0 ? w.Length : ende)];
            if (port.Length == 0 || !port.All(char.IsAsciiDigit)) return w;
        }
        string host = w[..(doppelpunkt >= 0 && (ende < 0 || doppelpunkt < ende) ? doppelpunkt : ende < 0 ? w.Length : ende)];
        if (host.Contains('@')) return w; // eher eine E-Mail-Adresse
        return host.Contains('.') || host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ? "https://" + w : w;
    }

    /// <summary>Nur solche Adressen dürfen später im Browser geöffnet werden.</summary>
    public static bool IstWebadresse(string wert) =>
        Uri.TryCreate(wert.Trim(), UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && uri.Host.Length > 0;
}
