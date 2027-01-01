using static Ylkm.Core.Sprache;

namespace Ylkm.Core.Modell;

/// <summary>Alle Änderungen am Tresorschubladenverzeichnis. Arbeitet nur im Speicher.</summary>
public sealed class Tresorverwaltung(TresorDokument dokument)
{
    /// <summary>
    /// Technische Grenze, praktisch unerreichbar. Sie schützt vor einem Tresor,
    /// der sich nicht mehr speichern oder öffnen ließe.
    /// </summary>
    public const int MaxTiefe = 100;

    /// <summary>Weit mehr, als jemand braucht. Bremst nur präparierte Dateien.</summary>
    public const int MaxImport = 50_000;

    public const int MaxNamenslaenge = 200;

    public TresorDokument Dokument => dokument;

    // ---- Verzeichnisse und Tresorschubladen ----

    public Verzeichnis VerzeichnisAnlegen(Guid elternId, string name)
    {
        var eltern = VerzeichnisHolen(elternId);
        TiefePruefen(eltern, 1);
        var neu = new Verzeichnis { Name = FreierName(eltern, true, name) };
        eltern.Unterverzeichnisse.Add(neu);
        return neu;
    }

    public Tresorschublade SchubladeAnlegen(Guid verzeichnisId, string name, Vorlage? vorlage = null)
    {
        var verzeichnis = VerzeichnisHolen(verzeichnisId);
        bool eigene = vorlage is not null && dokument.Vorlagen.Any(v => v.Id == vorlage.Id);
        var neu = new Tresorschublade
        {
            Name = FreierName(verzeichnis, false, name),
            Felder = vorlage?.FelderErzeugen(verknuepfen: eigene) ?? [],
            VorlageId = eigene ? vorlage!.Id : null,
        };
        verzeichnis.Schubladen.Add(neu);
        return neu;
    }

    /// <summary>Kopie mit allen Inhalten im selben Verzeichnis, direkt hinter dem Original.</summary>
    public Tresorschublade SchubladeKopieren(Guid schubladenId) => SchubladeSuchen(Kopieren([SchubladeHolen(schubladenId).Id])[0])!;

    /// <summary>Kopiert Verzeichnisse samt Inhalt und Tresorschubladen, ganz oder gar nicht.</summary>
    /// <param name="zielId">null: jede Kopie direkt hinter ihr Original.</param>
    /// <param name="nachbarId">Eintrag im Ziel, neben dem gleichartige Kopien stehen sollen, null für ans Ende.</param>
    /// <returns>Kennungen der Kopien. Was in einem ebenfalls genannten Verzeichnis liegt, zählt nicht einzeln.</returns>
    public IReadOnlyList<Guid> Kopieren(IReadOnlyList<Guid> ids, Guid? zielId = null, Guid? nachbarId = null, bool danach = false)
    {
        var (verzeichnisse, schubladen) = Oberste(ids);
        var neu = new List<Guid>();
        if (zielId is null)
        {
            foreach (var v in verzeichnisse)
                Dahinter(ElternVon(v).Unterverzeichnisse, v, x => x.Name, name => Kopie(v, name));
            foreach (var s in schubladen)
                Dahinter(VerzeichnisVon(s).Schubladen, s, x => x.Name, name => Kopie(s, name));
            return neu;
        }

        var ziel = VerzeichnisHolen(zielId.Value);
        ZielPruefen(ziel, verzeichnisse);
        Daneben(ziel.Unterverzeichnisse, verzeichnisse, v => v.Id, v => v.Name, Kopie);
        Daneben(ziel.Schubladen, schubladen, s => s.Id, s => s.Name, Kopie);
        return neu;

        void Dahinter<T>(List<T> liste, T original, Func<T, string> name, Func<string, T> kopieren) where T : class
        {
            var namen = liste.Select(name).ToList();
            var kopie = kopieren(Kopiername.Naechster(name(original), namen));
            liste.Insert(StelleFuerKopie(namen, liste.IndexOf(original)), kopie);
            neu.Add(kopie is Verzeichnis v ? v.Id : ((Tresorschublade)(object)kopie).Id);
        }

        void Daneben<T>(List<T> liste, List<T> originale, Func<T, Guid> id, Func<T, string> name, Func<T, string, T> kopieren)
        {
            int stelle = Stelle(liste.ConvertAll(x => id(x)), nachbarId, danach);
            foreach (var original in originale)
            {
                var namen = liste.Select(name).ToList();
                bool vergeben = namen.Contains(name(original), StringComparer.CurrentCultureIgnoreCase);
                var kopie = kopieren(original, vergeben ? Kopiername.Naechster(name(original), namen) : name(original));
                liste.Insert(stelle++, kopie);
                neu.Add(id(kopie));
            }
        }
    }

    private static Verzeichnis Kopie(Verzeichnis original, string name) => new()
    {
        Name = name,
        Unterverzeichnisse = [.. original.Unterverzeichnisse.Select(v => Kopie(v, v.Name))],
        Schubladen = [.. original.Schubladen.Select(s => Kopie(s, s.Name))],
    };

