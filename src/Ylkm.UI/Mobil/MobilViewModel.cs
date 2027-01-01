using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ylkm.Core.Modell;
using Ylkm.UI.Dienste;
using Ylkm.UI.ViewModels;
using static Ylkm.Core.Sprache;

namespace Ylkm.UI.Mobil;

/// <summary>Die vier Bereiche der Navigationsleiste.</summary>
public enum Bereich { Tresor, Favoriten, Generator, Mehr }

/// <summary>
/// Bedienung für Smartphone und Tablet nach Material Design 3: Jedes Verzeichnis ist eine eigene Seite, langes Tippen öffnet
/// die Funktionen. Die Arbeit erledigen dieselben Klassen wie unter Windows, hier steht nur, was gerade zu sehen ist.
/// </summary>
public sealed partial class MobilViewModel : ObservableObject
{
    private TresorViewModel? _tresor;

    public MobilViewModel(HauptViewModel haupt)
    {
        Haupt = haupt;
        haupt.PropertyChanged += HauptGeaendert;
        TresorWechseln();
    }

    public HauptViewModel Haupt { get; }
    public TresorViewModel? Tresor => _tresor;

    // ---- Was zu sehen ist ----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstTresor), nameof(IstFavoriten), nameof(IstGenerator), nameof(IstMehr), nameof(ZeigtListe), nameof(ZeigtDetail),
        nameof(ZeigtStart), nameof(ZeigtTresorbereich), nameof(Listentitel), nameof(Pfad), nameof(HatPfad), nameof(KannZurueck), nameof(KannAnlegen), nameof(KannAnlegenUnten), nameof(Leertext))]
    public partial Bereich Bereich { get; private set; }

    public bool IstTresor => Bereich == Bereich.Tresor;
    public bool IstFavoriten => Bereich == Bereich.Favoriten;
    public bool IstGenerator => Bereich == Bereich.Generator;
    public bool IstMehr => Bereich == Bereich.Mehr;
    private bool IstListenbereich => Bereich is Bereich.Tresor or Bereich.Favoriten;

    /// <summary>Platz für Liste und Inhalt nebeneinander. Setzt die Ansicht je nach Fenstergröße.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZeigtListe), nameof(ZeigtDetail), nameof(ZeigtPlatzhalter), nameof(DetailKannZurueck))]
    public partial bool IstZweispaltig { get; set; }

    /// <summary>Verzeichnis, dessen Inhalt zu sehen ist. null: oberste Ebene.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Listentitel), nameof(Pfad), nameof(HatPfad), nameof(KannZurueck), nameof(Leertext), nameof(Uebernahmetext), nameof(KannHierher))]
    public partial KnotenViewModel? Ort { get; private set; }

    /// <summary>Die geöffnete Tresorschublade. Wird beim langen Tippen auf eine andere absichtlich nicht gewechselt.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZeigtListe), nameof(ZeigtDetail), nameof(ZeigtPlatzhalter), nameof(Schubladenpfad), nameof(KannAnlegen), nameof(KannAnlegenUnten))]
    public partial SchubladeViewModel? Offen { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZeigtListe), nameof(ZeigtDetail), nameof(IstNormaleListe), nameof(KannAnlegen), nameof(KannAnlegenUnten))]
    public partial bool IstSuche { get; private set; }

    public bool ZeigtStart => IstListenbereich && _tresor is null;
    public bool ZeigtTresorbereich => IstListenbereich && _tresor is not null;
    public bool ZeigtListe => ZeigtTresorbereich && (Offen is null || IstZweispaltig);
    public bool ZeigtDetail => ZeigtTresorbereich && (Offen is not null || IstZweispaltig);
    public bool ZeigtPlatzhalter => Offen is null && IstZweispaltig;
    public bool DetailKannZurueck => !IstZweispaltig;
    public bool IstNormaleListe => !IstSuche && !HatMarkierung && !HatVerschiebung;
    public bool HatMarkierung => _tresor is { HatMarkierung: true };
    public bool KannAnlegen => IstTresor && ZeigtTresorbereich && !HatMarkierung && !IstSuche && Haupt.Inhalt is TresorViewModel;
    /// <summary>Der freie Knopf über der Liste. In einer Tresorschublade steht dort der Stift.</summary>
    public bool KannAnlegenUnten => KannAnlegen && ZeigtListe && Offen is null;
    public bool KannZurueck => IstTresor && Ort is not null;

    public string Listentitel => IstFavoriten ? T("Favoriten") : Ort?.Name ?? _tresor?.Tresorname ?? "";
    public string Pfad => IstFavoriten || Ort is null ? "" : Pfadtext(Ort.Eltern);
    public bool HatPfad => Pfad.Length > 0;
    public string Schubladenpfad => Offen is null || _tresor?.KnotenZu(Offen.Id) is not { } knoten ? "" : Pfadtext(knoten.Eltern);
    public string? Uebernahmetext => Ort is null && IstTresor ? _tresor?.Uebernahmetext : null;
    public string Leertext => IstFavoriten ? T("Noch keine Favoriten. In einer Tresorschublade auf den Stern tippen, dann erscheint sie hier.")
        : Ort is null ? T("Noch nichts angelegt. Beginne unten mit „+“, zum Beispiel mit einem Verzeichnis „Privat“ oder „Banken“.")
        : T("Dieses Verzeichnis ist leer.");

    /// <summary>„Mein Tresor › Finanzen ›“</summary>
    private string Pfadtext(KnotenViewModel? verzeichnis)
    {
        var teile = new List<string>();
        for (var k = verzeichnis; k is not null; k = k.Eltern) teile.Insert(0, k.Name);
        teile.Insert(0, _tresor?.Tresorname ?? "");
        return string.Join(Tresorsuche.Trenner, teile) + Tresorsuche.Trenner.TrimEnd();
    }

    public ObservableCollection<KnotenViewModel> Verzeichnisse { get; } = [];
    public ObservableCollection<KnotenViewModel> Schubladen { get; } = [];

    [ObservableProperty]
    public partial bool HatBeides { get; private set; }

    [ObservableProperty]
    public partial bool IstLeer { get; private set; }

    private INotifyCollectionChanged? _quelle;

    /// <summary>Holt den Inhalt der Seite neu und beobachtet das Verzeichnis dahinter.</summary>
    private void ListeAktualisieren()
    {
        if (_quelle is not null) _quelle.CollectionChanged -= QuelleGeaendert;
        var favoriten = _tresor?.Baum.FirstOrDefault(k => k.IstFavoritenliste);
        var knoten = IstFavoriten ? favoriten?.Kinder : Ort?.Kinder ?? _tresor?.Baum;
        // Ohne Favoriten gibt es deren Liste noch nicht, dann den Baum beobachten
        _quelle = knoten ?? _tresor?.Baum;
        if (_quelle is not null) _quelle.CollectionChanged += QuelleGeaendert;

        Angleichen(Verzeichnisse, knoten?.Where(k => k is { IstVerzeichnis: true, IstFavoritenliste: false }));
        Angleichen(Schubladen, knoten?.Where(k => !k.IstVerzeichnis));
        HatBeides = Verzeichnisse.Count > 0 && Schubladen.Count > 0;
        IstLeer = Verzeichnisse.Count + Schubladen.Count == 0;
        GewaehltMarkieren();
    }

    private void QuelleGeaendert(object? sender, NotifyCollectionChangedEventArgs e) => ListeAktualisieren();

    private static void Angleichen(ObservableCollection<KnotenViewModel> liste, IEnumerable<KnotenViewModel>? soll)
    {
        var neu = soll?.ToList() ?? [];
        if (liste.SequenceEqual(neu)) return;
        liste.Clear();
        foreach (var k in neu) liste.Add(k);
    }

    // ---- Zustand der übrigen Klassen verfolgen ----

    private void HauptGeaendert(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(HauptViewModel.Inhalt)) TresorWechseln();
    }

    private void TresorWechseln()
    {
        if (_tresor is not null) _tresor.PropertyChanged -= TresorGeaendert;
        _tresor = Haupt.Inhalt as TresorViewModel;
        if (_tresor is not null) _tresor.PropertyChanged += TresorGeaendert;
        Blatt = null;
        Zuverschieben = null;
        Generator?.Bereinigen();
        Generator = null; // enthält womöglich ein Passwort
        IstSuche = false;
        Offen = null;
        Ort = null;
        Bereich = Bereich.Tresor;
        OnPropertyChanged(string.Empty);
        ListeAktualisieren();
    }

    private void TresorGeaendert(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(TresorViewModel.HatMarkierung):
                OnPropertyChanged(nameof(HatMarkierung));
                OnPropertyChanged(nameof(IstNormaleListe));
                OnPropertyChanged(nameof(KannAnlegen));
                OnPropertyChanged(nameof(KannAnlegenUnten));
                break;
            case nameof(TresorViewModel.Verzeichnispfad):
                // Kommt nach jeder Änderung am Baum
                Aufraeumen();
                break;
        }
    }

    /// <summary>Zieht nach, wenn das gezeigte Verzeichnis oder die Tresorschublade umbenannt, verschoben oder gelöscht wurde.</summary>
    private void Aufraeumen()
    {
        if (_tresor is null || _tresor.IstGesperrt) return;
        while (Ort is not null && !_tresor.GibtEs(Ort.Id)) Ort = Ort.Eltern;
        if (Zuverschieben is not null && !_tresor.GibtEs(Zuverschieben.Id)) VerschiebungBeenden();
        if (Offen is not null && !_tresor.GibtEs(Offen.Id)) Offen = null;
        else if (Offen is not null && Offen != _tresor.Schublade && !_blattOffen) Offen.Aktualisieren();
        ListeAktualisieren();
        foreach (string name in new[] { nameof(Listentitel), nameof(Pfad), nameof(HatPfad), nameof(Schubladenpfad) }) OnPropertyChanged(name);
    }

    private void GewaehltMarkieren()
    {
        foreach (var k in Schubladen) k.IstGeoeffnet = Offen is not null && k.Id == Offen.Id;
    }

    partial void OnOffenChanged(SchubladeViewModel? oldValue, SchubladeViewModel? newValue)
    {
        oldValue?.Verdecken();
        GewaehltMarkieren();
    }

    partial void OnOrtChanged(KnotenViewModel? value) => ListeAktualisieren();

    // ---- Navigation ----

    [RelayCommand]
    private async Task BereichWaehlen(Bereich ziel)
    {
        if (Haupt.HatDialog || Haupt.Arbeitet || !await FertigBearbeitenAsync()) return;
        bool erneut = ziel == Bereich && !HatMarkierung && !IstSuche;
        VerschiebungBeenden();
        MarkierungBeenden();
        SucheBeenden();
        if (ziel is Bereich.Tresor or Bereich.Favoriten)
        {
            // Noch einmal auf den Bereich tippen führt eine Ebene zurück
            if (erneut && ziel == Bereich.Tresor && (Offen is null || IstZweispaltig)) Ort = Ort?.Eltern;
            if (erneut || !IstZweispaltig) SchubladeSchliessen();
        }
        Generator = ziel == Bereich.Generator ? new GeneratorDialog(Haupt.Kopieren) : null;
        Bereich = ziel;
        if (ziel == Bereich.Mehr)
            foreach (string name in new[] { nameof(ZeigtFingerabdruckwahl), nameof(KannFingerabdruck), nameof(FingerabdruckText) }) OnPropertyChanged(name);
        ListeAktualisieren();
        AuswahlHerstellen();
    }

    /// <summary>Zeile angetippt.</summary>
    [RelayCommand]
    private async Task Oeffnen(KnotenViewModel knoten)
    {
        if (_tresor is not { } tresor) return;
        if (tresor.IstAuswahlmodus)
        {
            tresor.MarkierungUmschalten(knoten);
            if (!tresor.HatMarkierung) AuswahlHerstellen();
            return;
        }
        if (!await FertigBearbeitenAsync()) return;
        if (knoten.IstVerzeichnis)
        {
            Ort = knoten;
            SchubladeSchliessen();
        }
        else SchubladeZeigen(knoten);
    }

    [RelayCommand]
    private async Task TrefferOeffnen(Suchtreffer treffer)
    {
        if (_tresor is not { } tresor || !await FertigBearbeitenAsync() || tresor.KnotenZu(treffer.Id) is not { } knoten) return;
        if (!knoten.IstVerzeichnis)
        {
            SchubladeZeigen(knoten);
            return;
        }
        SucheBeenden();
        Bereich = Bereich.Tresor;
        Ort = knoten;
        SchubladeSchliessen();
    }

    private void SchubladeZeigen(KnotenViewModel knoten)
    {
        _tresor!.Auswahl = knoten;
        Offen = _tresor.Schublade;
    }

    private void SchubladeSchliessen()
    {
        Offen = null;
        AuswahlHerstellen();
    }

    /// <summary>Die Auswahl im Tresor bestimmt, wo Neues entsteht und worauf Funktionen wirken.</summary>
    private void AuswahlHerstellen()
    {
        if (_tresor is not { IstGesperrt: false } tresor || tresor.HatMarkierung) return;
        if (Offen is not null && tresor.KnotenZu(Offen.Id) is { } offen)
        {
            if (tresor.Schublade == Offen) return;
            tresor.Auswahl = offen;
            Offen = tresor.Schublade;
        }
        else tresor.Auswahl = Ort;
    }

    /// <returns>false, wenn weiter bearbeitet werden soll.</returns>
    private async Task<bool> FertigBearbeitenAsync() =>
        _tresor is not { Schublade.IstBearbeitung: true } tresor || await tresor.BearbeitungAbschliessenAsync();

    /// <summary>Zurück-Pfeil, Zurück-Taste oder -Geste.</summary>
    /// <returns>false, wenn es nichts mehr zurückzugehen gibt.</returns>
    public bool Zurueck()
    {
        if (Haupt.Arbeitet) return true;
        if (Blatt is not null)
        {
            BlattSchliessen();
            return true;
        }
        if (Haupt.Dialog is { } dialog)
        {
            dialog.KreuzCommand.Execute(null);
            return true;
        }
        if (Haupt.Inhalt is StartViewModel { IstNeu: true } start)
        {
            start.AbbrechenCommand.Execute(null);
            return true;
        }
        if (Bereich is Bereich.Generator or Bereich.Mehr)
        {
            BereichWaehlenCommand.Execute(Bereich.Tresor);
            return true;
        }
        if (_tresor is not { } tresor) return false;
        if (tresor.Schublade is { IstBearbeitung: true } bearbeitet)
        {
            bearbeitet.AbbrechenCommand.Execute(null);
            return true;
        }
        if (HatMarkierung)
        {
            MarkierungBeenden();
            return true;
        }
        if (HatVerschiebung)
        {
            VerschiebungBeenden();
            return true;
        }
        if (Offen is not null && !IstZweispaltig)
        {
            SchubladeSchliessen();
            return true;
        }
        if (IstSuche)
        {
            SucheBeenden();
            return true;
        }
        if (IstFavoriten)
        {
            BereichWaehlenCommand.Execute(Bereich.Tresor);
            return true;
        }
        if (Ort is null) return false;
        Ort = Ort.Eltern;
        SchubladeSchliessen();
        return true;
    }

    [RelayCommand]
    private void ZurueckGehen() => Zurueck();

    // ---- Suche ----

    [RelayCommand]
    private async Task SucheBeginnen()
    {
        if (_tresor is null || !await FertigBearbeitenAsync()) return;
        if (!IstZweispaltig) SchubladeSchliessen();
        IstSuche = true;
    }

    private void SucheBeenden()
    {
        if (!IstSuche) return;
        IstSuche = false;
        if (_tresor is not null) _tresor.Suchtext = "";
    }

    // ---- Mehrere auswählen ----

    [RelayCommand]
    private void MarkierungBeenden()
    {
        if (_tresor is not { HatMarkierung: true } tresor) return;
        tresor.MarkierungAufheben();
        AuswahlHerstellen();
    }

    [RelayCommand]
    private Task MarkierteVerschieben() => MitMarkiertenAsync(t => t.VerschiebenNachCommand.ExecuteAsync(null));

    [RelayCommand]
    private Task MarkierteKopieren() => MitMarkiertenAsync(t => t.KopierenNachCommand.ExecuteAsync(null));

    [RelayCommand]
    private Task MarkierteLoeschen() => MitMarkiertenAsync(t => t.LoeschenCommand.ExecuteAsync(null));

    /// <summary>Hebt die Markierung nur auf, wenn wirklich etwas geschehen ist.</summary>
    private async Task MitMarkiertenAsync(Func<TresorViewModel, Task> arbeit)
    {
        if (_tresor is not { } tresor) return;
        int vorher = tresor.Aenderungen;
        await arbeit(tresor);
        if (tresor != _tresor || tresor.IstGesperrt || tresor.Aenderungen == vorher) return;
        tresor.MarkierungAufheben();
        AuswahlHerstellen();
    }

    // ---- Mit dem Finger verschieben ----

    /// <summary>Ist hervorgehoben und lässt sich sofort ziehen, ohne vorher lange zu tippen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatVerschiebung), nameof(IstNormaleListe), nameof(Verschiebetitel), nameof(Verschiebehinweis), nameof(KannZielWaehlen), nameof(KannHierher))]
    public partial KnotenViewModel? Zuverschieben { get; private set; }

    public bool HatVerschiebung => Zuverschieben is not null;
    public string Verschiebetitel => Zuverschieben is null ? "" : F($"„{Zuverschieben.Name}“ verschieben");
    public string Verschiebehinweis => Zuverschieben is { IstVerweis: true } ? T("Mit dem Finger nach oben oder unten ziehen") : T("Mit dem Finger ziehen oder ein Ziel wählen");
    public bool KannZielWaehlen => Zuverschieben is { IstVerweis: false };

    /// <summary>In ein anderes Verzeichnis gewechselt: Dann geht es auch ohne Ziehen.</summary>
    public bool KannHierher => Zuverschieben is { IstVerweis: false } knoten && knoten.Eltern != Ort && Ort != knoten && Ort?.LiegtIn(knoten) != true;

    partial void OnZuverschiebenChanged(KnotenViewModel? oldValue, KnotenViewModel? newValue)
    {
        if (oldValue is not null) oldValue.IstGezogen = false;
        if (newValue is not null) newValue.IstGezogen = true;
    }

    private Task VerschiebungBeginnen(KnotenViewModel knoten)
    {
        Zuverschieben = knoten;
        return Task.CompletedTask;
    }

    [RelayCommand]
    public void VerschiebungBeenden() => Zuverschieben = null;

    [RelayCommand]
    private async Task ZielWaehlen()
    {
        if (Zuverschieben is not { } knoten || _tresor is not { } tresor) return;
        int vorher = tresor.Aenderungen;
        await AmOrtAsync(knoten, tresor.VerschiebenNachCommand);
        _blattOffen = false;
        if (tresor.IstGesperrt) return;
        if (tresor.Aenderungen != vorher) VerschiebungBeenden();
        AuswahlHerstellen();
    }

    [RelayCommand]
    private Task Hierher() => Zuverschieben is { } knoten && KannHierher ? AblegenAsync(knoten, Ort, Ablage.Hinein) : Task.CompletedTask;

    /// <summary>Beim Ziehen über einem Verzeichnis verweilt: Es öffnet sich wie beim Antippen.</summary>
    /// <returns>false, wenn das hier nicht geht.</returns>
    public bool BeimZiehenOeffnen(KnotenViewModel gezogen, KnotenViewModel? verzeichnis)
    {
        if (!IstTresor || gezogen.IstVerweis || verzeichnis == gezogen || verzeichnis?.LiegtIn(gezogen) == true) return false;
        Ort = verzeichnis;
        return true;
    }

    public async Task AblegenAsync(KnotenViewModel gezogen, KnotenViewModel? ziel, Ablage ablage)
    {
        if (_tresor is not { } tresor) return;
        VerschiebungBeenden();
        _blattOffen = true; // hält die Seite, während sich der Baum ändert
        try { await tresor.AblegenAsync([gezogen], ziel, ablage, zeigen: false); }
        finally
        {
            _blattOffen = false;
            AuswahlHerstellen();
            ListeAktualisieren();
        }
    }

    // ---- Generator ----

    [ObservableProperty]
    public partial GeneratorDialog? Generator { get; private set; }

    // ---- Funktionen am unteren Rand ----

    /// <summary><see cref="Funktionsblatt"/> oder <see cref="Feldblatt"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatBlatt))]
    public partial ObservableObject? Blatt { get; private set; }

    public bool HatBlatt => Blatt is not null;
    private bool _blattOffen;

    [RelayCommand]
    public void BlattSchliessen()
    {
        var feld = (Blatt as Feldblatt)?.Feld;
        Blatt = null;
        // Ein gerade hinzugefügtes Feld, in dem nichts steht, war wohl ein Versehen
        if (feld is { OhneBezeichnung: true, OhneInhalt: true } && Offen is { IstBearbeitung: true } offen) offen.Entwuerfe.Remove(feld);
        if (!_blattOffen) return;
        _blattOffen = false;
        AuswahlHerstellen();
    }

    /// <summary>Schließt das Blatt, führt die Funktion aus und stellt danach die Seite wieder her.</summary>
    [RelayCommand]
    private async Task FunktionAusfuehren(Funktion funktion)
    {
        Blatt = null;
        try
        {
            await funktion.Arbeit();
        }
        finally
        {
            _blattOffen = false;
            if (Blatt is null) AuswahlHerstellen();
        }
    }

    private void BlattZeigen(string titel, string? untertitel, params Funktion?[] funktionen) =>
        Blatt = new Funktionsblatt(titel, untertitel, [.. funktionen.OfType<Funktion>()]);

    /// <summary>Langes Tippen auf eine Zeile.</summary>
    [RelayCommand]
    private async Task Funktionen(KnotenViewModel knoten)
    {
        if (_tresor is not { } tresor || Blatt is not null || Haupt.HatDialog) return;
        if (tresor.IstAuswahlmodus)
        {
            await Oeffnen(knoten);
            return;
        }
        if (!await FertigBearbeitenAsync()) return;
        _blattOffen = true;
        tresor.Auswahl = knoten;
        KnotenblattZeigen(knoten, tresor, mitAuswahl: true);
    }

    private void KnotenblattZeigen(KnotenViewModel knoten, TresorViewModel tresor, bool mitAuswahl)
    {
        var echt = tresor.KnotenZu(knoten.Id) ?? knoten;
        string ort = echt.Eltern is { } eltern ? F($" in „{eltern.Name}“") : "";
        bool verweis = knoten.IstVerweis, lade = !knoten.IstVerzeichnis;
        bool favorit = verweis || lade && tresor.Schublade is { IstFavorit: true };
        BlattZeigen(knoten.Name, knoten.Art + ort,
            lade ? new(T("Bearbeiten"), "stift", () => BearbeitenAsync(knoten)) : null,
            verweis ? new(T("Im Verzeichnis zeigen"), "ordner", () => ImVerzeichnisZeigenAsync(echt)) : null,
            new(T("Umbenennen"), "text", () => tresor.UmbenennenCommand.ExecuteAsync(null)),
            lade ? new(favorit ? T("Aus Favoriten entfernen") : T("Als Favorit markieren"), "stern", () => tresor.FavoritUmschaltenCommand.ExecuteAsync(null)) : null,
            verweis ? new(T("Kopie erstellen"), "kopieren", () => tresor.KopierenCommand.ExecuteAsync(null)) : new(T("Kopieren nach …"), "kopieren", () => tresor.KopierenNachCommand.ExecuteAsync(null)),
            // Auf der eigenen Seite geht es mit dem Finger, für das gerade geöffnete Verzeichnis nur über die Zielauswahl
            new(verweis ? T("Verschieben") : T("Verschieben nach …"), "verschieben", () => mitAuswahl ? VerschiebungBeginnen(knoten) : tresor.VerschiebenNachCommand.ExecuteAsync(null)),
            mitAuswahl && !verweis ? new(T("Mehrere auswählen"), "auswahl", () => { tresor.AuswahlBeginnenCommand.Execute(null); return Task.CompletedTask; }) : null,
            verweis ? null : new(T("In den Papierkorb"), "papierkorb", () => tresor.LoeschenCommand.ExecuteAsync(null), Gefaehrlich: true));
    }

    private Task BearbeitenAsync(KnotenViewModel knoten)
    {
        SchubladeZeigen(knoten);
        Offen?.BearbeitenCommand.Execute(null);
        return Task.CompletedTask;
    }

    private Task ImVerzeichnisZeigenAsync(KnotenViewModel echt)
    {
        Bereich = Bereich.Tresor;
        Ort = echt.Eltern;
        SchubladeSchliessen();
        ListeAktualisieren();
        return Task.CompletedTask;
    }

    /// <summary>Drei Punkte oben: Funktionen für das Verzeichnis, in dem man sich befindet.</summary>
    [RelayCommand]
    private async Task Seitenfunktionen()
    {
        if (_tresor is not { } tresor || !await FertigBearbeitenAsync()) return;
        if (Ort is not { } ort || !IstTresor) return;
        _blattOffen = true;
        tresor.Auswahl = ort;
        KnotenblattZeigen(ort, tresor, mitAuswahl: false);
    }

    [RelayCommand]
    private void Schubladenfunktionen()
    {
        if (Offen is not { } offen || _tresor is not { } tresor || tresor.KnotenZu(offen.Id) is not { } knoten) return;
        if (offen.IstBearbeitung)
        {
            BlattZeigen(offen.Name, null, new Funktion(T("Vorlage wechseln …"), "vorlage", () => offen.VorlageWechselnCommand.ExecuteAsync(null)));
            return;
        }
        // Umbenennen und Verschieben geht nur am eigentlichen Ort, nicht über den Verweis in den Favoriten
        BlattZeigen(offen.Name, null,
            new(T("Umbenennen"), "text", () => AmOrtAsync(knoten, tresor.UmbenennenCommand)),
            new(T("Vorlage wechseln …"), "vorlage", () => offen.VorlageWechselnCommand.ExecuteAsync(null)),
            offen.HatFelder ? new(T("Als neue Vorlage speichern …"), "plus", () => offen.AlsVorlageCommand.ExecuteAsync(null)) : null,
            offen.HatVorlage ? new(T("Zuordnung zur Vorlage aufheben"), "schliessen", () => offen.ZuordnungAufhebenCommand.ExecuteAsync(null)) : null,
            new(T("Kopieren nach …"), "kopieren", () => AmOrtAsync(knoten, tresor.KopierenNachCommand)),
            new(T("Verschieben nach …"), "verschieben", () => AmOrtAsync(knoten, tresor.VerschiebenNachCommand)),
            new(T("In den Papierkorb"), "papierkorb", () => AmOrtAsync(knoten, tresor.LoeschenCommand), Gefaehrlich: true));
    }

    private Task AmOrtAsync(KnotenViewModel knoten, IAsyncRelayCommand befehl)
    {
        _blattOffen = true;
        _tresor!.Auswahl = knoten;
        return befehl.ExecuteAsync(null);
    }

    [RelayCommand]
    private void Anlegen() => BlattZeigen(T("Neu anlegen"), Ort is null ? T("Auf der obersten Ebene") : F($"In „{Ort.Name}“"),
        new(T("Tresorschublade"), "schublade", async () =>
        {
            if (_tresor is not { } tresor) return;
            tresor.Auswahl = Ort;
            await tresor.NeueSchubladeCommand.ExecuteAsync(null);
            if (tresor.Schublade is { IstBearbeitung: true } neu) Offen = neu;
        }),
        new(T("Verzeichnis"), "ordner", async () =>
        {
            if (_tresor is not { } tresor) return;
            Offen = null;
            tresor.Auswahl = Ort;
            await tresor.NeuesVerzeichnisCommand.ExecuteAsync(null);
        }));

    // ---- Felder bearbeiten ----

    [RelayCommand]
    public void Feldfunktionen(FeldEntwurf feld)
    {
        if (Offen is { IstBearbeitung: true } offen) Blatt = new Feldblatt(feld, offen, this);
    }

    [RelayCommand]
    private void FeldHinzufuegen()
    {
        if (Offen is not { IstBearbeitung: true } offen) return;
        offen.FeldHinzufuegenCommand.Execute(null);
        Feldfunktionen(offen.Entwuerfe[^1]);
    }

    // ---- Bereich „Mehr“ ----

    public bool ZeigtFingerabdruckwahl => Haupt.Fingerabdruck is not null && _tresor is not null;
    public bool KannFingerabdruck => Haupt.Fingerabdruck is { Verfuegbar: true };
    public string FingerabdruckText => KannFingerabdruck ? T("Gilt für diesen Tresor auf diesem Gerät") : T("Auf diesem Gerät ist kein Fingerabdruck eingerichtet");

    [RelayCommand]
    private Task FingerabdruckUmschalten() => _tresor is { } tresor && Haupt.IstMenueAktiv ? tresor.FingerabdruckSetzenAsync(!tresor.HatFingerabdruck) : Task.CompletedTask;

    public string Versionstext => F($"Version {Programminfo.VolleVersion}");
    public string ErscheinungText => Haupt.Erscheinung switch { Erscheinung.Hell => T("Hell"), Erscheinung.Dunkel => T("Dunkel"), _ => Haupt.SystemErscheinung };
    public string SperrzeitText => Sperrzeit(Haupt.SperreNachMinuten);
    public string SprachText => Haupt.Sprachwahl switch { "de" => "Deutsch", "en" => "English", _ => Haupt.SystemErscheinung };

    [RelayCommand]
    private void SpracheFragen() => BlattZeigen(T("Sprache (Language)"), null, [.. new[] { ("de", "Deutsch"), ("en", "English"), ("system", Haupt.SystemErscheinung) }
        .Select(w => new Funktion(w.Item2, Haupt.Sprachwahl == w.Item1 ? "haken" : "", () =>
        {
            Haupt.SpracheWaehlenCommand.Execute(w.Item1);
            return Task.CompletedTask;
        }))]);

    private static string Sperrzeit(int minuten) => minuten == 1 ? T("Nach 1 Minute") : F($"Nach {minuten} Minuten");

    [RelayCommand]
    private void ErscheinungFragen() => BlattZeigen(T("Erscheinung"), null, [.. new[] { (Erscheinung.Hell, T("Hell")), (Erscheinung.Dunkel, T("Dunkel")), (Erscheinung.WieWindows, Haupt.SystemErscheinung) }
        .Select(w => new Funktion(w.Item2, Haupt.Erscheinung == w.Item1 ? "haken" : "", () =>
        {
            Haupt.ErscheinungWaehlenCommand.Execute(w.Item1);
            OnPropertyChanged(nameof(ErscheinungText));
            return Task.CompletedTask;
        }))]);

    [RelayCommand]
    private void SperrzeitFragen() => BlattZeigen(T("Automatisch sperren"), T("Ohne Eingabe"), [.. new[] { 1, 5, 15, 30 }
        .Select(m => new Funktion(Sperrzeit(m), Haupt.SperreNachMinuten == m ? "haken" : "", () =>
        {
            Haupt.SperrzeitWaehlenCommand.Execute(m);
            OnPropertyChanged(nameof(SperrzeitText));
            return Task.CompletedTask;
        }))]);

    [RelayCommand]
    private void ExportFragen() => BlattZeigen(T("Exportieren"), T("Die Datei ist unverschlüsselt."),
        new(T("XML, enthält alles"), "teilen", () => Haupt.ExportierenCommand.ExecuteAsync(Austauschformat.Xml)),
        new(T("HTML, zum Lesen und Drucken"), "teilen", () => Haupt.ExportierenCommand.ExecuteAsync(Austauschformat.Html)),
        new(T("CSV, für Tabellen und andere Programme"), "teilen", () => Haupt.ExportierenCommand.ExecuteAsync(Austauschformat.Csv)));

    [RelayCommand]
    private Task Lizenzseite(int reiter) => Haupt.IstMenueAktiv ? Haupt.ZeigenAsync(new InfoDialog(Haupt) { Reiter = reiter }) : Task.CompletedTask;

    [RelayCommand]
    private void Vorlagenfunktionen(VorlagenZeile zeile) => BlattZeigen(zeile.Name, zeile.Angaben,
        new(T("Bearbeiten"), "stift", () => zeile.Dialog.BearbeitenCommand.ExecuteAsync(zeile)),
        new(T("Umbenennen"), "text", () => zeile.Dialog.UmbenennenCommand.ExecuteAsync(zeile)),
        new(T("Kopie erstellen"), "kopieren", () => zeile.Dialog.KopierenCommand.ExecuteAsync(zeile)),
        new(T("Löschen"), "papierkorb", () => zeile.Dialog.LoeschenCommand.ExecuteAsync(zeile), Gefaehrlich: true));

    [RelayCommand]
    private void Papierkorbfunktionen(PapierkorbZeile zeile)
    {
        if (Haupt.Dialog is not PapierkorbDialog dialog) return;
        BlattZeigen(zeile.Name, zeile.Angaben,
            new(T("Wiederherstellen"), "zurueckholen", () => dialog.WiederherstellenCommand.ExecuteAsync(zeile)),
            new(T("Endgültig löschen"), "papierkorb", () => dialog.EndgueltigLoeschenCommand.ExecuteAsync(zeile), Gefaehrlich: true));
    }

    [RelayCommand]
    private async Task Beenden()
    {
        if (Haupt.AnwendungBeenden is { } beenden && await Haupt.DarfBeendetWerdenAsync()) beenden();
    }
}

