using System.Collections.Frozen;
using static Ylkm.Core.Sprache;

namespace Ylkm.Core.Modell;

/// <summary>IBANs aller Länder: Schreibweise vereinheitlichen und auf Tippfehler hinweisen.</summary>
public static class Iban
{
    /// <summary>Erfunden, aber mit stimmiger Prüfziffer.</summary>
    public const string Beispiel = "DE07 1234 1234 1234 1234 12";

    /// <summary>Stellenzahl je Land laut IBAN-Verzeichnis (ISO 13616). Unbekannte Länder werden nur allgemein geprüft.</summary>
    private static readonly FrozenDictionary<string, int> Stellen = (
        "AD24 AE23 AL28 AT20 AZ28 BA20 BE16 BG22 BH22 BI27 BR29 BY28 CH21 CR22 CY28 CZ24 DE22 DJ27 DK18 DO28 EE20 EG29 ES24 FI18 FK18 FO18 FR27 "
        + "GB22 GE22 GI23 GL18 GR27 GT28 HN28 HR21 HU28 IE22 IL23 IQ23 IS26 IT27 JO30 KW30 KZ20 LB28 LC32 LI21 LT20 LU20 LV21 LY25 MC27 MD24 "
        + "ME22 MK19 MN20 MR27 MT31 MU30 NI28 NL18 NO15 OM23 PK24 PL28 PS29 PT25 QA29 RO24 RS22 RU33 SA24 SC31 SD18 SE24 SI19 SK24 SM27 SO23 "
        + "ST25 SV28 TL23 TN24 TR26 UA29 VA22 VG24 XK20 YE30")
        .Split(' ').ToFrozenDictionary(e => e[..2], e => int.Parse(e.AsSpan(2)));

    /// <summary>
    /// „de07123412…“ wird zu „DE07 1234 12…“: Großbuchstaben, Viererblöcke, ohne vorangestelltes „IBAN“.
    /// Was nicht wie eine IBAN beginnt, bleibt unverändert.
    /// </summary>
    public static string Vereinheitlichen(string wert)
    {
        string iban = Kompakt(wert);
        if (iban.Length < 5 || !HatAnfang(iban) || !iban.All(char.IsAsciiLetterOrDigit)) return wert;
        return string.Join(' ', iban.Chunk(4).Select(b => new string(b)));
    }

    /// <returns>Hinweistext oder null, wenn alles stimmig ist.</returns>
    public static string? Pruefen(string wert)
    {
        string iban = Kompakt(wert);
        if (iban.Length < 4 || !HatAnfang(iban))
            return F($"Eine IBAN beginnt mit zwei Buchstaben für das Land und zwei Ziffern, zum Beispiel {Beispiel}.");
        if (!iban.All(char.IsAsciiLetterOrDigit)) return T("Eine IBAN besteht nur aus Buchstaben und Ziffern.");

        string land = iban[..2];
        string eingegeben = F($"eingegeben sind {iban.Length}");
        if (Stellen.TryGetValue(land, out int stellen))
        {
            if (iban.Length != stellen)
                return F($"Eine IBAN mit {land} hat {stellen} Stellen, {eingegeben}.") + (land == "DE" ? F($" Beispiel: {Beispiel}.") : "");
        }
        else if (iban.Length is < 15 or > 34) return F($"Eine IBAN hat 15 bis 34 Stellen, {eingegeben}.");

        // Die Prüfziffer wird in allen Ländern gleich berechnet
        return PruefzifferStimmt(iban) ? null : T("Land und Stellenzahl stimmen, aber die Prüfziffer passt nicht. Vermutlich ist eine Stelle vertippt.");
    }

    private static bool HatAnfang(string iban) =>
        char.IsAsciiLetter(iban[0]) && char.IsAsciiLetter(iban[1]) && char.IsAsciiDigit(iban[2]) && char.IsAsciiDigit(iban[3]);

    private static string Kompakt(string wert)
    {
        string iban = string.Concat(wert.Where(z => !char.IsWhiteSpace(z) && z is not ('-' or '.'))).ToUpperInvariant();
        return iban.StartsWith("IBAN", StringComparison.Ordinal) ? iban[4..].TrimStart(':') : iban;
    }

    private static bool PruefzifferStimmt(string iban)
    {
        int rest = 0;
        foreach (char z in iban[4..] + iban[..4])
            rest = char.IsAsciiDigit(z) ? (rest * 10 + z - '0') % 97 : (rest * 100 + z - 'A' + 10) % 97;
        return rest == 1;
    }
}