    private static Tresorschublade Kopie(Tresorschublade original, string name) => new()
    {
        Name = name,
        Notizen = original.Notizen,
        NotizHerkunft = original.NotizHerkunft?.ToList(),
        VorlageId = original.VorlageId,
        Felder = [.. original.Felder.Select(f => new Feld
        {
            Bezeichnung = f.Bezeichnung, Typ = f.Typ, Sensibel = f.Sensibel, Wert = f.Wert, VorlagenFeldId = f.VorlagenFeldId,
        })],
    };

    public void Umbenennen(Guid id, string name)
    {
        if (id == dokument.Wurzel.Id) throw new TresorException(T("Die oberste Ebene kann nicht umbenannt werden."));
        if (VerzeichnisSuchen(id) is { } verzeichnis)
        {
            verzeichnis.Name = FreierName(ElternVon(verzeichnis), true, name, id);
            return;
        }
        var schublade = SchubladeHolen(id);
        schublade.Name = FreierName(VerzeichnisVon(schublade), false, name, id);
        schublade.GeaendertAm = DateTimeOffset.UtcNow;
    }

    /// <param name="position">Stelle innerhalb der Zielliste, null für ans Ende.</param>
    public void Verschieben(Guid id, Guid zielId, int? position = null)
    {
        var ziel = VerzeichnisHolen(zielId);
        var (verzeichnisse, schubladen) = Oberste([id]);
        ZielPruefen(ziel, verzeichnisse);
        NamenImZielPruefen(ziel, verzeichnisse, schubladen);
        foreach (var v in verzeichnisse)
        {
            ElternVon(v).Unterverzeichnisse.Remove(v);
            Einfuegen(ziel.Unterverzeichnisse, v, position);
        }
        foreach (var s in schubladen)
        {
            VerzeichnisVon(s).Schubladen.Remove(s);
            Einfuegen(ziel.Schubladen, s, position);
        }
    }

    /// <summary>
    /// Verschiebt Verzeichnisse und Tresorschubladen gemeinsam, ganz oder gar nicht, in der genannten Reihenfolge.
    /// Was in einem ebenfalls genannten Verzeichnis liegt, bleibt darin.
    /// </summary>
    /// <param name="nachbarId">Eintrag im Ziel, neben den Gleichartiges kommen soll, null für ans Ende.</param>
    public void Verschieben(IReadOnlyList<Guid> ids, Guid zielId, Guid? nachbarId = null, bool danach = false)
    {
        var ziel = VerzeichnisHolen(zielId);
        var (verzeichnisse, schubladen) = Oberste(ids);
        ZielPruefen(ziel, verzeichnisse);
        NamenImZielPruefen(ziel, verzeichnisse, schubladen);
        foreach (var v in verzeichnisse) ElternVon(v).Unterverzeichnisse.Remove(v);
        foreach (var s in schubladen) VerzeichnisVon(s).Schubladen.Remove(s);
        // Erst jetzt, die Stelle gilt für die Liste ohne die verschobenen Einträge
        ziel.Unterverzeichnisse.InsertRange(Stelle(ziel.Unterverzeichnisse.ConvertAll(v => v.Id), nachbarId, danach), verzeichnisse);
        ziel.Schubladen.InsertRange(Stelle(ziel.Schubladen.ConvertAll(s => s.Id), nachbarId, danach), schubladen);
    }

    /// <summary>Ohne Einträge, die in einem ebenfalls genannten Verzeichnis liegen.</summary>
    private (List<Verzeichnis> Verzeichnisse, List<Tresorschublade> Schubladen) Oberste(IReadOnlyList<Guid> ids)
    {
        if (ids.Contains(dokument.Wurzel.Id)) throw new TresorException(T("Mit der obersten Ebene selbst geht das nicht."));
        var alle = ids.Distinct().Select(id => (V: VerzeichnisSuchen(id), Id: id)).ToList();
        var genannt = alle.Where(x => x.V is not null).Select(x => x.V!).ToList();
        var schubladen = alle.Where(x => x.V is null).Select(x => SchubladeHolen(x.Id)).ToList();
        return ([.. genannt.Where(v => !genannt.Any(g => g != v && Alle(g).Contains(v)))],
            [.. schubladen.Where(s => !genannt.Any(g => Alle(g).Any(v => v.Schubladen.Contains(s))))]);
    }

    private void ZielPruefen(Verzeichnis ziel, List<Verzeichnis> verzeichnisse)
    {
        foreach (var v in verzeichnisse)
        {
            if (Alle(v).Contains(ziel)) throw new TresorException(T("Ein Verzeichnis kann nicht in sich selbst verschoben oder kopiert werden."));
            TiefePruefen(ziel, Hoehe(v));
        }
    }

    private static int Stelle(List<Guid> ids, Guid? nachbarId, bool danach) =>
        nachbarId is { } id && ids.IndexOf(id) is var stelle and >= 0 ? stelle + (danach ? 1 : 0) : ids.Count;

    /// <summary>Die Tresorschublade bleibt, wo sie ist. Gilt nicht als Änderung ihres Inhalts.</summary>
    public void FavoritSetzen(Guid schubladenId, bool favorit) => SchubladeHolen(schubladenId).IstFavorit = favorit;