/// <param name="Symbol">Name in <see cref="Symbol"/>, leer für keines.</param>
public sealed record Funktion(string Text, string Symbol, Func<Task> Arbeit, bool Gefaehrlich = false);

/// <summary>Liste von Funktionen, die von unten hereinkommt.</summary>
public sealed class Funktionsblatt(string titel, string? untertitel, IReadOnlyList<Funktion> funktionen) : ObservableObject
{
    public string Titel => titel;
    public string? Untertitel => untertitel;
    public IReadOnlyList<Funktion> Funktionen => funktionen;
}

/// <summary>Titel, Typ, Reihenfolge und Weiteres zu einem Feld in Bearbeitung.</summary>
public sealed partial class Feldblatt(FeldEntwurf feld, SchubladeViewModel schublade, MobilViewModel mobil) : ObservableObject
{
    public FeldEntwurf Feld => feld;
    public int MaxLaenge => schublade.MaxLaenge;
    public string Stelle => F($"Feld {schublade.Entwuerfe.IndexOf(feld) + 1} von {schublade.Entwuerfe.Count}");
    public bool KannHoch => schublade.Entwuerfe.IndexOf(feld) > 0;
    public bool KannRunter => schublade.Entwuerfe.IndexOf(feld) < schublade.Entwuerfe.Count - 1;

    [RelayCommand]
    private void Verschieben(int richtung)
    {
        schublade.EntwurfVerschieben(feld, richtung);
        VerschiebbaresFeld.Hervorheben(schublade.Entwuerfe, null);
        OnPropertyChanged(nameof(Stelle));
        OnPropertyChanged(nameof(KannHoch));
        OnPropertyChanged(nameof(KannRunter));
    }

    [RelayCommand]
    private void Entfernen()
    {
        mobil.BlattSchliessen();
        schublade.Entwuerfe.Remove(feld);
    }

    [RelayCommand]
    private void Fertig() => mobil.BlattSchliessen();
}
