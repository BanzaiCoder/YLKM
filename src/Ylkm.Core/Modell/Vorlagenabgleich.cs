namespace Ylkm.Core.Modell;

/// <param name="Schubladen">Tresorschubladen, die zur Vorlage gehören.</param>
/// <param name="AusgefuellteBehalten">Aus der Vorlage entfernte Felder, die wegen ihres Inhalts stehen bleiben.</param>
public sealed record Vorlagenauswirkung(int Schubladen, int AusgefuellteBehalten);

/// <summary>
/// Überträgt Änderungen einer Vorlage auf eine Tresorschublade. Übertragen wird nur, was sich an der Vorlage
/// geändert hat; eigene Anpassungen in der Schublade bleiben sonst bestehen. Inhalte gehen nie verloren.
/// </summary>
internal static class Vorlagenabgleich
{
    public static void Uebertragen(Tresorschublade schublade, Vorlage alt, Vorlage neu)
    {
        var alteFelder = alt.Felder.ToDictionary(f => f.Id);
        var neueFelder = neu.Felder.ToDictionary(f => f.Id);

        foreach (var feld in schublade.Felder.ToList())
        {
            if (feld.VorlagenFeldId is not { } id) continue;
            if (!neueFelder.TryGetValue(id, out var n))
            {
                if (string.IsNullOrWhiteSpace(feld.Wert)) schublade.Felder.Remove(feld);
                else feld.VorlagenFeldId = null; // gehört ab jetzt nur noch dieser Schublade
                continue;
            }
            if (!alteFelder.TryGetValue(id, out var a)) continue;
            if (a.Bezeichnung != n.Bezeichnung) feld.Bezeichnung = n.Bezeichnung;
            if (a.Typ != n.Typ) feld.Typ = n.Typ;
            // Verdecktes nie von selbst aufdecken: Der Abgleich läuft auch im Hintergrund, etwa mit Vorlagen aus einem anderen Tresor
            if (a.Sensibel != n.Sensibel) feld.Sensibel = n.Sensibel || (feld.Sensibel && !string.IsNullOrWhiteSpace(feld.Wert));
        }

        var bleibendAlt = alt.Felder.Select(f => f.Id).Where(neueFelder.ContainsKey);
        var bleibendNeu = neu.Felder.Select(f => f.Id).Where(alteFelder.ContainsKey);
        if (!bleibendAlt.SequenceEqual(bleibendNeu)) Umsortieren(schublade, neu);

        // Nur wirklich neue Felder: Was jemand in dieser Schublade gelöscht hat, kommt nicht zurück.
        Ergaenzen(schublade, neu, [.. neu.Felder.Where(f => !alteFelder.ContainsKey(f.Id))]);
    }

    /// <summary>Setzt neue Felder dorthin, wo sie in der Vorlage stehen.</summary>
    private static void Ergaenzen(Tresorschublade schublade, Vorlage vorlage, IReadOnlyCollection<VorlagenFeld> neue)
    {
        for (int i = 0; i < vorlage.Felder.Count; i++)
        {
            var v = vorlage.Felder[i];
            if (!neue.Contains(v) || Stelle(v.Id) >= 0) continue;

            // Hat jemand das Feld hier schon selbst angelegt, wird es verknüpft statt doppelt eingefügt
            if (schublade.Felder.Find(f => f.VorlagenFeldId is null
                    && string.Equals(f.Bezeichnung.Trim(), v.Bezeichnung, StringComparison.CurrentCultureIgnoreCase)) is { } vorhanden)
            {
                vorhanden.VorlagenFeldId = v.Id;
                vorhanden.Sensibel |= v.Sensibel;
                continue;
            }

            int davor = vorlage.Felder.Take(i).Select(f => Stelle(f.Id)).DefaultIfEmpty(-1).Max();
            int danach = vorlage.Felder.Skip(i + 1).Select(f => Stelle(f.Id)).Where(s => s >= 0).DefaultIfEmpty(-1).First();
            int ziel = davor >= 0 ? davor + 1 : danach >= 0 ? danach : schublade.Felder.Count;
            schublade.Felder.Insert(ziel, v.AlsFeld(verknuepfen: true));
        }

        int Stelle(Guid id) => schublade.Felder.FindIndex(f => f.VorlagenFeldId == id);
    }

    /// <summary>Reihenfolge der Vorlage übernehmen. Eigene Felder bleiben hinter dem Feld, hinter dem sie standen.</summary>
    private static void Umsortieren(Tresorschublade schublade, Vorlage vorlage)
    {
        var anfang = new List<Feld>();
        var gruppen = new Dictionary<Guid, List<Feld>>();
        var ziel = anfang;
        foreach (var feld in schublade.Felder)
        {
            if (feld.VorlagenFeldId is { } id) gruppen[id] = ziel = [];
            ziel.Add(feld);
        }

        schublade.Felder.Clear();
        schublade.Felder.AddRange(anfang);
        foreach (var v in vorlage.Felder)
            if (gruppen.TryGetValue(v.Id, out var gruppe)) schublade.Felder.AddRange(gruppe);
    }
}
