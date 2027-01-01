using static Ylkm.Core.Sprache;

namespace Ylkm.Core.Modell;

/// <summary>MAC-Adressen mit 6 Byte (EUI-48) oder 8 Byte (EUI-64).</summary>
public static class MacAdresse
{
    /// <summary>
    /// „fe1234f9ab86“ wird zu „FE:12:34:F9:AB:86“, ebenso Schreibweisen mit Bindestrich, Punkt oder Leerzeichen.
    /// Bei jeder anderen Stellenzahl bleibt die Eingabe unverändert.
    /// </summary>
    public static string Vereinheitlichen(string wert)
    {
        string mac = Kompakt(wert);
        return mac.Length is 12 or 16 && mac.All(char.IsAsciiLetterOrDigit) ? string.Join(':', mac.Chunk(2).Select(b => new string(b))) : wert;
    }

    /// <returns>Hinweistext oder null, wenn Stellenzahl und Zeichen stimmen.</returns>
    public static string? Pruefen(string wert)
    {
        string mac = Kompakt(wert);
        var falsch = mac.Where(z => !char.IsAsciiHexDigit(z)).Distinct().ToList();
        if (falsch.Count > 0)
            return F($"{string.Join(", ", falsch.Select(z => $"„{z}“"))} kommt in MAC-Adressen nicht vor. Möglich sind die Ziffern 0 bis 9 und die Buchstaben A bis F.");
        return mac.Length is 12 or 16 ? null
            : F($"Eine MAC-Adresse hat 12 Stellen (EUI-48) oder 16 Stellen (EUI-64), eingegeben sind {mac.Length}.");
    }

    private static string Kompakt(string wert) =>
        string.Concat(wert.Where(z => !char.IsWhiteSpace(z) && z is not (':' or '-' or '.'))).ToUpperInvariant();
}
