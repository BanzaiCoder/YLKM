using System.Globalization;

namespace Ylkm.Core.Modell;

/// <summary>„Onlineshop“ wird zu „Onlineshop_01“, dann „Onlineshop_02“. Auch eine Kopie der Kopie zählt weiter.</summary>
public static class Kopiername
{
    public static string Naechster(string name, IEnumerable<string> vorhandene)
    {
        string stamm = Zerlegen(name).Stamm;
        int hoechste = vorhandene.Select(Zerlegen)
            .Where(v => string.Equals(v.Stamm, stamm, StringComparison.CurrentCultureIgnoreCase))
            .Select(v => v.Nummer).DefaultIfEmpty(0).Max();
        string zusatz = "_" + (hoechste + 1).ToString("00", CultureInfo.InvariantCulture);
        return stamm[..Math.Min(stamm.Length, Tresorverwaltung.MaxNamenslaenge - zusatz.Length)] + zusatz;
    }

    /// <summary>Trennt einen Zusatz wie „_01“ ab. „Konto_2026“ oder „Raum_7“ gelten als normaler Name.</summary>
    internal static (string Stamm, int Nummer) Zerlegen(string name)
    {
        int strich = name.LastIndexOf('_');
        var ziffern = name.AsSpan(strich + 1);
        return strich > 0 && ziffern.Length is (2 or 3) && !ziffern.ContainsAnyExceptInRange('0', '9') && (ziffern.Length == 2 || ziffern[0] != '0')
            ? (name[..strich], int.Parse(ziffern, CultureInfo.InvariantCulture))
            : (name, 0);
    }
}