    /// <summary>In selbst gewählter Reihenfolge, sonst in der des Baums. Ohne Papierkorb.</summary>
    public IEnumerable<Tresorschublade> Favoriten
    {
        get
        {
            var stellen = (dokument.FavoritenReihenfolge ?? []).Distinct().Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i);
            return ImBaum(dokument.Wurzel).Where(s => s.IstFavorit).OrderBy(s => stellen.GetValueOrDefault(s.Id, int.MaxValue));
        }
    }

    /// <summary>Ordnet nur die Favoriten um. An ihrem eigentlichen Ort bleibt die Tresorschublade, wo sie ist.</summary>
    /// <param name="nachbarId">Favorit, neben den sie kommen soll.</param>
    public void FavoritVerschieben(Guid schubladenId, Guid nachbarId, bool danach)
    {
        var liste = Favoriten.Select(s => s.Id).ToList();
        if (schubladenId == nachbarId || !liste.Contains(nachbarId) || !liste.Remove(schubladenId)) return;
        liste.Insert(Stelle(liste, nachbarId, danach), schubladenId);
        dokument.FavoritenReihenfolge = liste;
    }

    /// <summary>Kopie direkt hinter dem Original, in dessen Verzeichnis und ebenso in den Favoriten.</summary>
    public Tresorschublade FavoritKopieren(Guid schubladenId)
    {
        var liste = Favoriten.Select(s => s.Id).ToList();
        var kopie = SchubladeKopieren(schubladenId);
        kopie.IstFavorit = true;
        liste.Insert(Stelle(liste, schubladenId, danach: true), kopie.Id);
        dokument.FavoritenReihenfolge = liste;
        return kopie;
    }

    /// <summary>Name, den eine Kopie an Ort und Stelle bekäme.</summary>
    public string NaechsterKopiername(Guid schubladenId)
    {
        var schublade = SchubladeHolen(schubladenId);
        return Kopiername.Naechster(schublade.Name, VerzeichnisVon(schublade).Schubladen.Select(s => s.Name));
    }

    private static IEnumerable<Tresorschublade> ImBaum(Verzeichnis v) => v.Unterverzeichnisse.SelectMany(ImBaum).Concat(v.Schubladen);

    public Verzeichnis? VerzeichnisSuchen(Guid id) => Suchen(dokument.Wurzel, v => v.Id == id);

    public Tresorschublade? SchubladeSuchen(Guid id) =>
        Alle(dokument.Wurzel).SelectMany(v => v.Schubladen).FirstOrDefault(s => s.Id == id);

    // ---- Vorlagen ----

    public IEnumerable<Vorlage> AlleVorlagen => dokument.Vorlagen.Prepend(Vorlage.Leer);

    /// <summary>
    /// Legt aus dem Feldaufbau einer Tresorschublade eine Vorlage an, ohne die Inhalte.
    /// Die Tresorschublade gehört danach selbst dazu, außer sie stammt schon aus einer anderen Vorlage.
    /// </summary>
    public Vorlage VorlageSpeichern(string name, Guid schubladenId)
    {
        var schublade = SchubladeHolen(schubladenId);
        name = VorlagennamePruefen(name, null);
        var felder = schublade.Felder.Select(f => new VorlagenFeld(f.Bezeichnung, f.Typ, f.Sensibel)).ToList();
        var vorlage = new Vorlage(name, felder) { GeaendertAm = DateTimeOffset.UtcNow };
        dokument.Vorlagen.Add(vorlage);

        if (dokument.Vorlagen.All(v => v.Id != schublade.VorlageId))
        {
            schublade.VorlageId = vorlage.Id;
            for (int i = 0; i < felder.Count; i++) schublade.Felder[i].VorlagenFeldId = felder[i].Id;
        }
        return vorlage;
    }

    /// <param name="stelle">Vor diesem Eintrag der bisherigen Reihenfolge, die Anzahl für ans Ende.</param>
    public void VorlageVerschieben(Guid vorlageId, int stelle)
    {
        int von = dokument.Vorlagen.FindIndex(v => v.Id == vorlageId);
        if (von < 0) throw NichtGefunden();
        var vorlage = dokument.Vorlagen[von];
        dokument.Vorlagen.RemoveAt(von);
        Einfuegen(dokument.Vorlagen, vorlage, stelle > von ? stelle - 1 : stelle);
    }

    public Vorlage? VorlageSuchen(Guid? id) => dokument.Vorlagen.FirstOrDefault(v => v.Id == id);

    /// <summary>Was <see cref="VorlageAendern"/> mit diesen Feldern bewirken würde.</summary>
    public Vorlagenauswirkung AuswirkungPruefen(Guid vorlageId, IEnumerable<VorlagenFeld> felder)
    {
        var bleibend = felder.Select(f => f.Id).ToHashSet();
        var schubladen = SchubladenZu(vorlageId).ToList();
        return new Vorlagenauswirkung(schubladen.Count, schubladen.SelectMany(s => s.Felder)
            .Count(f => f.VorlagenFeldId is { } id && !bleibend.Contains(id) && !string.IsNullOrWhiteSpace(f.Wert)));
    }

    /// <summary>
    /// Ändert eine eigene Vorlage und überträgt das auf alle zugehörigen Tresorschubladen, auch im Papierkorb.
    /// Felder werden über ihre Kennung wiedererkannt, sie muss also erhalten bleiben.
    /// </summary>
    public void VorlageAendern(Guid vorlageId, string name, IReadOnlyList<VorlagenFeld> felder)
    {
        int stelle = dokument.Vorlagen.FindIndex(v => v.Id == vorlageId);
        if (stelle < 0) throw NichtGefunden();
        var alt = dokument.Vorlagen[stelle];
        var neu = new Vorlage(VorlagennamePruefen(name, vorlageId),
            [.. felder.Select(f => f with { Bezeichnung = NamePruefen(f.Bezeichnung) })]) { Id = vorlageId, GeaendertAm = DateTimeOffset.UtcNow };
        if (alt.Name == neu.Name && alt.Felder.SequenceEqual(neu.Felder)) return;

        if (!alt.Felder.SequenceEqual(neu.Felder))
            foreach (var schublade in SchubladenZu(vorlageId)) Vorlagenabgleich.Uebertragen(schublade, alt, neu);
        dokument.Vorlagen[stelle] = neu;
    }

    /// <summary>Legt eine Vorlage ohne zugehörige Tresorschublade an.</summary>
    public Vorlage VorlageAnlegen(string name, IReadOnlyList<VorlagenFeld> felder)
    {
        var neu = new Vorlage(VorlagennamePruefen(name, null), [.. felder.Select(f => f with { Bezeichnung = NamePruefen(f.Bezeichnung) })]) { GeaendertAm = DateTimeOffset.UtcNow };
        dokument.Vorlagen.Add(neu);
        return neu;
    }

    /// <summary>Nimmt eine Vorlage aus einem anderen Tresor mit ihrer Kennung auf.</summary>
    public void VorlageHinzufuegen(Vorlage fremde)
    {
        if (VorlageSuchen(fremde.Id) is not null) throw new TresorException(T("Diese Vorlage gibt es bereits."));
        VorlagennamePruefen(fremde.Name, null);
        dokument.Vorlagen.Add(fremde);
    }

    /// <summary>
    /// Gibt einer Vorlage und ihren gleichnamigen Feldern die Kennungen des Vorbilds, auch in allen
    /// zugehörigen Tresorschubladen. Aufbau und Inhalte bleiben gleich.
    /// </summary>
    /// <returns>true, wenn sich etwas geändert hat.</returns>
    public bool KennungenAngleichen(Guid vorlageId, Vorlage vorbild)
    {
        int stelle = dokument.Vorlagen.FindIndex(v => v.Id == vorlageId);
        if (stelle < 0) throw NichtGefunden();
        var alt = dokument.Vorlagen[stelle];
        if (vorbild.Id != vorlageId && VorlageSuchen(vorbild.Id) is not null) return false;

        var vergeben = alt.Felder.Select(f => f.Id).ToHashSet();
        var ersatz = new Dictionary<Guid, Guid>();
        foreach (var feld in alt.Felder.Where(f => vorbild.Felder.All(v => v.Id != f.Id)))
            if (vorbild.Felder.FirstOrDefault(v => !vergeben.Contains(v.Id)
                    && string.Equals(v.Bezeichnung, feld.Bezeichnung, StringComparison.CurrentCultureIgnoreCase)) is { } gleich)
            {
                ersatz[feld.Id] = gleich.Id;
                vergeben.Add(gleich.Id);
            }
        if (vorbild.Id == vorlageId && ersatz.Count == 0) return false;

        foreach (var schublade in SchubladenZu(vorlageId))
        {
            schublade.VorlageId = vorbild.Id;
            foreach (var feld in schublade.Felder)
                if (feld.VorlagenFeldId is { } id && ersatz.TryGetValue(id, out var neu)) feld.VorlagenFeldId = neu;
        }
        dokument.Vorlagen[stelle] = alt with
        {
            Id = vorbild.Id,
            Felder = [.. alt.Felder.Select(f => ersatz.TryGetValue(f.Id, out var neu) ? f with { Id = neu } : f)],
        };
        return true;
    }

    /// <summary>Übernimmt Name, Felder und Zeitpunkt der Fassung aus einem anderen Tresor. Ausgefülltes bleibt immer erhalten.</summary>
    public void FassungUebernehmen(Vorlage fassung)
    {
        VorlageAendern(fassung.Id, fassung.Name, fassung.Felder);
        int stelle = dokument.Vorlagen.FindIndex(v => v.Id == fassung.Id);
        dokument.Vorlagen[stelle] = dokument.Vorlagen[stelle] with { GeaendertAm = fassung.GeaendertAm };
    }

    /// <summary>Die Tresorschubladen bleiben unverändert, gehören aber zu keiner Vorlage mehr.</summary>
    public void VorlageLoeschen(Guid vorlageId)
    {
        foreach (var schublade in SchubladenZu(vorlageId)) ZuordnungAufheben(schublade);
        dokument.Vorlagen.RemoveAll(v => v.Id == vorlageId);
    }

    /// <summary>Kopie einer Vorlage, ohne zugehörige Tresorschubladen.</summary>
    public Vorlage VorlageKopieren(Guid vorlageId)
    {
        int stelle = dokument.Vorlagen.FindIndex(v => v.Id == vorlageId);
        if (stelle < 0) throw NichtGefunden();
        var original = dokument.Vorlagen[stelle];
        var kopie = original.Kopie(Kopiername.Naechster(original.Name, dokument.Vorlagen.Select(v => v.Name))) with { GeaendertAm = DateTimeOffset.UtcNow };
        dokument.Vorlagen.Insert(StelleFuerKopie(dokument.Vorlagen.Select(v => v.Name), stelle), kopie);
        return kopie;
    }

    /// <summary>
    /// Nimmt eigene Felder einer Tresorschublade in ihre Vorlage auf. Alle anderen Tresorschubladen
    /// dieser Vorlage bekommen sie ebenfalls, dort leer.
    /// </summary>
    public void FelderInVorlageUebernehmen(Guid schubladenId, IReadOnlyCollection<Guid> feldIds)
    {
        var schublade = SchubladeHolen(schubladenId);
        var vorlage = VorlageSuchen(schublade.VorlageId) ?? throw NichtGefunden();
        var felder = vorlage.Felder.ToList();
        for (int i = 0; i < schublade.Felder.Count; i++)
        {
            var feld = schublade.Felder[i];
            if (feld.VorlagenFeldId is not null || !feldIds.Contains(feld.Id)) continue;

            // Gab es dort ein gleichnamiges Feld, das hier fehlte, ist dasselbe gemeint
            var gleich = felder.FirstOrDefault(v => string.Equals(v.Bezeichnung, feld.Bezeichnung, StringComparison.CurrentCultureIgnoreCase)
                && schublade.Felder.All(f => f.VorlagenFeldId != v.Id));
            if (gleich is null)
            {
                gleich = new VorlagenFeld(feld.Bezeichnung, feld.Typ, feld.Sensibel);
                int davor = schublade.Felder.Take(i).Select(f => felder.FindIndex(v => v.Id == f.VorlagenFeldId)).DefaultIfEmpty(-1).Max();
                felder.Insert(davor >= 0 ? davor + 1 : i == 0 ? 0 : felder.Count, gleich);
            }
            feld.VorlagenFeldId = gleich.Id;
        }
        VorlageAendern(vorlage.Id, vorlage.Name, felder);
    }

    public void ZuordnungAufheben(Guid schubladenId) => ZuordnungAufheben(SchubladeHolen(schubladenId));

    private static void ZuordnungAufheben(Tresorschublade schublade)
    {
        schublade.VorlageId = null;
        foreach (var feld in schublade.Felder) feld.VorlagenFeldId = null;
    }

    /// <summary>Auch die im Papierkorb.</summary>
    internal IEnumerable<Tresorschublade> AlleSchubladen =>
        Alle(dokument.Wurzel).Concat(dokument.Papierkorb.Where(e => e.Verzeichnis is not null).SelectMany(e => Alle(e.Verzeichnis!)))
            .SelectMany(v => v.Schubladen)
            .Concat(dokument.Papierkorb.Where(e => e.Schublade is not null).Select(e => e.Schublade!));

    private List<Tresorschublade> SchubladenZu(Guid vorlageId) => [.. AlleSchubladen.Where(s => s.VorlageId == vorlageId)];

    /// <summary>Hinter dem Original und seinen direkt folgenden Kopien.</summary>
    private static int StelleFuerKopie(IEnumerable<string> namen, int original)
    {
        var liste = namen.ToList();
        string stamm = Kopiername.Zerlegen(liste[original]).Stamm;
        int stelle = original + 1;
        while (stelle < liste.Count && Kopiername.Zerlegen(liste[stelle]) is var (s, n) && n > 0
            && string.Equals(s, stamm, StringComparison.CurrentCultureIgnoreCase)) stelle++;
        return stelle;
    }

    private string VorlagennamePruefen(string name, Guid? eigeneId)
    {
        name = NamePruefen(name);
        if (AlleVorlagen.Any(v => v.Id != eigeneId && string.Equals(v.Name, name, StringComparison.CurrentCultureIgnoreCase)))
            throw new TresorException(F($"Eine Vorlage mit dem Namen „{name}“ gibt es bereits."));
        return name;
    }

    // ---- Import ----

    /// <summary>
    /// Fügt Verzeichnisse, Tresorschubladen und Vorlagen aus einer fremden Quelle als Kopie ein, ganz oder gar nicht.
    /// Vorhandenes wird nie geändert. Gibt es eine Vorlage schon, gehören die Tresorschubladen zu der vorhandenen.
    /// </summary>
    /// <param name="inVerzeichnis">Name eines neuen Verzeichnisses für alles, null für die oberste Ebene.</param>
    public void Importieren(Verzeichnis quelle, IReadOnlyList<Vorlage> vorlagen, string? inVerzeichnis)
    {
        if (Hoehe(quelle) + 1 > MaxTiefe) throw new TresorException(T("Die Verzeichnisse in der Datei sind zu tief verschachtelt."));
        if (Alle(quelle).Sum(v => 1L + v.Schubladen.Count) > MaxImport) throw new TresorException(F($"Mehr als {MaxImport} Einträge lassen sich nicht auf einmal importieren."));

        var neueVorlagen = new List<Vorlage>();
        var zuordnung = new Dictionary<Guid, (Guid Vorlage, Dictionary<Guid, Guid> Felder)>();
        foreach (var v in vorlagen)
        {
            string name = NameFuerImport(v.Name);
            var alle = dokument.Vorlagen.Concat(neueVorlagen).ToList();
            var ziel = alle.Find(a => a.Id == v.Id) ?? alle.Find(a => string.Equals(a.Name, name, StringComparison.CurrentCultureIgnoreCase));
            if (ziel is null && name != Vorlage.Leer.Name)
                neueVorlagen.Add(ziel = v with { Name = name, Felder = [.. v.Felder.Select(f => f with { Bezeichnung = NameFuerImport(f.Bezeichnung) })] });
            if (ziel is null || zuordnung.ContainsKey(v.Id)) continue;

            var felder = new Dictionary<Guid, Guid>();
            foreach (var f in v.Felder)
                if ((ziel.Felder.FirstOrDefault(z => z.Id == f.Id)
                     ?? ziel.Felder.FirstOrDefault(z => string.Equals(z.Bezeichnung, f.Bezeichnung.Trim(), StringComparison.CurrentCultureIgnoreCase))) is { } gleich
                    && !felder.ContainsValue(gleich.Id))
                    felder[f.Id] = gleich.Id;
            zuordnung[v.Id] = (ziel.Id, felder);
        }

        var kopie = Kopieren(quelle);
        var ort = dokument.Wurzel;
        if (inVerzeichnis is not null)
        {
            ort = new Verzeichnis { Name = Unvergeben(dokument.Wurzel, true, NameFuerImport(inVerzeichnis)) };
            dokument.Wurzel.Unterverzeichnisse.Add(ort);
        }
        Einsortieren(ort, kopie.Unterverzeichnisse, kopie.Schubladen);
        dokument.Vorlagen.AddRange(neueVorlagen);

        Verzeichnis Kopieren(Verzeichnis v)
        {
            var neu = new Verzeichnis { Name = NameFuerImport(v.Name) };
            Einsortieren(neu, v.Unterverzeichnisse.Select(Kopieren), v.Schubladen.Select(SchubladeAusImport));
            return neu;
        }

        // Andere Programme erlauben gleiche Namen, hier bekommen sie eine Nummer
        static void Einsortieren(Verzeichnis ziel, IEnumerable<Verzeichnis> verzeichnisse, IEnumerable<Tresorschublade> schubladen)
        {
            var namen = new Kopiername.Vergabe(ziel.Unterverzeichnisse.Select(v => v.Name));
            foreach (var v in verzeichnisse)
            {
                v.Name = namen.Frei(v.Name);
                ziel.Unterverzeichnisse.Add(v);
            }
            namen = new Kopiername.Vergabe(ziel.Schubladen.Select(s => s.Name));
            foreach (var s in schubladen)
            {
                s.Name = namen.Frei(s.Name);
                ziel.Schubladen.Add(s);
            }
        }

        Tresorschublade SchubladeAusImport(Tresorschublade s)
        {
            bool bekannt = zuordnung.TryGetValue(s.VorlageId ?? Guid.Empty, out var z);
            var belegt = new HashSet<Guid>();
            return new Tresorschublade
            {
                Name = NameFuerImport(s.Name),
                Notizen = s.Notizen.Trim(),
                VorlageId = bekannt ? z.Vorlage : null,
                IstFavorit = s.IstFavorit,
                ErstelltAm = s.ErstelltAm,
                GeaendertAm = s.GeaendertAm,
                Felder = [.. s.Felder.Select(f => new Feld
                {
                    Bezeichnung = NameFuerImport(f.Bezeichnung), Typ = f.Typ, Sensibel = f.Sensibel, Wert = f.Wert,
                    VorlagenFeldId = bekannt && f.VorlagenFeldId is { } id && z.Felder.TryGetValue(id, out var neu) && belegt.Add(neu) ? neu : null,
                })],
            };
        }
    }

    private static string NameFuerImport(string name)
    {
        name = name.Trim();
        return name.Length == 0 ? T("Ohne Namen") : name.Length > MaxNamenslaenge ? name[..MaxNamenslaenge].TrimEnd() : name;
    }

    // ---- Papierkorb ----

    /// <summary>Verschiebt ein Verzeichnis samt Inhalt oder eine Tresorschublade in den Papierkorb.</summary>
    public PapierkorbEintrag Loeschen(Guid id)
    {
        if (id == dokument.Wurzel.Id) throw new TresorException(T("Die oberste Ebene kann nicht gelöscht werden."));

        PapierkorbEintrag eintrag;
        if (VerzeichnisSuchen(id) is { } verzeichnis)
        {
            var eltern = ElternVon(verzeichnis);
            eltern.Unterverzeichnisse.Remove(verzeichnis);
            eintrag = new PapierkorbEintrag { HerkunftId = eltern.Id, Verzeichnis = verzeichnis };
        }
        else
        {
            var schublade = SchubladeHolen(id);
            var eltern = VerzeichnisVon(schublade);
            eltern.Schubladen.Remove(schublade);
            eintrag = new PapierkorbEintrag { HerkunftId = eltern.Id, Schublade = schublade };
        }
        dokument.Papierkorb.Add(eintrag);
        return eintrag;
    }

    /// <summary>
    /// Stellt am alten Ort wieder her, oder auf der obersten Ebene, falls es ihn nicht mehr gibt.
    /// Ist der Name dort inzwischen vergeben, bekommt das Wiederhergestellte eine Nummer.
    /// </summary>
    /// <returns>Der neue Name, falls einer nötig war, sonst null.</returns>
    public string? Wiederherstellen(Guid eintragId)
    {
        string? neuerName = null;
        var eintrag = PapierkorbHolen(eintragId);
        var ziel = VerzeichnisSuchen(eintrag.HerkunftId) ?? dokument.Wurzel;
        if (eintrag.Verzeichnis is { } verzeichnis)
        {
            if (Tiefe(ziel) + Hoehe(verzeichnis) > MaxTiefe) ziel = dokument.Wurzel;
            string name = Unvergeben(ziel, true, verzeichnis.Name);
            if (name != verzeichnis.Name) verzeichnis.Name = neuerName = name;
            ziel.Unterverzeichnisse.Add(verzeichnis);
        }
        if (eintrag.Schublade is { } schublade)
        {
            string name = Unvergeben(ziel, false, schublade.Name);
            if (name != schublade.Name) schublade.Name = neuerName = name;
            ziel.Schubladen.Add(schublade);
        }
        dokument.Papierkorb.Remove(eintrag);
        return neuerName;
    }

    public void EndgueltigLoeschen(Guid eintragId) => dokument.Papierkorb.Remove(PapierkorbHolen(eintragId));

    public void PapierkorbLeeren() => dokument.Papierkorb.Clear();

    // ---- Felder ----

    /// <summary>Übernimmt Name und Felder aus dem Bearbeitungsmodus, ganz oder gar nicht.</summary>
    public void SchubladeAendern(Guid schubladenId, string name, IReadOnlyList<Feld> felder, string notizen, Guid? vorlageId,
        IReadOnlyList<Notizherkunft>? herkunft = null)
    {
        var schublade = SchubladeHolen(schubladenId);
        // Unverändert geht immer: Ältere Tresore können gleiche Namen enthalten
        name = NamePruefen(name) == schublade.Name ? schublade.Name : FreierName(VerzeichnisVon(schublade), false, name, schubladenId);
        foreach (var feld in felder) feld.Bezeichnung = NamePruefen(feld.Bezeichnung);

        schublade.Name = name;
        schublade.Felder.Clear();
        schublade.Felder.AddRange(felder);
        schublade.Notizen = notizen.Trim();
        // Was in den Notizen gelöscht oder umgeschrieben wurde, soll auch hier nicht stehen bleiben
        var gueltig = (herkunft ?? schublade.NotizHerkunft ?? []).Where(h => Notizblock.Finden(schublade.Notizen, h.Text) >= 0).ToList();
        schublade.NotizHerkunft = gueltig.Count > 0 ? gueltig : null;
        schublade.VorlageId = vorlageId;
        schublade.GeaendertAm = DateTimeOffset.UtcNow;
    }

    public Feld FeldHinzufuegen(Guid schubladenId, Feld feld)
    {
        var schublade = SchubladeHolen(schubladenId);
        feld.Bezeichnung = NamePruefen(feld.Bezeichnung);
        schublade.Felder.Add(feld);
        schublade.GeaendertAm = DateTimeOffset.UtcNow;
        return feld;
    }

    public void FeldAendern(Guid schubladenId, Guid feldId, string bezeichnung, Feldtyp typ, bool sensibel, string wert)
    {
        var schublade = SchubladeHolen(schubladenId);
        var feld = FeldHolen(schublade, feldId);
        feld.Bezeichnung = NamePruefen(bezeichnung);
        feld.Typ = typ;
        feld.Sensibel = sensibel;
        feld.Wert = wert;
        schublade.GeaendertAm = DateTimeOffset.UtcNow;
    }

    public void FeldEntfernen(Guid schubladenId, Guid feldId)
    {
        var schublade = SchubladeHolen(schubladenId);
        schublade.Felder.Remove(FeldHolen(schublade, feldId));
        schublade.GeaendertAm = DateTimeOffset.UtcNow;
    }

    public void FeldVerschieben(Guid schubladenId, Guid feldId, int position)
    {
        var schublade = SchubladeHolen(schubladenId);
        var feld = FeldHolen(schublade, feldId);
        schublade.Felder.Remove(feld);
        Einfuegen(schublade.Felder, feld, position);
        schublade.GeaendertAm = DateTimeOffset.UtcNow;
    }

    // ---- Namen ----

    /// <summary>Warum dieser Name hier nicht geht, oder null. Derselbe Name in einem anderen Verzeichnis stört nicht.</summary>
    /// <param name="ausser">Der Eintrag, der den Namen bekommen soll.</param>
    public string? Namenshindernis(Guid verzeichnisId, bool istVerzeichnis, string name, Guid? ausser = null)
    {
        var ort = VerzeichnisHolen(verzeichnisId);
        return NameVergeben(ort, istVerzeichnis, name.Trim(), ausser) ? Vergeben(ort, istVerzeichnis, name.Trim()) : null;
    }

    /// <summary>Verzeichnis, in dem der Eintrag liegt.</summary>
    public Guid OrtVon(Guid id) => (VerzeichnisSuchen(id) is { } v ? ElternVon(v) : VerzeichnisVon(SchubladeHolen(id))).Id;

    /// <summary>Der Name selbst oder, wenn es ihn hier schon gibt, der nächste mit Nummer.</summary>
    public string UnvergebenerName(Guid verzeichnisId, bool istVerzeichnis, string name) => Unvergeben(VerzeichnisHolen(verzeichnisId), istVerzeichnis, name);

    private static string Unvergeben(Verzeichnis ort, bool istVerzeichnis, string name) =>
        NameVergeben(ort, istVerzeichnis, name) ? Kopiername.Naechster(name, istVerzeichnis ? ort.Unterverzeichnisse.Select(v => v.Name) : ort.Schubladen.Select(s => s.Name)) : name;

    private string FreierName(Verzeichnis ort, bool istVerzeichnis, string name, Guid? ausser = null)
    {
        name = NamePruefen(name);
        return NameVergeben(ort, istVerzeichnis, name, ausser) ? throw new TresorException(Vergeben(ort, istVerzeichnis, name)) : name;
    }

    private static bool NameVergeben(Verzeichnis ort, bool istVerzeichnis, string name, Guid? ausser = null) => istVerzeichnis
        ? ort.Unterverzeichnisse.Any(v => v.Id != ausser && GleicherName(v.Name, name))
        : ort.Schubladen.Any(s => s.Id != ausser && GleicherName(s.Name, name));

    private static bool GleicherName(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.CurrentCultureIgnoreCase);

    private string Vergeben(Verzeichnis ort, bool istVerzeichnis, string name) =>
        (ort == dokument.Wurzel ? T("Auf der obersten Ebene") : F($"In „{ort.Name}“"))
        + F($" gibt es bereits {(istVerzeichnis ? T("ein Verzeichnis") : T("eine Tresorschublade"))} mit dem Namen „{name}“.");

    /// <summary>Nur was neu in das Ziel kommt. Umsortieren geht auch dort, wo es aus älteren Tresoren schon gleiche Namen gibt.</summary>
    private void NamenImZielPruefen(Verzeichnis ziel, List<Verzeichnis> verzeichnisse, List<Tresorschublade> schubladen)
    {
        Pruefen(true, ziel.Unterverzeichnisse.ConvertAll(v => v.Name), verzeichnisse.Where(v => !ziel.Unterverzeichnisse.Contains(v)).Select(v => v.Name));
        Pruefen(false, ziel.Schubladen.ConvertAll(s => s.Name), schubladen.Where(s => !ziel.Schubladen.Contains(s)).Select(s => s.Name));

        void Pruefen(bool istVerzeichnis, List<string> vorhanden, IEnumerable<string> neue)
        {
            foreach (string name in neue)
            {
                if (vorhanden.Any(v => GleicherName(v, name)))
                    throw new TresorException(Vergeben(ziel, istVerzeichnis, name) + T(" Bitte vorher eines von beiden umbenennen."));
                vorhanden.Add(name);
            }
        }
    }

    // ---- Hilfen ----

    private static string NamePruefen(string name)
    {
        name = name.Trim();
        if (name.Length == 0) throw new TresorException(T("Der Name darf nicht leer sein."));
        if (name.Length > MaxNamenslaenge)
            throw new TresorException(F($"Der Name darf höchstens {MaxNamenslaenge} Zeichen lang sein."));
        return name;
    }

    private static void Einfuegen<T>(List<T> liste, T element, int? position) =>
        liste.Insert(Math.Clamp(position ?? liste.Count, 0, liste.Count), element);

    private static IEnumerable<Verzeichnis> Alle(Verzeichnis start)
    {
        var offen = new Stack<Verzeichnis>([start]);
        while (offen.TryPop(out var v))
        {
            yield return v;
            foreach (var u in v.Unterverzeichnisse) offen.Push(u);
        }
    }

    private static Verzeichnis? Suchen(Verzeichnis start, Func<Verzeichnis, bool> bedingung) =>
        Alle(start).FirstOrDefault(bedingung);

    private static int Hoehe(Verzeichnis v) =>
        1 + v.Unterverzeichnisse.Select(Hoehe).DefaultIfEmpty(0).Max();

    /// <summary>Oberste Ebene = 0.</summary>
    private int Tiefe(Verzeichnis v)
    {
        int tiefe = 0;
        for (; v != dokument.Wurzel; v = ElternVon(v)) tiefe++;
        return tiefe;
    }

    private void TiefePruefen(Verzeichnis ziel, int hoehe)
    {
        if (Tiefe(ziel) + hoehe > MaxTiefe)
            throw new TresorException(F($"Mehr als {MaxTiefe} Ebenen sind nicht möglich."));
    }

    private Verzeichnis ElternVon(Verzeichnis kind) =>
        Suchen(dokument.Wurzel, v => v.Unterverzeichnisse.Contains(kind)) ?? throw NichtGefunden();

    private Verzeichnis VerzeichnisVon(Tresorschublade schublade) =>
        Suchen(dokument.Wurzel, v => v.Schubladen.Contains(schublade)) ?? throw NichtGefunden();

    private Verzeichnis VerzeichnisHolen(Guid id) => VerzeichnisSuchen(id) ?? throw NichtGefunden();

    private Tresorschublade SchubladeHolen(Guid id) => SchubladeSuchen(id) ?? throw NichtGefunden();

    private static Feld FeldHolen(Tresorschublade s, Guid id) =>
        s.Felder.FirstOrDefault(f => f.Id == id) ?? throw NichtGefunden();

    private PapierkorbEintrag PapierkorbHolen(Guid id) =>
        dokument.Papierkorb.FirstOrDefault(e => e.Id == id) ?? throw NichtGefunden();

    private static TresorException NichtGefunden() => new(T("Das Element wurde nicht gefunden."));
}
