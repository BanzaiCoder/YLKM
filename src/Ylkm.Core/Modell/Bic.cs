using System.Collections.Frozen;
using static Ylkm.Core.Sprache;

namespace Ylkm.Core.Modell;

/// <summary>BIC/SWIFT nach ISO 9362: 4 Stellen Bank, 2 Buchstaben Land (ISO 3166-1), 2 Stellen Ort, auf Wunsch 3 Stellen Filiale.</summary>
public static class Bic
{
    /// <summary>Erfunden, aber mit gültigem Aufbau.</summary>
    public const string Beispiel = "MUSTDEFFXXX";

    /// <summary>ISO 3166-1 (alpha-2), dazu XK für den Kosovo, das SWIFT verwendet.</summary>
    private static readonly FrozenSet<string> Laender = (
        "AD AE AF AG AI AL AM AO AQ AR AS AT AU AW AX AZ BA BB BD BE BF BG BH BI BJ BL BM BN BO BQ BR BS BT BV BW BY BZ CA CC CD CF CG CH CI CK CL CM CN "
        + "CO CR CU CV CW CX CY CZ DE DJ DK DM DO DZ EC EE EG EH ER ES ET FI FJ FK FM FO FR GA GB GD GE GF GG GH GI GL GM GN GP GQ GR GS GT GU GW GY HK HM "
        + "HN HR HT HU ID IE IL IM IN IO IQ IR IS IT JE JM JO JP KE KG KH KI KM KN KP KR KW KY KZ LA LB LC LI LK LR LS LT LU LV LY MA MC MD ME MF MG MH MK "
        + "ML MM MN MO MP MQ MR MS MT MU MV MW MX MY MZ NA NC NE NF NG NI NL NO NP NR NU NZ OM PA PE PF PG PH PK PL PM PN PR PS PT PW PY QA RE RO RS RU RW "
        + "SA SB SC SD SE SG SH SI SJ SK SL SM SN SO SR SS ST SV SX SY SZ TC TD TF TG TH TJ TK TL TM TN TO TR TT TV TW TZ UA UG UM US UY UZ VA VC VE VG VI "
        + "VN VU WF WS YE YT ZA ZM ZW XK").Split(' ').ToFrozenSet();

    internal static int Laenderzahl => Laender.Count;

    /// <summary>„deut de ff 500“ wird zu „DEUTDEFF500“. Was nicht wie ein BIC aufgebaut ist, bleibt unverändert.</summary>
    public static string Vereinheitlichen(string wert)
    {
        string bic = Kompakt(wert);
        return bic.Length is 8 or 11 && bic.All(char.IsAsciiLetterOrDigit) && bic[4..6].All(char.IsAsciiLetter) ? bic : wert;
    }

    /// <returns>Hinweistext oder null, wenn der Aufbau stimmt. Ob es die Bank gibt, lässt sich ohne Internet nicht prüfen.</returns>
    public static string? Pruefen(string wert)
    {
        string bic = Kompakt(wert);
        if (!bic.All(char.IsAsciiLetterOrDigit)) return T("Ein BIC besteht nur aus Buchstaben und Ziffern.");
        if (bic.Length is not (8 or 11)) return F($"Ein BIC hat 8 oder 11 Stellen, eingegeben sind {bic.Length}. Beispiel: {Beispiel}.");
        if (!bic[4..6].All(char.IsAsciiLetter)) return F($"An Stelle 5 und 6 steht bei einem BIC das Land, zum Beispiel DE. Beispiel: {Beispiel}.");
        return Laender.Contains(bic[4..6]) ? null
            : F($"„{bic[4..6]}“ an Stelle 5 und 6 ist kein Ländercode nach ISO 3166-1. Vermutlich ist eine Stelle vertippt.");
    }

    private static string Kompakt(string wert)
    {
        string bic = string.Concat(wert.Where(z => !char.IsWhiteSpace(z) && z is not ('-' or '.'))).ToUpperInvariant();
        foreach (string vorsatz in (string[])["BIC/SWIFT:", "SWIFT/BIC:", "BIC:", "SWIFT:"])
            if (bic.StartsWith(vorsatz, StringComparison.Ordinal)) return bic[vorsatz.Length..];
        return bic;
    }
}
